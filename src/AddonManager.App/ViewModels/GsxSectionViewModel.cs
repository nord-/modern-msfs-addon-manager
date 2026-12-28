using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;

namespace AddonManager.App.ViewModels;

/// <summary>One GSX profile of the card's codes: its file name and "by creator · version · for scenario", <c>null</c> when all are missing.</summary>
public sealed record GsxProfileRow(string Name, string? Detail, string Path, bool On);

/// <summary>The line for an ICAO code with no GSX profile that is on; <c>AllOff</c> when it has profiles, all turned off.</summary>
public sealed record GsxNoProfileRow(AirportCode Code, bool AllOff = false)
{
    public string Text => AllOff ? $"No GSX profile is on for {Code.Value}." : $"No GSX profile for {Code.Value}.";
}

/// <summary>
/// The GSX section of the card dialog. <c>Rows</c> holds <see cref="GsxProfileRow"/> and <see cref="GsxNoProfileRow"/>; <c>SearchLink</c>
/// is the one search button for the card's first code, or <c>null</c> when it has no code.
/// </summary>
public sealed record GsxSectionViewModel(IReadOnlyList<object> Rows, string? SearchLink)
{
    /// <summary>The section while GSX is turned off.</summary>
    public static readonly GsxSectionViewModel Hidden = new([], null);

    public bool IsVisible => SearchLink is not null || Rows.Count > 0;

    public static GsxSectionViewModel Build(Card card)
    {
        var rows = new List<object>();
        foreach (var code in card.Codes)
        {
            // No entry means there is no GSX folder, so nothing is known about the code.
            if (card.GsxAirports.FirstOrDefault(a => a.Code == code) is not { } airport)
                continue;
            rows.AddRange(airport.Profiles.Select(p => Row(p.DisplayName, p.Creator, p.Version, p.Scenario, p.Path, !p.Off)));
            if (airport.Status == GsxMark.Missing)
                rows.Add(new GsxNoProfileRow(code, airport.Profiles.Count > 0));
        }

        // A profile on the card whose code the card lacks (removed, or moved out of Scenery) is listed last, so it never hides.
        rows.AddRange(card.Packages
            .Where(p => p.Kind == PackageKind.GsxProfile && p.Presence == Presence.Found && !p.Codes.Any(card.Codes.Contains))
            .Select(p => Row(p.DisplayName, p.Creator, p.Version, p.Scenario, p.Path, !p.Off)));

        return new GsxSectionViewModel(rows, card.Codes.Count > 0 ? GsxStatus.SearchLink(card.Codes[0]) : null);
    }

    private static GsxProfileRow Row(string name, string? creator, string? version, string? scenario, string path, bool on)
    {
        var detail = CardText.Join(Prefixed("by ", creator), CardText.Version(version), Prefixed("for ", scenario));
        return new GsxProfileRow(name, detail.Length == 0 ? null : detail, path, on);
    }

    private static string? Prefixed(string prefix, string? value) => string.IsNullOrWhiteSpace(value) ? null : prefix + value.Trim();
}
