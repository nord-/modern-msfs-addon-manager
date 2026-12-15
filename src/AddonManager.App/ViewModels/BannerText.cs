using AddonManager.Core.Cards;
using AddonManager.Core.Content;

namespace AddonManager.App.ViewModels;

/// <summary>The lines of the banner above the wall, in the order the spec shows them.</summary>
public static class BannerText
{
    public static IReadOnlyList<string> Lines(Banner? banner, ScanProgress? progress, string? error, string gsxFolder)
    {
        var lines = new List<string>();
        if (error is not null)
            lines.Add(error);
        if (progress is not null)
            lines.Add($"Scanning… {progress.Done} of {progress.Total}");
        if (banner is null)
            return lines;

        if (banner.GsxFolderMissing)
            lines.Add($"GSX folder missing: {gsxFolder}");
        return lines;
    }
}
