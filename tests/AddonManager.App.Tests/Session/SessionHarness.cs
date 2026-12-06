using AddonManager.App.Session;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Linking;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using AddonManager.Infrastructure;
using AddonManager.Sim2020;
using AddonManager.Sim2020.Content;
using Microsoft.Data.Sqlite;

namespace AddonManager.App.Tests.Session;

/// <summary>The setup the session test classes share: a sim machine, fake watchers, and the wrappers that make a step fail or wait.</summary>
public abstract class SessionHarness : IDisposable
{
    protected static readonly TimeSpan Bound = TimeSpan.FromSeconds(10);

    /// <summary>Wraps the real store so a test can make a step fail.</summary>
    protected sealed class FlakyStore(IUserStateStore inner) : IUserStateStore
    {
        private int beginCalls;
        private Exception? failNextSaveSlot;

        /// <summary>The 1-based <c>BeginChange</c> call that throws, once; 0 means none.</summary>
        public int FailBeginCall { get; set; }

        public UserState Load() => inner.Load();

        public void Save(UserState state)
        {
            if (Interlocked.Exchange(ref failNextSaveSlot, null) is { } failure)
                throw failure;
            inner.Save(state);
        }

        /// <summary>How many times <c>BeginChange</c> was called.</summary>
        public int BeginCalls => Volatile.Read(ref beginCalls);

        public void ArmSaveFailure(Exception failure) => failNextSaveSlot = failure;

        public IDisposable BeginChange()
        {
            if (Interlocked.Increment(ref beginCalls) == FailBeginCall)
                throw new UserDataLockedException("userdata.db");
            return inner.BeginChange();
        }
    }

    /// <summary>The default sim of the suite: never running, so no test depends on a real FlightSimulator process.</summary>
    protected sealed class StoppedSim : ISimProcessMonitor
    {
        public bool IsRunning => false;
    }

    /// <summary>A sim a test starts and stops by hand.</summary>
    protected sealed class ToggleSim : ISimProcessMonitor
    {
        public volatile bool Running;

        public bool IsRunning => Running;
    }

    /// <summary>A sim that reports running from its <c>from</c>-th read on: it starts between a check and the next call.</summary>
    protected sealed class SimStartingAtRead(int from) : ISimProcessMonitor
    {
        private int reads;

        public bool IsRunning => Interlocked.Increment(ref reads) >= from;
    }

    /// <summary>The real link writer, except that a junction to a target under <c>failUnder</c> cannot be made.</summary>
    protected sealed class FailingLinks(string failUnder) : ILinkFileSystem
    {
        public const string Message = "the disk said no";

        private readonly JunctionFileSystem inner = new();

        public void CreateJunction(string linkPath, string targetPath)
        {
            if (PathNormalizer.IsUnder(targetPath, failUnder))
                throw new IOException(Message);
            inner.CreateJunction(linkPath, targetPath);
        }

        public void RemoveLink(string linkPath) => inner.RemoveLink(linkPath);

        public bool DirectoryExists(string path) => inner.DirectoryExists(path);
    }

    protected readonly SimMachine machine = new();
    protected readonly FakeWatchers watchers = new();
    private readonly List<SessionView> views = [];
    protected readonly List<AppSession> sessions = [];
    protected GatedReader? gated;
    protected GatedCache? gatedCache;
    protected FlakyStore? store;

    public void Dispose()
    {
        foreach (var session in sessions)
            session.Dispose();
        machine.Dispose();
    }

    protected AppSession NewSession(Func<SimPaths?>? locate = null, bool useGate = false, bool flakyStore = false,
        ISimProcessMonitor? sim = null, ILinkFileSystem? linkFs = null, IPackageContentReader? reader = null, bool gateCache = false)
    {
        if (useGate)
            reader = gated = new GatedReader(machine.Paths.OfficialPath);
        var session = new AppSession(() =>
        {
            var services = AppServices.Open(machine.DatabaseFile);
            services.CreateWatcher = watchers.Create;
            if (gateCache)
                services.WrapCache = c => gatedCache = new GatedCache(c);
            services.Sim = sim ?? new StoppedSim();
            if (linkFs is not null)
                services.LinkFileSystem = () => linkFs;
            if (flakyStore)
                services.Store = store = new FlakyStore(services.Store);
            if (reader is not null)
                services.UseSim(machine.Paths, machine.Gsx, reader);
            return services;
        }, locate ?? (() => machine.Paths), machine.Gsx);
        session.Changed += v =>
        {
            lock (views)
                views.Add(v);
        };
        sessions.Add(session);
        return session;
    }

    protected List<SessionView> Views()
    {
        lock (views)
            return [.. views];
    }

    protected static IReadOnlyList<LibraryRoot> Libraries(params string[] paths) => [.. paths.Select(p => new LibraryRoot(p, LibraryRoot.AllSections))];

    protected static async Task Until(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Bound;
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("The condition was not met in time.");
            await Task.Delay(10);
        }
    }

    protected static Task Bounded(Task task) => task.WaitAsync(Bound);

    protected static Task<T> Bounded<T>(Task<T> task) => task.WaitAsync(Bound);

    protected static Card CardOf(SessionView view, string package)
        => view.Board!.CardOf(PackageKey.Folder(new PackageName(package))) ?? throw new Xunit.Sdk.XunitException($"No card holds '{package}'.");

    /// <summary>Start, first run with one Library, and wait for the run to complete.</summary>
    protected Task<AppSession> StartedAsync(params string[] libraries) => StartedAsync(NewSession(), libraries);

    protected async Task<AppSession> StartedAsync(AppSession session, params string[] libraries)
    {
        await Bounded(session.StartAsync());
        Assert.Equal(SessionPhase.FirstRun, session.Current.Phase);
        await Bounded(session.CompleteFirstRunAsync(Libraries(libraries)));
        Assert.Equal(SessionPhase.Ready, session.Current.Phase);
        return session;
    }

    protected string? LinkTarget(string name) => JunctionFileSystem.ReadLinkTarget(Path.Combine(machine.Community, name));

    protected void AssertLinkedTo(string name, string library)
        => Assert.True(PathNormalizer.AreEqual(Path.Combine(machine.Root, library, name), LinkTarget(name) ?? ""), $"'{name}' points to {LinkTarget(name)}.");

    /// <summary>A Package linked from Lib and then moved to Lib2: its link is Stale and the first run can repair it.</summary>
    protected (string Lib, string Lib2) MovedAddOn(string name = "a")
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        machine.AddPackage(name);
        machine.Link(name);
        machine.MovePackage(name, "Lib", "Lib2");
        return (lib, lib2);
    }

    protected UserState Reload()
    {
        using var database = UserDataDatabase.Open(machine.DatabaseFile, UserDataAccess.Full);
        return new SqliteUserStateStore(database).Load();
    }

    protected static PackageKey Pkg(string name) => PackageKey.Folder(new PackageName(name));

    protected void DeletePackage(string name, string library = "Lib") => Directory.Delete(Path.Combine(machine.Root, library, name), true);
}
