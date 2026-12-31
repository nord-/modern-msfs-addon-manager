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
    private sealed record Request(bool Full, IReadOnlyList<LibraryRoot> Libraries, bool ShowGsx, ScanCallbacks Callbacks, KnownPackages? Only)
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
    /// is cancelled by <see cref="Dispose"/> alone. With <paramref name="only"/> the Libraries are not searched.
    /// </summary>
    public Task<ScanOutcome> RunAsync(UserState state, bool full, ScanCallbacks? callbacks = null, KnownPackages? only = null,
        CancellationToken cancellationToken = default)
    {
        Task<ScanOutcome> task;
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (current is null)
            {
                StartRun(new Request(full, [.. state.Libraries], state.ShowGsx, callbacks ?? NoCallbacks, only));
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
        if (request.Only is { } only)
            return RunFolders(request, only, watch, cancellationToken);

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
    /// The scan of <see cref="KnownPackages.Folders"/> alone (#47, #80): a Package that is there is read, one that is gone is removed. A
    /// folder outside every Library, or in one that does not answer, is left out, so it stays as it was.
    /// </summary>
    private ScanOutcome RunFolders(Request request, KnownPackages only, Stopwatch watch, CancellationToken cancellationToken)
    {
        var input = only.Input;
        var looked = new List<string>();
        var found = new List<PackageCopy>();
        foreach (var folder in only.Folders.Select(f => PathNormalizer.Normalize(f)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (LibraryRoots.Innermost(input.Index.Libraries, folder) is not { } library || !Directory.Exists(library.Path))
                continue;

            var manifest = Path.Combine(folder, "manifest.json");
            try
            {
                // Unlike File.Exists, it tells a file that is gone from one that may not be looked at.
                File.GetAttributes(manifest);
                found.Add(new PackageCopy(new PackageName(Path.GetFileName(folder)), folder, library, ManifestReader.Read(manifest)));
            }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
            {
                // Gone: looked at and not found.
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            looked.Add(folder);
        }

        var targets = found.Select(c => new ScanTarget(c.Name, c.Path, PackageSource.Library, c.Manifest)).ToList();
        // Only the rows of these folders: the scanner removes every row it is given that has no target.
        var paths = looked.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var content = new ContentScanner(reader, cache).Scan(targets,
            [.. input.Contents.Where(c => paths.Contains(PathNormalizer.Normalize(c.Path)))],
            [], request.Full, request.Callbacks.Progress, cancellationToken);

        var merged = input.WithReread(new PackageReread(looked, found, content));
        var community = CommunityClassifier.Classify(new CommunityReader(communityPath).Read(), merged.Index);
        var discovery = new DiscoveryOutcome(merged.Index, community, targets, merged.Index.Inaccessible);
        request.Callbacks.OnDiscovered?.Invoke(discovery);

        return new ScanOutcome(discovery, content with { Contents = merged.Contents, FailedPaths = merged.Failed }, watch.Elapsed)
        {
            Gsx = ReadGsx(request.ShowGsx),
        };
    }

    /// <summary>Reads the GSX folder now; with GSX turned off it is not touched and counts as missing (#36).</summary>
    public GsxFolderContent ReadGsx(bool showGsx) => showGsx && gsxFolder is not null ? GsxFolderReader.Read(gsxFolder) : GsxFolderContent.Missing;
}
