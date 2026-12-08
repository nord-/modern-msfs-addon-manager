using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.FirstRun;
using AddonManager.Core.Packages;

namespace AddonManager.App.Session;

public enum SessionPhase { Starting, NeedsPackagesRoot, FirstRun, Scanning, Ready, Failed }

/// <summary>
/// What the window shows. <c>Board</c> is set from the first Ready on and kept while a later run scans; <c>Progress</c> is set while a run reads content; <c>Error</c> is the
/// banner's error line (Ready) or the message of the error screen (Failed); <c>CanRetry</c> is true for a Failed that came from a run.
/// <c>LinksWaiting</c> is true while links to moved add-ons wait for the sim to exit. <c>Libraries</c> is the session's snapshot of the registered
/// Libraries, a new list only when the list changes (so its reference tells a change); <c>Coverage</c> is the link coverage over them.
/// </summary>
public sealed record SessionView(
    SessionPhase Phase, Board? Board, ScanProgress? Progress, string? Error, bool CanRetry = false, bool LinksWaiting = false)
{
    public IReadOnlyList<LibraryRoot> Libraries { get; init; } = [];

    public CoverageReport? Coverage { get; init; }
}
