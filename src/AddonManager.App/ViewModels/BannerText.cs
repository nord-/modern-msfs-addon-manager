using AddonManager.Core.Content;

namespace AddonManager.App.ViewModels;

/// <summary>The lines of the banner above the wall, in the order the spec shows them.</summary>
public static class BannerText
{
    public static IReadOnlyList<string> Lines(ScanProgress? progress, string? error)
    {
        var lines = new List<string>();
        if (error is not null)
            lines.Add(error);
        if (progress is not null)
            lines.Add($"Scanning… {progress.Done} of {progress.Total}");
        return lines;
    }
}
