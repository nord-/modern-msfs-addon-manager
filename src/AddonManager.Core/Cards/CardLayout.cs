using AddonManager.Core.Content;
using AddonManager.Core.Packages;

namespace AddonManager.Core.Cards;

/// <summary>
/// How one card shows: section, tab, ICAO codes, name and image. The user's name and image win; the board computes the rest.
/// </summary>
internal sealed record CardLayout(
    Category Section,
    CardTab Tab,
    IReadOnlyList<AirportCode> Codes,
    string? AirportName,
    string Name,
    string? ImagePath,
    string? AutomaticImagePath)
{
    /// <summary>The layout of a card; <paramref name="packages"/> must be sorted by name and not empty.</summary>
    public static CardLayout Compute(CardRecord card, IReadOnlyList<PackageSummary> packages, ContentAnalysis analysis)
    {
        var section = card.Section;
        // Codes are kept on a card moved out of Scenery but used only there, so nothing downstream checks the section.
        IReadOnlyList<AirportCode> codes = section != Category.Scenery ? [] : [.. card.Codes];
        var linked = Linked(card, analysis);
        var tab = CardTabs.For(section, codes.Count > 0, linked is not null || packages.Any(p => p.Aircraft is not null));

        // The analysis knows only present content; a Package that is now Not found still carries the names it was last seen with.
        var airportName = codes.Count == 1
            ? analysis.Airports.TryGetValue(codes[0], out var airport) && !string.IsNullOrWhiteSpace(airport.Name)
                ? airport.Name
                : packages.SelectMany(p => p.Airports).FirstOrDefault(r => r.Code == codes[0] && !string.IsNullOrWhiteSpace(r.Name))?.Name
            : null;

        // The user's name and image always win (rule R6); the rest is the fallback chain of spec 6.5.
        // GSX profiles never name a card or give it an image (spec 6.5).
        // A livery or an added part comes after the aircraft it belongs to.
        var sources = packages.Where(p => p.Kind != PackageKind.GsxProfile).OrderBy(p => p.Aircraft?.Extends == true).ToList();

        var name = card.Name
            ?? (linked is null ? null : TitleOrName(linked))
            ?? SceneryName(section, codes, airportName)
            ?? AircraftName(section, sources, analysis)
            ?? (sources.Count > 0 ? sources[0].DisplayName : ProfileName(codes, packages));
        // A card of a built-in aircraft shows that aircraft's picture when a mod is on it (#74), else a livery's, else the aircraft's.
        var builtIn = section == Category.Aircraft ? sources.Where(p => p.Aircraft?.Kind == AircraftPlaceKind.BuiltIn).ToList() : [];
        var builtInImage = builtIn.Count > 0 ? analysis.Aircraft.BuiltIn(builtIn[0].Aircraft!.Name)?.ThumbnailPath : null;
        var automaticImage = linked?.ThumbnailPath
            ?? (builtIn.Any(p => !p.Aircraft!.Extends) ? builtInImage : null)
            ?? sources.FirstOrDefault(p => p.ThumbnailPath is not null)?.ThumbnailPath
            ?? builtInImage;
        return new CardLayout(section, tab, codes, airportName, name, card.ImagePath ?? automaticImage, automaticImage);
    }

    /// <summary>The built-in aircraft the user put the card on, while it is installed.</summary>
    internal static PackageContent? Linked(CardRecord card, ContentAnalysis analysis)
        => card is { Section: Category.Aircraft, BuiltIn: { } name } ? analysis.Aircraft.BuiltIn(name) : null;

    /// <summary>The display name of a Sim-managed Package: its manifest title, else its folder name.</summary>
    internal static string TitleOrName(PackageContent content)
        => !string.IsNullOrWhiteSpace(content.Manifest.Title) ? content.Manifest.Title : content.Name.Value;

    /// <summary>
    /// The name of a card of GSX profiles only that the one-ICAO rule did not name (spec 6.5): its ICAO codes, else, for a card with none (moved out
    /// of Scenery), the distinct ICAO codes of its profiles, sorted; never empty.
    /// </summary>
    private static string ProfileName(IReadOnlyList<AirportCode> codes, IReadOnlyList<PackageSummary> profiles)
    {
        IEnumerable<AirportCode> shown = codes.Count > 0 ? codes : profiles.SelectMany(p => p.OwnCodes).Distinct().OrderBy(c => c.Value, StringComparer.Ordinal);
        var joined = string.Join(", ", shown.Select(c => c.Value));
        return joined.Length > 0 ? joined : profiles[0].DisplayName;
    }

    /// <summary>A Scenery card with exactly one ICAO code whose Airport has a known name: "EHAM Schiphol".</summary>
    internal static string? SceneryName(Category section, IReadOnlyList<AirportCode> codes, string? airportName)
        => section == Category.Scenery && codes.Count == 1 && airportName is not null ? $"{codes[0].Value} {airportName}" : null;

    /// <summary>An Aircraft card: its first add-on aircraft Package by name, else the built-in aircraft it shows.</summary>
    private static string? AircraftName(Category section, IReadOnlyList<PackageSummary> packages, ContentAnalysis analysis)
    {
        if (section != Category.Aircraft)
        {
            return null;
        }

        var addOn = packages.FirstOrDefault(p => p.Aircraft is { Kind: AircraftPlaceKind.Container, Extends: false });
        if (addOn is not null)
        {
            return addOn.DisplayName;
        }

        var onBuiltIn = packages.FirstOrDefault(p => p.Aircraft?.Kind == AircraftPlaceKind.BuiltIn);
        return onBuiltIn is not null && analysis.Aircraft.BuiltIn(onBuiltIn.Aircraft!.Name) is { } aircraft ? TitleOrName(aircraft) : null;
    }
}
