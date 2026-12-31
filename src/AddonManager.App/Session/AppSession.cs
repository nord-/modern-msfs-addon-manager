using AddonManager.Core.Cards;
using AddonManager.Core.Community;
using AddonManager.Core.Content;
using AddonManager.Core.FirstRun;
using AddonManager.Core.Linking;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using AddonManager.Infrastructure;
using AddonManager.Sim2020;

namespace AddonManager.App.Session;

/// <summary>
/// The WPF-free heart of the app: startup, first run, scans and repairing broken links at every discovery (plans 5a and 5b). A scan runs at
/// startup, on F5, after a change of the Library list and when a Library or the GSX folder changes (#80); a request for everything while a run
/// is in progress joins that run.
/// A run keeps the wall that is shown, usable, and says so with <see cref="SessionView.IsScanning"/>; only without one is the phase Scanning.
/// One lock guards the state, the phase and the current
/// view. It is held while a run is requested and while its discovery and completion are handled, never while <see cref="Changed"/> is raised.
/// The UI thread never takes it while a run can hold it: <see cref="RescanAsync"/> and <see cref="CompleteFirstRunAsync"/> move to the thread pool first.
/// </summary>
public sealed partial class AppSession(Func<AppServices> openServices, Func<SimPaths?> locate, string gsxFolder) : IAppSession, IDisposable
{
    private readonly object gate = new();
    private readonly UserState emptyState = new();
    private AppServices? services;
    private SessionView view = new(SessionPhase.Starting, null, null, null);
    private string? pickedRoot;
    private BoardInput? latestInput;
    private BoardInput? analyzed;
    // A scan that failed may have stored rows the board never got, so the next one's "nothing changed" says nothing about the board.
    private bool scanFailed;
    private string? repairError;
    private bool linksRepaired;
    private Task? run;
    private bool runIsPartial;
    private IReadOnlyDictionary<AirportCode, Airport> airports = new Dictionary<AirportCode, Airport>();
    private IReadOnlyList<LibraryRoot> librariesView = [];
    private bool unsaved;
    private FolderWatcher? watcher;
    private volatile bool disposed;

    public event Action<SessionView>? Changed;

    public SessionView Current => Volatile.Read(ref view);

    public UserState State => services?.State ?? emptyState;

    public SimPaths? Paths => services?.Paths;

    public string DatabaseFile => services?.Database.FilePath ?? "";

    /// <summary>Read without the lock, so the UI thread never waits on a run: the Airports of the analysis behind the latest board.</summary>
    public IReadOnlyDictionary<AirportCode, Airport> Airports => Volatile.Read(ref airports);

    public Task StartAsync() => Task.Run(StartCoreAsync);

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
            await ScanAsync(null, false).ConfigureAwait(false);
    });

    public Task RescanAsync(bool full) => Task.Run(() => ScanAsync(null, full));

    public Task DeleteDamagedFileAsync() => Task.Run(async () =>
    {
        SessionView? raise;
        AppServices? damagedServices;
        string file;
        lock (gate)
        {
            if (disposed || view is not { Phase: SessionPhase.Failed, DamagedFile: { } damaged })
                return;

            file = damaged;
            damagedServices = services;
            services = null;
            pickedRoot = null;
            // A second click finds no Failed view and does nothing.
            raise = Publish(new SessionView(SessionPhase.Starting, null, null, null));
        }

        Raise(raise);
        try
        {
            damagedServices?.Dispose();
            UserDataDatabase.Delete(file);
        }
        catch (UserDataException e)
        {
            FailStart(e.Message, file);
            return;
        }

        await StartCoreAsync().ConfigureAwait(false);
    });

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

        // First, so no change starts a scan while the services go.
        watcher?.Dispose();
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
                    if (opened.WatchDelay is { } delay)
                        watcher ??= new FolderWatcher(delay, OnFoldersChanged);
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

            SessionView? raise = null;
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
                    if (firstRun)
                        raise = Publish(new SessionView(SessionPhase.FirstRun, null, null, null));
                }
            }

            Raise(raise);
            if (!scan)
                return;

            ShowCached();
            await ScanAsync(null, false).ConfigureAwait(false);
        }
        catch (Exception e)
        {
            FailStart(e is UserDataException ? e.Message : $"Startup failed: {e.Message}", DamagedFileOf(e));
        }
    }

    /// <summary>
    /// The wall of the last scan, from the cache, to use while the first scan of this start runs. Nothing is settled or saved. Without a
    /// cache, or one that cannot be read, the phase is Scanning, and the scan meets and reports the problem.
    /// </summary>
    private void ShowCached()
    {
        BoardInput? cached = null;
        try
        {
            // Outside the lock: a slow disk must not hold up the window.
            cached = services!.Scans!.FromCache(State);
        }
        catch (Exception e) when (e is UserDataException or IOException or UnauthorizedAccessException)
        {
        }

        SessionView? raise;
        lock (gate)
        {
            if (disposed)
                return;
            latestInput = cached;
            raise = Publish(cached is null
                ? new SessionView(SessionPhase.Scanning, null, null, null)
                : new SessionView(SessionPhase.Ready, BuildBoard(cached), null, null) { IsScanning = true });
        }

        Raise(raise);
    }

    private static string NotFoundMessage(string? storedRoot, SimPaths? paths)
    {
        if (storedRoot is not null)
            return $"The stored Packages root {storedRoot} has no Community folder.";
        return paths is null
            ? "The MSFS 2020 install was not found: there is no UserCfg.opt with InstalledPackagesPath."
            : $"The MSFS 2020 install points to {paths.PackagesPath}, but {paths.CommunityPath} does not exist.";
    }

    private static string? DamagedFileOf(Exception e) => e is UserDataException { IsDamaged: true } damaged ? damaged.FilePath : null;

    private void FailStart(string message, string? damagedFile)
    {
        SessionView? raise;
        lock (gate)
        {
            if (disposed)
                return;
            raise = Publish(new SessionView(SessionPhase.Failed, null, null, message, DamagedFile: damagedFile));
        }

        Raise(raise);
    }

    /// <summary>Attaches the sim to the services unless a test already did. Caller holds the lock.</summary>
    private void UseSim(SimPaths paths)
    {
        var current = services!;
        if (current.Scans is null || current.Paths != paths)
            current.UseSim(paths, gsxFolder);
    }

    /// <summary>
    /// Scans and settles the run. A wall stays as it is, error line and all, until the run ends. Never throws.
    /// </summary>
    /// <param name="folders">
    /// Null scans everything, and joins a run in progress. Else it gives the Package folders to look at in the latest input, or null for
    /// everything after all; it is asked once no run is in progress, so it sees the newest one, and not under the lock.
    /// </param>
    /// <param name="evenEmpty">Also scan for an empty list, which reads the GSX folder alone.</param>
    private async Task ScanAsync(Func<BoardInput, IReadOnlyList<string>?>? folders, bool full, bool evenEmpty = true)
    {
        while (true)
        {
            Task? inProgress;
            BoardInput? known;
            bool onlySome;
            lock (gate)
                (inProgress, known, onlySome) = (run, latestInput, runIsPartial);

            if (inProgress is not null)
            {
                await inProgress.ConfigureAwait(false);
                // A run that looked at some folders alone is no answer to a request for everything.
                if (folders is null && !onlySome)
                    return;
                continue;
            }

            var list = known is null ? null : folders?.Invoke(known);
            if (list is { Count: 0 } && !evenEmpty)
                return;
            // Before a scan of everything, so what changes while it runs is not missed, and a Library that is back is watched again.
            if (list is null)
                Rewatch();
            SessionView? raise;
            Task started;
            lock (gate)
            {
                // A run or a change came in while the list was made: make it again.
                if (run is not null || !ReferenceEquals(known, latestInput))
                    continue;
                if (disposed || services?.Scans is not { } scans || !CanRun)
                    return;

                raise = Publish(view.Board is null
                    ? new SessionView(SessionPhase.Scanning, null, null, null) { IsScanning = true }
                    : view with { IsScanning = true });
                Task<ScanOutcome> scan;
                try
                {
                    scan = scans.RunAsync(State, full, new ScanCallbacks(OnDiscovered: OnDiscovered, Progress: new ProgressSink(this)),
                        list is null ? null : new KnownPackages(known!, list));
                }
                catch (Exception e)
                {
                    scan = Task.FromException<ScanOutcome>(e);
                }

                runIsPartial = list is not null;
                started = run = SettleAsync(scan, partial: runIsPartial);
            }

            Raise(raise);
            await started.ConfigureAwait(false);
            return;
        }
    }

    /// <summary>Points the watch at the Libraries and, with GSX shown, the GSX folder. Not under the lock.</summary>
    private void Rewatch()
    {
        string[] libraries;
        bool showGsx;
        lock (gate)
        {
            if (disposed || watcher is null || services?.Paths is not { } paths)
                return;
            string[] sim = paths.OfficialPath is { } official ? [paths.CommunityPath, official] : [paths.CommunityPath];
            libraries = [.. State.Libraries.Select(l => l.Path).Where(l => !LibraryRoots.OverlapsSim(l, sim))];
            showGsx = State.ShowGsx;
        }

        watcher.Watch(libraries, showGsx ? gsxFolder : null);
    }

    // On the watcher's thread, which must not wait for a scan.
    private void OnFoldersChanged(FolderChanges changes) => _ = Task.Run(async () =>
    {
        if (changes.Lost)
        {
            await ScanAsync(_ => null, full: true).ConfigureAwait(false);
            return;
        }

        // A folder that gives no Package asks for a scan of everything, which reads only new and changed ones; what is known to have
        // changed is then read whatever its marker says.
        await ScanAsync(input => ChangedPackages.FoldersOf(changes.Paths, input.Index).Everything ? null : [], full: false, evenEmpty: false)
            .ConfigureAwait(false);
        await ScanAsync(input => ChangedPackages.FoldersOf(changes.Paths, input.Index).Folders, full: true, evenEmpty: changes.Gsx)
            .ConfigureAwait(false);
    });

    /// <summary>Settles a run once it ends; always yields first, so it never runs under the lock its request holds.</summary>
    private async Task SettleAsync(Task<ScanOutcome> scan, bool partial)
    {
        try
        {
            Complete(await scan.ConfigureAwait(ConfigureAwaitOptions.ForceYielding), partial);
        }
        catch (Exception e)
        {
            Fail(e);
        }
    }

    /// <summary>A run may start while scanning or ready, and from a Failed that a run caused; a Failed from startup is final.</summary>
    private bool CanRun => view.Phase is SessionPhase.Scanning or SessionPhase.Ready || view is { Phase: SessionPhase.Failed, CanRetry: true };

    /// <summary>
    /// Re-points the Broken links whose Package has a copy in a Library, at every discovery (spec 5); publishes nothing, since the wall waits
    /// for the run's completion. While the sim runs nothing is repaired and no line is shown: the next scan repairs.
    /// </summary>
    private void OnDiscovered(DiscoveryOutcome discovery)
    {
        lock (gate)
        {
            if (disposed)
                return;

            try
            {
                var repaired = services!.Links!.Applier.RepairBrokenLinks(discovery.Index);
                repairError = repaired.Failed.Count > 0 ? Describe(repaired.Failed) : null;
                linksRepaired = repaired.Applied.Count > 0;
            }
            catch (SimRunningException)
            {
                repairError = null;
                linksRepaired = false;
            }
        }
    }

    /// <param name="partial">The run looked at a list of folders alone.</param>
    private void Complete(ScanOutcome outcome, bool partial)
    {
        SessionView? raise;
        // The GSX folder is read again, as Community is: a profile may have been changed while the run was scanning.
        lock (gsxGate)
        lock (gate)
        {
            if (disposed)
                return;

            run = null;
            var state = State;
            outcome = outcome with { Gsx = services!.Scans!.ReadGsx(state.ShowGsx) };
            if (partial && !linksRepaired && FoundNothingNew(outcome))
            {
                // The wall, and with it an open dialog, is left alone.
                raise = Publish(view with { IsScanning = false, Error = repairError ?? view.Error });
            }
            else
            {
                var input = latestInput = partial ? outcome.ToBoardInput() : Unchanged(outcome.ToBoardInput(), outcome.Content);
                if (!partial)
                    scanFailed = false;
                SaveStep(() => KeepImages(state) | Settlement.Apply(state, Reanalyzed(input), DateTimeOffset.UtcNow));
                // The repair error comes from the run's discovery.
                raise = Publish(new SessionView(SessionPhase.Ready, BuildBoard(input), null, repairError));
            }
        }

        Raise(raise);
    }

    private bool FoundNothingNew(ScanOutcome outcome)
        => !outcome.Content.Changed && latestInput is { } last && last.Failed.SetEquals(outcome.Content.FailedPaths)
            // A Library that is back brings copies the board lacks, although their rows are unchanged.
            && last.Index.AllCopies.Select(c => c.Path).SequenceEqual(outcome.Discovery.Index.AllCopies.Select(c => c.Path), StringComparer.OrdinalIgnoreCase)
            && last.GsxFolderFound == outcome.Gsx.Found && last.Profiles.SequenceEqual(outcome.Gsx.Profiles);

    /// <summary>
    /// Copies the chosen images that still lie elsewhere, from before the app kept copies. One that cannot be read keeps its path, and the next
    /// scan tries again. Returns true when a card changed. Caller holds the lock.
    /// </summary>
    private bool KeepImages(UserState state)
    {
        var folder = ImagesFolder;
        var changed = false;
        foreach (var card in state.Cards.Where(c => c.ImagePath is { } path && !PathNormalizer.IsUnder(path, folder)))
        {
            try
            {
                card.ImagePath = CardImages.Keep(folder, card.ImagePath!);
                changed = true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
            }
        }

        return changed;
    }

    /// <summary>
    /// The latest scan's list of contents when this one found the same, so the analysis made from it is reused. Caller holds the lock.
    /// </summary>
    private BoardInput Unchanged(BoardInput input, ContentScanResult content)
        => !content.Changed && !scanFailed && latestInput is { } last && last.Contents.Select(c => c.Path).SequenceEqual(input.Contents.Select(c => c.Path))
            ? input with { Contents = last.Contents }
            : input;

    private void Fail(Exception e)
    {
        SessionView? raise;
        lock (gate)
        {
            // After Dispose a cancelled run or a disposed database is expected.
            if (disposed)
                return;

            run = null;
            scanFailed = true;
            var error = e is UserDataException ? e.Message : $"The scan failed: {e.Message}";
            raise = Publish(view.Board is null
                ? new SessionView(SessionPhase.Failed, null, null, error, CanRetry: true, DamagedFile: DamagedFileOf(e))
                : new SessionView(SessionPhase.Ready, view.Board, null, error));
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
            return input with { Community = CommunityClassifier.Classify(services!.ReadCommunity(), input.Index) };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return input;
        }
    }

    /// <summary>The input as every board and settlement takes it: Community as it is now, analysed with the current cards. Caller holds the lock.</summary>
    private BoardInput Reanalyzed(BoardInput input) => analyzed = WithCurrentCommunity(input).Reanalyze(State, analyzed);

    /// <summary>A board from the given input, never empty, also when the wall is not shown; publishes the Airports it was named from. Caller holds the lock.</summary>
    private Board BuildBoard(BoardInput input)
    {
        var reanalyzed = Reanalyzed(input);
        Volatile.Write(ref airports, reanalyzed.Analysis.Airports);
        return BoardBuilder.Build(State, reanalyzed);
    }

    /// <summary>The view with the session's current Libraries, the one place they are put on a view. Caller holds the lock.</summary>
    private SessionView Stamp(SessionView next) => next with { Libraries = librariesView };

    /// <summary>Publishes a view; every view carries the session's current Libraries. Caller holds the lock.</summary>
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
            // Only the full "Scanning…" screen has a counter.
            if (disposed || view.Board is not null)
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
