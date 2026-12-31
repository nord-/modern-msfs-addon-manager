using AddonManager.Core.Cards;
using AddonManager.Core.Community;
using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;

namespace AddonManager.Infrastructure;

/// <param name="Targets">Every Package folder the run scans, in load order.</param>
/// <param name="Inaccessible">Folders below a reachable Library root that discovery could not list, normalised and sorted; Packages below them may exist but were not found.</param>
public sealed record DiscoveryOutcome(
    PackageIndex Index,
    IReadOnlyList<ClassifiedEntry> Community,
    IReadOnlyList<ScanTarget> Targets,
    IReadOnlyList<string> Inaccessible);

/// <param name="Elapsed">The wall time of the whole run, from its start (cache load included) until the contents are read.</param>
public sealed record ScanOutcome(DiscoveryOutcome Discovery, ContentScanResult Content, TimeSpan Elapsed)
{
    private ContentAnalysis? analysis;

    /// <summary>The contents analysed without any cards, made when first asked for; the CLI prints it. A board analyses with its cards.</summary>
    public ContentAnalysis Analysis => analysis ??= ContentAnalyzer.Analyze(Content.Contents);

    /// <summary>The GSX folder as read at the end of the run; never cached. <see cref="GsxFolderContent.Missing"/> when the service has no GSX folder.</summary>
    public GsxFolderContent Gsx { get; init; } = GsxFolderContent.Missing;

    /// <summary>The input for a board drawn from this completed run. Callers still re-analyse it against the current cards.</summary>
    public BoardInput ToBoardInput()
        => new BoardInput(Discovery.Index, Discovery.Community, Content.Contents, ContentAnalyzer.Analyze([]), ScanComplete: true)
        {
            Failed = Content.FailedPaths,
        }.WithGsx(Gsx);
}

/// <summary>A scan of these Package folders alone: everything else stays as <paramref name="Input"/> has it.</summary>
public sealed record KnownPackages(BoardInput Input, IReadOnlyList<string> Folders);

/// <summary>Called on the scan thread.</summary>
public sealed record ScanCallbacks(
    Action<DiscoveryOutcome>? OnDiscovered = null,
    IProgress<ScanProgress>? Progress = null);
