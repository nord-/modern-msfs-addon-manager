using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;

namespace AddonManager.App.Session;

public enum SessionPhase { Starting, NeedsPackagesRoot, FirstRun, Scanning, Ready, Failed }

/// <summary>
/// What the window shows. <c>Board</c> is set from the first Ready on and kept while a later run scans; <c>Progress</c> is set while a run without a board reads content; <c>Error</c> is the
/// banner's error line (Ready) or the message of the error screen (Failed); <c>CanRetry</c> is true for a Failed that came from a run;
/// <c>DamagedFile</c> is the damaged user data file of a Failed, which the user may delete.
/// <c>Libraries</c> is the session's snapshot of the registered
/// Libraries, a new list only when the list changes (so its reference tells a change).
/// </summary>
public sealed record SessionView(
    SessionPhase Phase, Board? Board, ScanProgress? Progress, string? Error, bool CanRetry = false, string? DamagedFile = null)
{
    public IReadOnlyList<LibraryRoot> Libraries { get; init; } = [];

    /// <summary>A scan runs, whatever the phase: with a wall it stays up (Ready), without one the phase is Scanning.</summary>
    public bool IsScanning { get; init; }
}
