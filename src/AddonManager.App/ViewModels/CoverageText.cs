using AddonManager.Core.FirstRun;

namespace AddonManager.App.ViewModels;

/// <summary>The link coverage as the first-run screen and Settings show it.</summary>
public static class CoverageText
{
    public const string NotCoveredTitle = "Not covered (no Library holds them)";
    public const string NotCountedTitle = "Not counted (made by other tools)";

    public static (string Summary, IReadOnlyList<string> NotCovered, IReadOnlyList<string> NotCounted) From(CoverageReport report)
        => ($"{report.Covered} of {report.Counted} links covered",
            [.. report.NotCovered.Select(e => $"{e.Name} ({e.Target})")],
            [.. report.NotCounted.Select(e => e.Name)]);
}
