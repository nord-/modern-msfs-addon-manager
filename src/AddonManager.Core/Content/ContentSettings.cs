using System.Text.RegularExpressions;
using AddonManager.Core.Packages;

namespace AddonManager.Core.Content;

/// <summary>The built-in content-scan rules: the exclusion patterns, the stop words and the most ICAO codes a Package may have (C4, C5). Nothing here is stored or set by the user.</summary>
public static class ContentSettings
{
    /// <summary>A Package with more distinct ICAO codes in its records than this is excluded (C4).</summary>
    public const int MaxAirportCodes = 10;

    public static readonly IReadOnlyList<string> DefaultExclusionPatterns =
        ["navigraph-navdata*", "*-point-of-interest", "fsdreamteam-gsx-world-of-jetways*", "microsoft-airport-voloport", "neofly-*"];

    public static readonly IReadOnlyList<string> DefaultStopList = ["PACK", "SAVE", "SWIM", "SANS"];

    private static readonly Regex[] ExclusionMatchers = [.. DefaultExclusionPatterns
        .Select(p => new Regex("^" + Regex.Escape(p).Replace("\\*", ".*") + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline))];

    /// <summary>Whole-name, case-insensitive match against the exclusion patterns; <c>*</c> is the only wildcard.</summary>
    public static bool MatchesExclusion(PackageName name) => ExclusionMatchers.Any(r => r.IsMatch(name.Value));

    public static bool IsStopWord(string token) => DefaultStopList.Contains(token, StringComparer.OrdinalIgnoreCase);
}
