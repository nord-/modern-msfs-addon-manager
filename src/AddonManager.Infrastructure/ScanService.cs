using System.Diagnostics;
using AddonManager.Core.Cards;
using AddonManager.Core.Community;
using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;
using AddonManager.Core.State;

namespace AddonManager.Infrastructure;

/// <summary>
/// Runs discovery and the content scan as one operation (spec 7.2-7.3). At most one run is in progress; a call that arrives meanwhile
/// joins it. Never saves <see cref="UserState"/> and never touches Community.
/// </summary>
public sealed class ScanService(IPackageContentReader reader, IScanCache cache, string communityPath, ISimManagedPackages simManaged, string? gsxFolder = null, string? officialPath = null) : IDisposable
{
    private sealed record Request(bool Full, IReadOnlyList<LibraryRoot> Libraries, bool ShowGsx, ScanCallbacks Callbacks)
    {
        public TaskCompletionSource<ScanOutcome> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private static readonly ScanCallbacks NoCallbacks = new();

    private readonly object gate = new();
    // Never disposed: a run may still read its token when Dispose is called, and without a timer there is nothing to release.
    private readonly CancellationTokenSource disposal = new();
    private bool disposed;
    private Request? current;

    /// <summary>
    /// Starts a run, or joins the run in progress, whose input, mode and callbacks stay as they are. The input is snapshotted before this
    /// returns, so the caller can keep changing <paramref name="state"/>. <paramref name="cancellationToken"/> only ends this caller's wait; a run
    /// is cancelled by <see cref="Dispose"/> alone.
    /// </summary>
    public Task<ScanOutcome> RunAsync(UserState state, bool full, ScanCallbacks? callbacks = null, CancellationToken cancellationToken = default)
    {
        Task<ScanOutcome> task;
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (current is null)
            {
                StartRun(new Request(full, [.. state.Libraries], state.ShowGsx, callbacks ?? NoCallbacks));
            }

            task = current!.Completion.Task;
        }

        return cancellationToken.CanBeCanceled ? task.WaitAsync(cancellationToken) : task;
    }

    /// <summary>
    /// The input for a board from what the last scan stored, without searching the Libraries; <c>null</c> when nothing is stored. Community
    /// and the GSX folder are read now. Writes nothing.
    /// </summary>
    public BoardInput? FromCache(UserState state)
    {
        var cached = cache.LoadAll();
        if (cached.Count == 0)
            return null;

        // The Libraries as discovery counts them.
        List<LibraryRoot> counted = [.. state.Libraries.Where(l => !LibraryRoots.OverlapsSim(l.Path, SimFolders))];
        List<LibraryRoot> unreachable = [.. counted.Where(l => !Directory.Exists(l.Path))];

        // A row from a Library that has been removed since is left out, as a scan would.
        var rows = cached
            .Select(row => (Row: row, Library: row.Source == PackageSource.Library ? LibraryRoots.Innermost(counted, row.Path) : null))
            .Where(r => r.Row.Source != PackageSource.Library || r.Library is not null)
            .ToList();
        var index = new PackageIndex(
            rows.Where(r => r.Library is not null && !unreachable.Contains(r.Library))
                .Select(r => new PackageCopy(r.Row.Name, r.Row.Path, r.Library!, r.Row.Manifest)),
            counted, unreachable, []);
        var community = CommunityClassifier.Classify(new CommunityReader(communityPath).Read(), index);

        return new BoardInput(index, community, InLoadOrder([.. rows.Select(r => r.Row)], community), ContentAnalyzer.Analyze([]), ScanComplete: true)
            .WithGsx(ReadGsx(state.ShowGsx));
    }

    /// <summary>The order <see cref="ScanTargetCollector"/> gives the same Packages, which is the order the sim loads them.</summary>
    private static List<PackageContent> InLoadOrder(IReadOnlyList<PackageContent> rows, IReadOnlyList<ClassifiedEntry> community)
    {
        var linked = community.Where(e => e.Case == EntryCase.Linked && e.Package is not null)
            .OrderBy(e => e.Entry.Name, StringComparer.OrdinalIgnoreCase)
            .Select(e => PathNormalizer.Normalize(e.Package!.Path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select((path, i) => (path, i))
            .ToDictionary(x => x.path, x => x.i, StringComparer.OrdinalIgnoreCase);

        int Group(PackageContent row) => row.Source switch
        {
            PackageSource.Community => 0,
            PackageSource.SimManaged => 3,
            _ => linked.ContainsKey(row.Path) ? 1 : 2,
        };

        return [.. rows
            .OrderBy(Group)
            .ThenBy(row => linked.GetValueOrDefault(row.Path))
            .ThenBy(row => row.Source == PackageSource.SimManaged ? Path.GetFileName(row.Path) : row.Path, StringComparer.OrdinalIgnoreCase)];
    }

    private string[] SimFolders => officialPath is null ? [communityPath] : [communityPath, officialPath];

    /// <summary>Cancels the run in progress; its task ends cancelled.</summary>
    public void Dispose()
    {
        Request? interrupted;
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
            interrupted = current;
        }

        disposal.Cancel();
        // A run past its last cancellation check would otherwise still complete with a result; the later TrySetResult then fails silently.
        interrupted?.Completion.TrySetCanceled();
    }

    private void StartRun(Request request)
    {
        current = request;      // the caller holds gate
        _ = Task.Run(() =>
        {
            ScanOutcome? outcome = null;
            Exception? failure = null;
            try
            {
                outcome = Run(request, disposal.Token);
            }
            catch (Exception e)
            {
                failure = e;
            }

            // Release the slot before completing, so a caller woken by this run can already start the next one.
            lock (gate)
                current = null;

            Complete(request, outcome, failure);
        });
    }

    private static void Complete(Request request, ScanOutcome? outcome, Exception? failure)
    {
        switch (failure)
        {
            case null:
                request.Completion.TrySetResult(outcome!);
                break;
            case OperationCanceledException:
                request.Completion.TrySetCanceled();
                break;
            default:
                request.Completion.TrySetException(failure);
                break;
        }
    }

    private ScanOutcome Run(Request request, CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        var libraries = request.Libraries;
        var callbacks = request.Callbacks;

        // The only cache read of the run: the scan uses these rows.
        var cached = cache.LoadAll();
        cancellationToken.ThrowIfCancellationRequested();

        var discovered = LibraryScanner.Discover(libraries, SimFolders);
        var index = new PackageIndex(discovered.Packages, discovered.Libraries, discovered.Unreachable, discovered.Inaccessible);
        var community = CommunityClassifier.Classify(new CommunityReader(communityPath).Read(), index);
        var targets = ScanTargetCollector.Collect(community, communityPath, index, simManaged);
        var discovery = new DiscoveryOutcome(
            index, community, targets, discovered.Inaccessible);
        callbacks.OnDiscovered?.Invoke(discovery);

        // A Package is read only when it is new or changed (spec 3.2); the scanner also re-reads one with unreadable BGL files.
        var scanner = new ContentScanner(reader, cache);
        var content = scanner.Scan(targets, cached, [.. discovered.Unreachable.Select(l => l.Path)], request.Full, callbacks.Progress, cancellationToken);

        // Read last, so a profile copied while the run was scanning is seen by the next run's board and not lost between two reads (plan 4, D2).
        return new ScanOutcome(discovery, content, watch.Elapsed) { Gsx = ReadGsx(request.ShowGsx) };
    }

    /// <summary>
    /// Reads these copies again on the caller's thread, without a run (#47): with <paramref name="full"/> all of them, else the changed ones.
    /// A copy whose Library does not answer is left out, so it stays as it was.
    /// </summary>
    /// <param name="known">The contents of the latest scan.</param>
    public PackageReread Reread(IEnumerable<PackageCopy> copies, IReadOnlyList<PackageContent> known, bool full)
    {
        var looked = new List<PackageCopy>();
        var found = new List<PackageCopy>();
        foreach (var copy in copies.Where(c => Directory.Exists(c.Library.Path)))
        {
            var manifest = Path.Combine(copy.Path, "manifest.json");
            try
            {
                // Unlike File.Exists, it tells a file that is gone from one that may not be looked at.
                File.GetAttributes(manifest);
                found.Add(copy with { Manifest = ManifestReader.Read(manifest) });
            }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
            {
                // Gone: looked at and not found.
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            looked.Add(copy);
        }

        var paths = looked.Select(c => PathNormalizer.Normalize(c.Path)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Only the rows of these copies: the scanner removes every row it is given that has no target.
        var content = new ContentScanner(reader, cache).Scan(
            [.. found.Select(c => new ScanTarget(c.Name, PathNormalizer.Normalize(c.Path), PackageSource.Library, c.Manifest))],
            [.. known.Where(c => paths.Contains(PathNormalizer.Normalize(c.Path)))],
            [], full, null, disposal.Token);
        return new PackageReread(looked, found, content);
    }

    /// <summary>Reads the GSX folder now; with GSX turned off it is not touched and counts as missing (#36).</summary>
    public GsxFolderContent ReadGsx(bool showGsx) => showGsx && gsxFolder is not null ? GsxFolderReader.Read(gsxFolder) : GsxFolderContent.Missing;
}
