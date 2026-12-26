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

/// <param name="Elapsed">The wall time of the whole run, from its start (cache load included) until the analysis is done.</param>
public sealed record ScanOutcome(DiscoveryOutcome Discovery, ContentScanResult Content, ContentAnalysis Analysis, TimeSpan Elapsed)
{
    /// <summary>The GSX folder as read at the end of the run; never cached. <see cref="GsxFolderContent.Missing"/> when the service has no GSX folder.</summary>
    public GsxFolderContent Gsx { get; init; } = GsxFolderContent.Missing;

    /// <summary>The input for a board drawn from this completed run. Callers still re-analyse it against the current cards.</summary>
    public BoardInput ToBoardInput()
        => new BoardInput(Discovery.Index, Discovery.Community, Content.Contents, Analysis, ScanComplete: true)
        {
            Failed = Content.FailedPaths,
        }.WithGsx(Gsx);
}

/// <summary>Called on the scan thread.</summary>
public sealed record ScanCallbacks(
    Action<DiscoveryOutcome>? OnDiscovered = null,
    IProgress<ScanProgress>? Progress = null);
