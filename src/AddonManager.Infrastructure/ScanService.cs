using System.Diagnostics;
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
public sealed class ScanService(IPackageContentReader reader, IScanCache cache, string communityPath, ISimManagedPackages simManaged, string? gsxFolder = null) : IDisposable
{
    /// <param name="FixedSections">The names of Packages whose menu section is fixed; every other Package is read again on each run.</param>
    /// <param name="CardedPaths">The memo paths of the Packages that are on a card.</param>
    private sealed record Snapshot(IReadOnlyList<LibraryRoot> Libraries, ContentSettings Settings, IReadOnlySet<PackageName> FixedSections, IReadOnlyList<string> CardedPaths);

    private sealed record Request(bool Full, Snapshot Snapshot, ScanCallbacks Callbacks)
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
                var snapshot = new Snapshot(
                    [.. state.Libraries],
                    state.Content.Clone(),
                    state.Packages.Where(p => p.Value.Section is not null).Select(p => p.Key).ToHashSet(),
                    [.. state.Packages.Values.Where(p => p.CardId is not null && p.Memo is not null).Select(p => p.Memo!.Path)]);
                StartRun(new Request(full, snapshot, callbacks ?? NoCallbacks));
            }

            task = current!.Completion.Task;
        }

        return cancellationToken.CanBeCanceled ? task.WaitAsync(cancellationToken) : task;
    }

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
        var (libraries, settings, fixedSections, cardedPaths) = request.Snapshot;
        var callbacks = request.Callbacks;

        // The only cache read of the run: startup results, provisional categories and the scan all use these rows.
        var cached = cache.LoadAll();
        if (callbacks.OnCached is { } onCached)
            onCached(cached, ContentAnalyzer.Analyze(cached, settings));
        cancellationToken.ThrowIfCancellationRequested();

        var discovered = LibraryScanner.Discover(libraries);
        var index = new PackageIndex(discovered.Packages, libraries, discovered.Unreachable, discovered.Inaccessible);
        var community = CommunityClassifier.Classify(new CommunityReader(communityPath).Read(), index);
        var targets = ScanTargetCollector.Collect(community, communityPath, index, simManaged);
        var discovery = new DiscoveryOutcome(
            index, community, targets, ProvisionalCategories(targets, cached, cancellationToken),
            PresentOutside(cardedPaths, libraries, cancellationToken), discovered.Inaccessible);
        callbacks.OnDiscovered?.Invoke(discovery);

        // A Package without a fixed section may still be settling, or has never been read settled: read it again every run. Sim-managed Packages never get a section.
        var forceRead = targets
            .Where(t => t.Source != PackageSource.SimManaged && !fixedSections.Contains(t.Name))
            .Select(t => t.Path)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var scanner = new ContentScanner(reader, cache);
        var content = scanner.Scan(targets, cached, [.. discovered.Unreachable.Select(l => l.Path)], request.Full, forceRead, callbacks.Progress, cancellationToken);
        var analysis = ContentAnalyzer.Analyze(content.Contents, settings);

        // Read last, so a profile copied while the run was scanning is seen by the next run's board and not lost between two reads (plan 4, D2).
        var gsx = gsxFolder is null ? GsxFolderContent.Missing : GsxFolderReader.Read(gsxFolder);
        return new ScanOutcome(discovery, content, analysis, watch.Elapsed) { Gsx = gsx };
    }

    // Paths under any registered Library (also an offline one) are the Library's business; the rest are checked on disk.
    private static SortedSet<string> PresentOutside(IReadOnlyList<string> cardedPaths, IReadOnlyList<LibraryRoot> libraries, CancellationToken cancellationToken)
    {
        var present = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in cardedPaths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var normalised = PathNormalizer.Normalize(path);
            if (!libraries.Any(l => PathNormalizer.IsUnder(normalised, l.Path)) && Directory.Exists(normalised))
                present.Add(normalised);
        }

        return present;
    }

    // Sim-managed Packages are never switched, so their provisional Category isn't needed.
    private Dictionary<string, Category> ProvisionalCategories(IReadOnlyList<ScanTarget> targets, IReadOnlyList<PackageContent> cached, CancellationToken cancellationToken)
    {
        var hasBglByPath = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in cached)
            hasBglByPath[PathNormalizer.Normalize(row.Path)] = row.HasBgl;

        var categories = new Dictionary<string, Category>(StringComparer.OrdinalIgnoreCase);
        foreach (var target in targets.Where(t => t.Source != PackageSource.SimManaged))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var hasBgl = hasBglByPath.TryGetValue(target.Path, out var known) ? known : HasBglOrUnknown(target.Path);
            categories[target.Path] = CategoryRules.Provisional(target.Manifest.ContentType, hasBgl);
        }

        return categories;
    }

    private bool? HasBglOrUnknown(string path)
    {
        try
        {
            return reader.HasBgl(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
