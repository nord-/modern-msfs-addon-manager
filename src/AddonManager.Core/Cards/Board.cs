using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;

namespace AddonManager.Core.Cards;

/// <summary>
/// The derived card wall (spec 6.4, 10). <c>Cards</c> are every stored card with a Package that can be seen, and one per built-in aircraft and airport that is on none of them.
/// </summary>
public sealed record Board(IReadOnlyList<Card> Cards)
{
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    /// <summary>The rings of the World Map, sorted by ICAO code.</summary>
    public IReadOnlyList<AirportRing> Rings { get; init; } = [];

    /// <summary>False when the user turned GSX off (#36): nothing about GSX is shown, not even that a profile is missing.</summary>
    public bool ShowsGsx { get; init; } = true;

    /// <summary>What the app has per ICAO code; the rings and the flight read the same facts.</summary>
    public IReadOnlyDictionary<AirportCode, AirportFacts> Airports { get; init; } = new Dictionary<AirportCode, AirportFacts>();

    /// <summary>False when there is no GSX folder to read, so no profile can be said to be missing.</summary>
    public bool KnowsGsx { get; init; } = true;

    /// <summary>The added tags of each stored card that is not shown, such as a profile-only card while GSX is off; Settings lists them too (#69).</summary>
    public IReadOnlyList<IReadOnlyList<string>> HiddenTags { get; init; } = [];

    /// <summary>The built-in aircraft with a type designator, by Package name.</summary>
    public IReadOnlyList<BuiltInAircraft> BuiltInAircraft { get; init; } = [];

    /// <summary>The cards of a section and tab, in display order.</summary>
    public IEnumerable<Card> On(Category section, CardTab tab) => Cards.Where(c => c.Section == section && c.Tab == tab);

    /// <summary>The card with an id.</summary>
    public Card? Find(long id) => Cards.FirstOrDefault(c => c.Id == id);

    /// <summary>The card that holds a Package.</summary>
    public Card? CardOf(PackageKey package) => Cards.FirstOrDefault(c => c.Packages.Any(p => p.Kind == package.Kind && p.Name == package.Name));

    /// <summary>Scenery cards that hold <paramref name="code"/>, by name, then id.</summary>
    public IReadOnlyList<Card> CardsAt(AirportCode code)
        => [.. Cards
            .Where(c => c.Section == Category.Scenery && c.Codes.Contains(code))
            .OrderBy(c => c.Name, Names)
            .ThenBy(c => c.Id)];

    /// <summary>The card a map marker opens (spec 10): the oldest card whose only ICAO code is <paramref name="code"/>, else the first card at it by name.</summary>
    public Card? MarkerCard(AirportCode code)
        => Cards.Where(c => c.Codes.Count == 1 && c.Codes[0] == code).MinBy(c => c.Id)
           ?? CardsAt(code).FirstOrDefault();
}

/// <summary>A built-in aircraft with the type designators its own aircraft have.</summary>
public sealed record BuiltInAircraft(BuiltInPart Part, IReadOnlyList<string> TypeDesignators);

/// <summary>One card: a stored one, or one the board makes for a built-in aircraft or airport (<see cref="IsStored"/>).</summary>
public sealed record Card(
    long Id,
    Category Section,
    CardTab Tab,
    string Name,
    string? ImagePath,
    IReadOnlyList<AirportCode> Codes,
    string? AirportName,
    IReadOnlyList<CardPackage> Packages,
    IReadOnlyList<string> TypeDesignators,
    CardState State,
    IReadOnlyList<BuiltInPart> BuiltIns)
{
    /// <summary>False for the card of a built-in aircraft (#71) or airport (#76): it has a negative id and no Packages, and cannot be merged or moved. Its name, image and tags can be changed (#76).</summary>
    public bool IsStored => Id > 0;

    /// <summary>A Package of the card has two or more copies.</summary>
    public bool HasDuplicates => Packages.Any(p => p.Copies.Count > 1);

    /// <summary>A Package of the card that is on replaces an airport the sim has, instead of only adding to it.</summary>
    public bool ReplacesBuiltIn => Packages.Any(p => p.On && p.Replaces.Any(code => BuiltIns.Any(b => b.Code == code)));

    /// <summary>The airports that a Package of the card and another one, on any card, both replace while on.</summary>
    public IReadOnlyList<AirportConflict> Conflicts { get; init; } = [];

    /// <summary>More than one ICAO code: the card shows as "(several)".</summary>
    public bool Several => Codes.Count > 1;

    /// <summary>What the card sorts by: its first ICAO code, or an Aircraft card's first type designator; null when it has neither.</summary>
    public string? SortCode => Section switch
    {
        Category.Scenery => Codes.Count > 0 ? Codes[0].Value : null,
        Category.Aircraft => TypeDesignators.Count > 0 ? TypeDesignators[0] : null,
        _ => null,
    };

    /// <summary>The code shown before the title: "(several)" for several ICAO codes, else <see cref="SortCode"/>.</summary>
    public string? TitleCode => Several ? "(several)" : SortCode;

    /// <summary>The image without the user's choice; shown when the chosen one cannot be loaded.</summary>
    public string? AutomaticImagePath { get; init; }

    /// <summary>The built-in aircraft the user put the card on (#74); also one of <see cref="BuiltIns"/>.</summary>
    public BuiltInPart? LinkedBuiltIn { get; init; }

    /// <summary>The card's tags (<see cref="CardTags"/>), sorted by name.</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>The GSX status of the card's first ICAO code (spec 8); <c>None</c> for a card without ICAO codes. The wall shows it on Airports only.</summary>
    public GsxMark Gsx { get; init; }

    /// <summary>The GSX facts of each ICAO code of the card, in <see cref="Codes"/> order.</summary>
    public IReadOnlyList<GsxAirport> GsxAirports { get; init; } = [];
}

/// <summary>An airport that two or more Packages replace while on, with their names.</summary>
public sealed record AirportConflict(AirportCode Code, IReadOnlyList<string> Packages);

/// <summary>A Package on a card, with what the card list shows about it. <c>Removable</c>: the dialog offers "Remove" (Not found).</summary>
public sealed record CardPackage(
    PackageKind Kind,
    PackageName Name,
    string DisplayName,
    string Path,
    string? Version,
    LibraryRoot? Library,
    PackageSource Source,
    Presence Presence,
    LockReason Lock,
    AircraftPlace? Aircraft,
    IReadOnlyList<PackageCopy> Copies,
    IReadOnlyList<AirportCode> Codes,
    bool On,
    bool CanSwitch,
    bool Removable)
{
    /// <summary>The manifest's creator; null when not read.</summary>
    public string? Creator { get; init; }

    /// <summary>The Package's thumbnail, also when it is not found (the last scanned value).</summary>
    public string? ThumbnailPath { get; init; }

    /// <summary>The type designators of the Package's own aircraft configs.</summary>
    public IReadOnlyList<string> TypeDesignators { get; init; } = [];

    /// <summary>A GSX profile that is turned off.</summary>
    public bool Off { get; init; }

    /// <summary>The ICAO codes of the airports the Package replaces.</summary>
    public IReadOnlyList<AirportCode> Replaces { get; init; } = [];

    /// <summary>A GSX profile's scenario; null for other Packages and when the file names none.</summary>
    public string? Scenario { get; init; }

    /// <summary>The records (name and position) of the Airports among <see cref="Codes"/>, also when not found.</summary>
    public IReadOnlyList<AirportRecord> Airports { get; init; } = [];

    /// <summary>The ICAO codes the Package's own content (or profile file name) gives it, without the card's.</summary>
    public IReadOnlyList<AirportCode> OwnCodes { get; init; } = [];
}
