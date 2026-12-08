using AddonManager.Core.Cards;
using AddonManager.Core.Community;
using AddonManager.Core.Content;
using AddonManager.Core.FirstRun;
using AddonManager.Core.Linking;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using AddonManager.Core.Sync;
using AddonManager.Infrastructure;
using AddonManager.Sim2020;

namespace AddonManager.App.Session;

/// <summary>
/// The WPF-free heart of the app: startup, first run, scans and adopting Community at every discovery (plans 5a and 5b). A scan runs at
/// startup, on F5 and after a change of the Library list, and nothing else starts one; a request while a run is in progress joins that run.
/// A run publishes Scanning when it starts and the wall (Ready) only when it completes. One lock guards the state, the phase and the current
/// view. It is held while a run is requested and while its discovery and completion are handled, never while <see cref="Changed"/> is raised.
/// The UI thread never takes it while a run can hold it: <see cref="RescanAsync"/> and <see cref="CompleteFirstRunAsync"/> move to the thread pool first.
/// </summary>
public sealed partial class AppSession(Func<AppServices> openServices, Func<SimPaths?> locate, string gsxFolder) : IAppSession, IDisposable
{
    private readonly object gate = new();
    private readonly UserState emptyState = new();
    private AppServices? services;
    private SessionView view = new(SessionPhase.Starting, null, null, null);
    private IReadOnlyList<CommunityEntryInfo>? community;
    private string? pickedRoot;
    private DiscoveryOutcome? latestDiscovery;
    private BoardInput? latestInput;
    private string? repairError;
    private bool linksWaiting;
    private Task? run;
    private IReadOnlyList<PackageContent> cachedContents = [];
    private ContentAnalysis? cachedAnalysis;
    private IReadOnlyDictionary<AirportCode, Airport> airports = new Dictionary<AirportCode, Airport>();
    private IReadOnlyList<LibraryRoot> librariesView = [];
    private IReadOnlyList<CommunityEntryInfo>? lastCommunity;
    private CoverageReport? coverageView;
    private bool unsaved;
    private volatile bool disposed;

    public event Action<SessionView>? Changed;

    public SessionView Current => Volatile.Read(ref view);

    public UserState State => services?.State ?? emptyState;

    public SimPaths? Paths => services?.Paths;

    public string DatabaseFile => services?.Database.FilePath ?? "";

    /// <summary>Read without the lock, so the UI thread never waits on a run: the Airports of the analysis behind the latest board.</summary>
    public IReadOnlyDictionary<AirportCode, Airport> Airports => Volatile.Read(ref airports);

    public Task StartAsync() => Task.Run(StartCoreAsync);

    public IReadOnlyList<CommunityEntryInfo> ReadCommunity()
    {
        lock (gate)
        {
            if (community is not null)
                return community;
            if (services?.Paths is null)
                return [];

            try
            {
                return community = services.ReadCommunity();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return [];
            }
        }
    }

    public bool TryUsePackagesRoot(string root, out string? refusal)
    {
        SessionView? raise;
        lock (gate)
        {
            var paths = services is not null && view.Phase is SessionPhase.NeedsPackagesRoot or SessionPhase.FirstRun ? InstallLocator.FromPackagesRoot(root) : null;
            if (paths is null)
            {
                refusal = "This folder has no Community folder. Pick the folder that holds Community and Official.";
                return false;
            }

            refusal = null;
            pickedRoot = root;
            UseSim(paths);
            raise = Publish(new SessionView(SessionPhase.FirstRun, null, null, null));
        }

        Raise(raise);
        return true;
    }

    public Task CompleteFirstRunAsync(IReadOnlyList<LibraryRoot> libraries) => Task.Run(async () =>
    {
        SessionView? raise;
        bool proceed;
        string? error = null;
        lock (gate)
        {
            if (disposed)
                return;
            if (view.Phase != SessionPhase.FirstRun || libraries.Count == 0)
                throw new InvalidOperationException("The first run is not waiting for Libraries, or no Library was given.");

            var state = State;
            var oldLibraries = state.Libraries;
            var oldRoot = state.PackagesRoot;
            try
            {
                using var scope = services!.Store.BeginChange();
                state.Libraries = [.. libraries];
                if (pickedRoot is not null)
                    state.PackagesRoot = pickedRoot;
                services.Store.Save(state);
            }
            catch (UserDataException e)
            {
                state.Libraries = oldLibraries;
                state.PackagesRoot = oldRoot;
                error = e.Message;
            }

            proceed = error is null;
            if (proceed)
                librariesView = [.. state.Libraries];
            raise = Publish(new SessionView(proceed ? SessionPhase.Scanning : SessionPhase.FirstRun, null, null, error));
        }

        Raise(raise);
        if (proceed)
            await RunAsync(false).ConfigureAwait(false);
    });

    public Task RescanAsync(bool full) => Task.Run(() => RunAsync(full));

    public bool IsSimRunning => services?.Links?.Sim.IsRunning ?? false;

    public void Dispose()
    {
        AppServices? oldServices;
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
            oldServices = services;
        }

        oldServices?.Dispose();
    }

    private async Task StartCoreAsync()
    {
        try
        {
            var opened = openServices();
            lock (gate)
            {
                if (disposed)
                {
                    // Nobody is left to use it; disposed below, outside the lock.
                }
                else
                {
                    services = opened;
                    librariesView = [.. opened.State.Libraries];
                }
            }

            if (disposed)
            {
                opened.Dispose();
                return;
            }

            var state = opened.State;
            var firstRun = StartupRules.IsFirstRun(state);
            var storedRoot = state.PackagesRoot;
            var paths = storedRoot is not null ? InstallLocator.FromPackagesRoot(storedRoot) : locate();
            var missingCommunity = paths is not null && !Directory.Exists(paths.CommunityPath);

            SessionView? raise;
            var scan = false;
            lock (gate)
            {
                if (disposed)
                    return;

                if (paths is null || missingCommunity)
                {
                    raise = Publish(firstRun
                        ? new SessionView(SessionPhase.NeedsPackagesRoot, null, null, null)
                        : new SessionView(SessionPhase.Failed, null, null, NotFoundMessage(storedRoot, paths)));
                }
                else
                {
                    UseSim(paths);
                    scan = !firstRun;
                    raise = Publish(new SessionView(firstRun ? SessionPhase.FirstRun : SessionPhase.Scanning, null, null, null));
                }
            }

            Raise(raise);
            if (scan)
                await RunAsync(false).ConfigureAwait(false);
        }
        catch (Exception e)
        {
            FailStart(e is UserDataException ? e.Message : $"Startup failed: {e.Message}");
        }
    }

    private static string NotFoundMessage(string? storedRoot, SimPaths? paths)
    {
        if (storedRoot is not null)
            return $"The stored Packages root {storedRoot} has no Community folder.";
        return paths is null
            ? "The MSFS 2020 install was not found: there is no UserCfg.opt with InstalledPackagesPath."
            : $"The MSFS 2020 install points to {paths.PackagesPath}, but {paths.CommunityPath} does not exist.";
    }

    private void FailStart(string message)
    {
        SessionView? raise;
        lock (gate)
        {
            if (disposed)
                return;
            raise = Publish(new SessionView(SessionPhase.Failed, null, null, message));
        }

        Raise(raise);
    }

    /// <summary>Attaches the sim to the services unless a test already did. Caller holds the lock.</summary>
    private void UseSim(SimPaths paths)
    {
        var current = services!;
        if (current.Scans is null || current.Paths != paths)
            current.UseSim(paths, gsxFolder);
        community = null;
    }

    /// <summary>
    /// Starts a run and settles it, or returns the run in progress, which the request joins. Publishes Scanning with the last board kept, so a
    /// failed run goes back to it. Never throws.
    /// </summary>
    private Task RunAsync(bool full)
    {
        SessionView? raise;
        Task started;
        lock (gate)
        {
            if (run is { } inProgress)
                return inProgress;
            if (disposed || services?.Scans is not { } scans || !CanRun)
                return Task.CompletedTask;

            raise = Publish(view with { Phase = SessionPhase.Scanning, Progress = null, Error = null, CanRetry = false });
            Task<ScanOutcome> scan;
            try
            {
                scan = scans.RunAsync(State, full, new ScanCallbacks(OnCached, OnDiscovered, new ProgressSink(this)));
            }
            catch (Exception e)
            {
                scan = Task.FromException<ScanOutcome>(e);
            }

            started = run = SettleAsync(scan);
        }

        Raise(raise);
        return started;
    }

    /// <summary>Settles a run once it ends; always yields first, so it never runs under the lock its request holds.</summary>
    private async Task SettleAsync(Task<ScanOutcome> scan)
    {
        try
        {
            Complete(await scan.ConfigureAwait(ConfigureAwaitOptions.ForceYielding));
        }
        catch (Exception e)
        {
            Fail(e);
        }
    }

    /// <summary>A run may start while scanning or ready, and from a Failed that a run caused; a Failed from startup is final.</summary>
    private bool CanRun => view.Phase is SessionPhase.Scanning or SessionPhase.Ready || view is { Phase: SessionPhase.Failed, CanRetry: true };

    private void OnCached(IReadOnlyList<PackageContent> contents, ContentAnalysis analysis)
    {
        lock (gate)
        {
            cachedContents = contents;
            cachedAnalysis = analysis;
        }
    }

    /// <summary>Adopts Community and repairs links with a board from the cache; publishes nothing, since the wall waits for the run's completion.</summary>
    private void OnDiscovered(DiscoveryOutcome discovery)
    {
        lock (gate)
        {
            if (disposed)
                return;

            latestDiscovery = discovery;
            // Taken before Start: the board built at the completion reads Community again and overwrites these, so the coverage reflects Start's repairs.
            RefreshCoverage(discovery.Community.Select(c => c.Entry).ToList());

            var state = State;
            var links = services!.Links!;
            var input = latestInput = discovery.ToBoardInput(cachedContents, cachedAnalysis!, GsxFolderReader.Read(gsxFolder));

            // Community is adopted at every discovery, the first run's too, and that needs a board before the wall is shown (D4).
            StartupOutcome started;
            try
            {
                started = links.Sync.Start(state, discovery.Index, BuildBoard(input));
            }
            catch
            {
                // Start may have changed the state before its save failed; the next step saves it again.
                unsaved = true;
                throw;
            }

            linksWaiting = started.RepairsWaiting;
            repairError = started.Repaired is { Failed.Count: > 0 } repaired ? Describe(repaired.Failed) : null;
        }
    }

    private void Complete(ScanOutcome outcome)
    {
        SessionView? raise;
        lock (gate)
        {
            if (disposed)
                return;

            run = null;
            var state = State;
            var input = latestInput = outcome.ToBoardInput();
            SaveStep(() => Settlement.Apply(state, Reanalyzed(input), DateTimeOffset.UtcNow));
            // The waiting line and the repair error come from the run's discovery.
            raise = Publish(new SessionView(SessionPhase.Ready, BuildBoard(input), null, repairError, LinksWaiting: linksWaiting));
        }

        Raise(raise);
    }

    private void Fail(Exception e)
    {
        SessionView? raise;
        lock (gate)
        {
            // After Dispose a cancelled run or a disposed database is expected.
            if (disposed)
                return;

            run = null;
            var error = e is UserDataException ? e.Message : $"The scan failed: {e.Message}";
            raise = Publish(view.Board is null
                ? new SessionView(SessionPhase.Failed, null, null, error, CanRetry: true, LinksWaiting: linksWaiting)
                : new SessionView(SessionPhase.Ready, view.Board, null, error, LinksWaiting: linksWaiting));
        }

        Raise(raise);
    }

    /// <summary>
    /// Opens the change scope first, so a locked file refuses the step before <c>State</c> changes and the next run repeats it. Saves when the
    /// step changed something, or when an earlier save failed after the state had already changed. Caller holds the lock.
    /// </summary>
    private void SaveStep(Func<bool> step)
    {
        var store = services!.Store;
        var scope = store.BeginChange();
        try
        {
            try
            {
                if (step() || unsaved)
                    store.Save(State);
            }
            finally
            {
                scope.Dispose();
            }

            unsaved = false;
        }
        catch
        {
            // The state may already differ from the file; the scope rolled back, so the next step saves again.
            unsaved = true;
            throw;
        }
    }

    /// <summary>"1 link could not be repaired: message", "3 links could not be repaired: message" (the first failure's message).</summary>
    private static string Describe(IReadOnlyList<(PackageName Package, string Error)> failed)
        => $"{failed.Count} {(failed.Count == 1 ? "link" : "links")} could not be repaired: {failed[0].Error}";

    /// <summary>The input with Community read now, under the lock: the run's copy can predate a change of our own (D3).</summary>
    private BoardInput WithCurrentCommunity(BoardInput input)
    {
        try
        {
            var entries = services!.ReadCommunity();
            RefreshCoverage(entries);
            return input with { Community = CommunityClassifier.Classify(entries, input.Index) };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return input;
        }
    }

    /// <summary>The input as every board and settlement takes it: Community as it is now, analysed with the current cards. Caller holds the lock.</summary>
    private BoardInput Reanalyzed(BoardInput input) => WithCurrentCommunity(input).Reanalyze(State);

    /// <summary>A board from the given input, never empty, also when the wall is not shown; publishes the Airports it was named from. Caller holds the lock.</summary>
    private Board BuildBoard(BoardInput input)
    {
        var reanalyzed = Reanalyzed(input);
        Volatile.Write(ref airports, reanalyzed.Analysis.Airports);
        return BoardBuilder.Build(State, reanalyzed);
    }

    /// <summary>Measures the coverage of the Community entries the session last read over the current Libraries. Caller holds the lock.</summary>
    private void RefreshCoverage(IReadOnlyList<CommunityEntryInfo>? entries = null)
    {
        lastCommunity = entries ?? lastCommunity;
        var measured = lastCommunity is null ? null : LinkCoverage.Measure(lastCommunity, librariesView);
        // The report's lists compare by reference: keep the old instance for an equal measure, so unchanged coverage neither publishes nor rebuilds the Settings lists.
        coverageView = measured is not null && coverageView is { } old && SameCoverage(old, measured) ? old : measured;
    }

    private static bool SameCoverage(CoverageReport a, CoverageReport b)
        => a.Covered == b.Covered && a.Counted == b.Counted
           && a.NotCovered.SequenceEqual(b.NotCovered) && a.NotCounted.SequenceEqual(b.NotCounted);

    /// <summary>The view with the session's current Libraries and coverage, the one place both are put on a view. Caller holds the lock.</summary>
    private SessionView Stamp(SessionView next) => next with { Libraries = librariesView, Coverage = coverageView };

    /// <summary>Publishes a view; every view carries the session's current Libraries and coverage. Caller holds the lock.</summary>
    private SessionView Publish(SessionView next)
    {
        next = Stamp(next);
        Volatile.Write(ref view, next);
        return next;
    }

    private void Raise(SessionView? published)
    {
        if (published is not null && !disposed)
            Changed?.Invoke(published);
    }

    private void ReportProgress(ScanProgress progress)
    {
        SessionView? raise;
        lock (gate)
        {
            if (disposed)
                return;
            raise = Publish(view with { Progress = progress });
        }

        Raise(raise);
    }

    /// <summary>Implements the interface directly: <c>Progress&lt;T&gt;</c> would post thousands of reports to the UI context.</summary>
    private sealed class ProgressSink(AppSession owner) : IProgress<ScanProgress>
    {
        public void Report(ScanProgress value) => owner.ReportProgress(value);
    }
}
