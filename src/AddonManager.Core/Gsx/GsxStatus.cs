using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;

namespace AddonManager.Core.Gsx;

/// <summary>What the card wall shows for an Airport's GSX profile (spec 8).</summary>
public enum GsxMark { None, Installed, Missing, TwoProfiles }

/// <summary>The GSX facts of one Airport code.</summary>
public sealed record GsxAirport(AirportCode Code, GsxMark Status, IReadOnlyList<PackageName> Active, string SearchLink);

/// <summary>The status per Airport (spec 8). Pure.</summary>
public static class GsxStatus
{
    public const string SearchTemplate = "https://flightsim.to/miscellaneous/gsx-pro?q={code}";

    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    public static string SearchLink(AirportCode code) => SearchTemplate.Replace("{code}", code.Value.ToLowerInvariant());

    /// <summary>Active profiles are the Found profile Packages at the code, whatever their card. No active profile is Missing, one is Installed, more are Two profiles.</summary>
    public static GsxAirport For(AirportCode code, IReadOnlyList<PackageSummary> profiles)
    {
        var active = profiles
            .Where(p => p.Presence == Presence.Found && p.Codes.Contains(code))
            .Select(p => p.Name)
            .OrderBy(n => n.Value, Names)
            .ToList();
        var status = active.Count switch
        {
            0 => GsxMark.Missing,
            1 => GsxMark.Installed,
            _ => GsxMark.TwoProfiles,
        };

        return new GsxAirport(code, status, active, SearchLink(code));
    }
}
