using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;

namespace AddonManager.Core.State;

/// <summary>Everything the link engine stores for the user (spec 11).</summary>
public sealed class UserState
{
    public List<LibraryRoot> Libraries { get; set; } = [];

    /// <summary>What is stored per Package (its card and the facts last seen), kept also while a Package can't be found (spec 11).</summary>
    public Dictionary<PackageName, PackageState> Packages { get; set; } = [];

    /// <summary>What is stored per GSX profile Package, by file name; a separate kind from <see cref="Packages"/>, so a folder and a profile of one name are two Packages (rule R1).</summary>
    public Dictionary<PackageName, PackageState> Profiles { get; set; } = [];

    /// <summary>Stored cards; a Package is on at most one, and a card has at least one Package (rule R2), or holds what the user chose for a built-in aircraft or airport (#76).</summary>
    public List<CardRecord> Cards { get; set; } = [];

    /// <summary>The Packages root (the folder holding Community and Official) when the user picked it; null when it is found from <c>UserCfg.opt</c>.</summary>
    public string? PackagesRoot { get; set; }

    /// <summary>Whether GSX profiles are read and shown (#36). Off, the app acts as if there were no GSX folder, and the stored profiles are kept.</summary>
    public bool ShowGsx { get; set; } = true;

    /// <summary>The Navigraph alias or Pilot ID the latest flight plan is asked for with (#45); null when none is set.</summary>
    public string? SimBriefName { get; set; }

    /// <summary>The saved filters of each menu section (#66), in the order they were added.</summary>
    public IReadOnlyDictionary<Category, IReadOnlyList<string>> Filters { get; set; } = new Dictionary<Category, IReadOnlyList<string>>();

    /// <summary>Whether the wall shows the built-in airports that have no add-on or GSX profile (#76).</summary>
    public bool ShowBuiltInAirports { get; set; }

    /// <summary>The id the next card gets; ids are never reused (rule R1).</summary>
    public long NextCardId { get; set; } = 1;

    /// <summary>Makes a card with the next id and stores it. A new card gets ICAO codes only in Scenery; the caller puts Packages on it.</summary>
    public CardRecord NewCard(Category section, IEnumerable<AirportCode> codes, DateTimeOffset now)
    {
        var card = new CardRecord
        {
            Id = NextCardId++,
            Created = now,
            Section = section,
        };

        if (section == Category.Scenery)
        {
            foreach (var code in codes.Where(c => c != default))
            {
                card.AddCode(code);
            }
        }

        Cards.Add(card);
        return card;
    }

    public CardRecord? FindCard(long id) => Cards.FirstOrDefault(c => c.Id == id);

    /// <summary>The oldest Aircraft card put on a built-in aircraft; one without Packages holds the name, image and tags of that aircraft's own card (#76).</summary>
    public CardRecord? BuiltInCard(string aircraft)
        => Cards.Where(c => c.Section == Category.Aircraft && string.Equals(c.BuiltIn, aircraft, StringComparison.OrdinalIgnoreCase)).MinBy(c => c.Id);

    /// <summary>The oldest Scenery card of exactly this ICAO code; while no card shows it, it holds the name, image and tags of the built-in airport's own card (#76).</summary>
    public CardRecord? AirportCard(AirportCode code)
        => Cards.Where(c => c.Section == Category.Scenery && c.Codes.Count == 1 && c.Codes[0] == code).MinBy(c => c.Id);

    /// <summary>The stored card behind the card of a built-in aircraft or airport, if any.</summary>
    public CardRecord? StoredFor(Card builtIn)
        => builtIn.Section == Category.Scenery ? AirportCard(builtIn.Codes[0]) : BuiltInCard(builtIn.BuiltIns[0].Name.Value);

    /// <summary>The stored states of one kind of Package.</summary>
    private Dictionary<PackageName, PackageState> StatesOf(PackageKind kind) => kind == PackageKind.Folder ? Packages : Profiles;

    /// <summary>The card a Package is on.</summary>
    public CardRecord? CardOf(PackageKey package)
        => StatesOf(package.Kind).GetValueOrDefault(package.Name)?.CardId is { } id ? FindCard(id) : null;

    /// <summary>The Packages on a card, sorted by name, then kind.</summary>
    public IReadOnlyList<PackageKey> PackagesOn(long cardId)
        => [.. Packages
            .Where(p => p.Value.CardId == cardId)
            .Select(p => PackageKey.Folder(p.Key))
            .Concat(Profiles.Where(p => p.Value.CardId == cardId).Select(p => new PackageKey(PackageKind.GsxProfile, p.Key)))
            .OrderBy(k => k.Name.Value, StringComparer.OrdinalIgnoreCase)
            .ThenBy(k => k.Kind)];

    /// <summary>Puts a Package on a card, or takes it off with <c>null</c>; no on/off is stored.</summary>
    public void SetCard(PackageKey package, long? cardId)
    {
        var states = StatesOf(package.Kind);
        var current = states.GetValueOrDefault(package.Name) ?? new PackageState();
        states[package.Name] = current with { CardId = cardId };
    }

    /// <summary>Drops every card that has no Package (rule R2), except one with a name, image or tag for a built-in aircraft or airport (#76).</summary>
    public void RemoveEmptyCards()
    {
        var used = Packages.Values.Concat(Profiles.Values).Select(p => p.CardId).OfType<long>().ToHashSet();
        Cards.RemoveAll(c => !used.Contains(c.Id)
            && !(c is { Section: Category.Aircraft, BuiltIn: not null } or { Section: Category.Scenery, BuiltIn: not null, Codes.Count: 1 } && (c.Name is not null || c.ImagePath is not null || c.AddedTags.Count > 0)));
    }

    /// <summary>Forgets everything stored for a Package, and the card it leaves empty.</summary>
    public void Forget(PackageKey package)
    {
        if (package.Kind == PackageKind.Folder)
        {
            Packages.Remove(package.Name);
        }
        else
        {
            Profiles.Remove(package.Name);
        }

        RemoveEmptyCards();
    }
}
