using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using AddonManager.Core.Community;
using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;
using AddonManager.Core.State;

namespace AddonManager.Core.Cards;

/// <summary>Builds the card wall as a pure function of <see cref="UserState"/> and <see cref="BoardInput"/>; it stores nothing.</summary>
public static class BoardBuilder
{
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    public static Board Build(UserState state, BoardInput input)
    {
        var summaries = PackageCatalog.Build(state, input);
        var profiles = ProfileCatalog.Build(state, input);
        var facts = new Facts(input, summaries, profiles);

        var cards = new List<Card>();

        foreach (var record in state.Cards)
        {
            var packages = PackagesOf(state.PackagesOn(record.Id), summaries, profiles);
            if (packages.Count > 0)
            {
                cards.Add(MakeCard(record, packages, CardLayout.Compute(record, packages, input.Analysis), facts));
            }
        }

        var board = new Board(Ordered(WithBuiltInCards(WithConflicts(WithBuiltIns(cards, facts)), state, facts)));
        var airports = AirportFacts.Build(board, input);
        var shown = board.Cards.Select(c => c.IsStored ? c.Id : state.StoredFor(c)?.Id).ToHashSet();
        return board with
        {
            Airports = airports,
            Rings = AirportRings.Build(airports, input.GsxFolderFound),
            ShowsGsx = state.ShowGsx,
            HiddenTags = [.. state.Cards.Where(r => !shown.Contains(r.Id) && r.AddedTags.Count > 0).Select(r => (IReadOnlyList<string>)[.. r.AddedTags])],
            KnowsGsx = input.GsxFolderFound,
            BuiltInAircraft = BuiltInAircraftOf(input),
        };
    }

    private static List<BuiltInAircraft> BuiltInAircraftOf(BoardInput input)
        => [.. input.Analysis.Aircraft.BuiltIns
            .OrderBy(c => c.Name.Value, Names)
            .Select(c => new BuiltInAircraft(PartOf(c, null), AircraftIndex.ProvidedDesignators(c)))
            .Where(a => a.TypeDesignators.Count > 0)];

    private static List<PackageSummary> PackagesOf(IEnumerable<PackageKey> keys, IReadOnlyDictionary<PackageName, PackageSummary> summaries, IReadOnlyList<PackageSummary> profiles)
        => [.. ProfileCatalog.Resolve(keys, summaries, profiles)
            .OrderBy(p => p.Name.Value, Names)
            .ThenBy(p => p.Kind)
            .ThenBy(p => p.Path, Names)];

    private static Card MakeCard(CardRecord record, List<PackageSummary> packages, CardLayout layout, Facts facts)
    {
        var cardPackages = packages.Select(p => new CardPackage(
            p.Kind,
            p.Name,
            p.DisplayName,
            p.Path,
            p.Version,
            p.Library,
            p.Source,
            p.Presence,
            p.Lock,
            p.Aircraft,
            p.Copies,
            p.Codes,
            facts.IsOn(p),
            p.Presence == Presence.Found && p.Lock == LockReason.None && p.Copies.Count > 0,
            p.Presence == Presence.NotFound) { ThumbnailPath = p.ThumbnailPath, Airports = p.Airports, Creator = p.Creator, Scenario = p.Scenario, Off = p.Off, OwnCodes = p.OwnCodes, Replaces = p.Replaces, TypeDesignators = facts.ProvidedDesignatorsOf(p) }).ToList();

        // Type designators are shown on Aircraft cards only (spec 6.4).
        IReadOnlyList<string> designators = layout.Section == Category.Aircraft
            ? [.. packages.SelectMany(p => p.TypeDesignators).Distinct(Names).Order(Names)]
            : [];
        var gsxAirports = facts.GsxAirportsOf(layout.Codes);
        return new Card(
            record.Id,
            layout.Section,
            layout.Tab,
            layout.Name,
            layout.ImagePath,
            layout.Codes,
            layout.AirportName,
            cardPackages,
            designators,
            StateOf(cardPackages),
            [])
        {
            AutomaticImagePath = layout.AutomaticImagePath,
            Gsx = gsxAirports.Count > 0 ? gsxAirports[0].Status : GsxMark.None,
            GsxAirports = gsxAirports,
            Tags = CardTags.Of(record, packages),
            LinkedBuiltIn = CardLayout.Linked(record, facts.Input.Analysis) is { } linked ? PartOf(linked, null) : null,
        };
    }

    /// <summary>
    /// Only Packages that can be switched count (spec 5): not a Not found Package, not a GSX profile.
    /// A card of none is Locked.
    /// </summary>
    private static CardState StateOf(List<CardPackage> packages)
    {
        var counted = packages.Where(p => p.CanSwitch).ToList();
        return counted.Count == 0 ? CardState.Locked
            : counted.All(p => p.On) ? CardState.On
            : counted.Any(p => p.On) ? CardState.Mixed
            : CardState.Off;
    }

    /// <summary>
    /// Attaches Sim-managed content to the cards: an official Airport to every Scenery card with its ICAO code; a built-in aircraft
    /// to every Aircraft card holding one of its liveries. No card is created here; <see cref="WithBuiltInCards"/> adds those of the other aircraft and airports.
    /// </summary>
    private static List<Card> WithBuiltIns(List<Card> cards, Facts facts)
    {
        var parts = cards.Select(_ => new List<BuiltInPart>()).ToList();
        var designators = cards.Select(c => c.TypeDesignators.ToList()).ToList();
        var board = new Board(cards);

        foreach (var link in SimManagedAirportLinks(facts.Input))
        {
            foreach (var target in board.CardsAt(link.Code))
            {
                parts[cards.FindIndex(c => ReferenceEquals(c, target))].Add(PartOf(link.Package, link.Code));
            }
        }

        for (var i = 0; i < cards.Count; i++)
        {
            if (cards[i].Section != Category.Aircraft)
            {
                continue;
            }

            if (cards[i].LinkedBuiltIn is { } link && facts.Input.Analysis.Aircraft.BuiltIn(link.Name.Value) is { } linked)
            {
                parts[i].Add(link);
                designators[i].AddRange(linked.AircraftConfigs.Select(c => c.TypeDesignator).OfType<string>());
            }

            foreach (var package in cards[i].Packages)
            {
                if (package.Aircraft is { Kind: AircraftPlaceKind.BuiltIn } place && facts.Input.Analysis.Aircraft.BuiltIn(place.Name) is { } aircraft)
                {
                    parts[i].Add(PartOf(aircraft, null));
                    designators[i].AddRange(aircraft.AircraftConfigs.Select(c => c.TypeDesignator).OfType<string>());
                }
            }
        }

        return [.. cards.Select((c, i) => c with
        {
            TypeDesignators = [.. designators[i].Distinct(Names).Order(Names)],
            BuiltIns = [.. parts[i].DistinctBy(p => (p.Name, p.Code))
                .OrderBy(p => p.Name.Value, Names).ThenBy(p => p.Code?.Value ?? "", StringComparer.Ordinal)],
        })];
    }

    /// <summary>Tells the cards which airports two or more Packages that are on replace; the Packages may be on different cards.</summary>
    private static List<Card> WithConflicts(List<Card> cards)
    {
        static IEnumerable<(AirportCode Code, string Package)> ReplacedOn(Card card)
            => card.Packages.Where(p => p.On).SelectMany(p => p.Replaces.Select(code => (code, p.Name.Value)));

        var conflicts = cards.SelectMany(ReplacedOn)
            .GroupBy(r => r.Code, r => r.Package)
            .Where(g => g.Count() > 1)
            .ToDictionary(g => g.Key, g => new AirportConflict(g.Key, [.. g.Order(Names)]));
        return conflicts.Count == 0 ? cards : [.. cards.Select(c => c with
        {
            Conflicts = [.. ReplacedOn(c).Select(r => r.Code).Distinct().Where(conflicts.ContainsKey)
                .OrderBy(code => code.Value, StringComparer.Ordinal).Select(code => conflicts[code])],
        })];
    }

    /// <summary>Adds a card for every built-in aircraft (#71) and airport (#76) that is on no card yet, with the name, image and tags the user gave it (#76).</summary>
    private static List<Card> WithBuiltInCards(List<Card> cards, UserState state, Facts facts)
    {
        var shown = cards.Where(c => c.Section == Category.Aircraft).SelectMany(c => c.BuiltIns).Select(p => p.Name).ToHashSet();
        var aircraft = facts.Input.Analysis.Aircraft.OwnAircraft
            .Where(c => !shown.Contains(c.Name))
            .Select(c => (Content: c, Own: state.BuiltInCard(c.Name.Value)))
            .Select(a => new Card(
                BuiltInId($"aircraft/{a.Content.Name.Value}"),
                Category.Aircraft,
                CardTab.Aircraft,
                a.Own?.Name ?? CardLayout.TitleOrName(a.Content),
                a.Own?.ImagePath ?? a.Content.ThumbnailPath,
                [],
                null,
                [],
                AircraftIndex.ProvidedDesignators(a.Content),
                CardState.Locked,
                [PartOf(a.Content, null)])
            {
                AutomaticImagePath = a.Content.ThumbnailPath,
                Tags = a.Own is null ? [] : CardTags.Of(a.Own, []),
            });

        var covered = cards.Where(c => c.Section == Category.Scenery).SelectMany(c => c.Codes).ToHashSet();
        var airports = SimManagedAirportLinks(facts.Input)
            .Where(l => !covered.Contains(l.Code))
            .GroupBy(l => l.Code, l => l.Package)
            .Select(g =>
            {
                var contents = g.OrderBy(c => c.Name.Value, Names).ToList();
                var own = state.AirportCard(g.Key);
                var airportName = facts.Input.Analysis.Airports.GetValueOrDefault(g.Key)?.Name;
                var image = contents.FirstOrDefault(c => c.ThumbnailPath is not null)?.ThumbnailPath;
                var gsx = facts.GsxAirportsOf([g.Key]);
                return new Card(
                    BuiltInId($"airport/{g.Key.Value}"),
                    Category.Scenery,
                    CardTabs.For(Category.Scenery, 1),
                    own?.Name ?? CardLayout.SceneryName(Category.Scenery, [g.Key], airportName) ?? CardLayout.TitleOrName(contents[0]),
                    own?.ImagePath ?? image,
                    [g.Key],
                    airportName,
                    [],
                    [],
                    CardState.Locked,
                    [.. contents.Select(c => PartOf(c, g.Key))])
                {
                    AutomaticImagePath = image,
                    Tags = own is null ? [] : CardTags.Of(own, []),
                    Gsx = gsx.Count > 0 ? gsx[0].Status : GsxMark.None,
                    GsxAirports = gsx,
                };
            });
        return [.. cards, .. aircraft, .. airports];
    }

    /// <summary>A negative id made from what the card stands for, so that after a rescan it never names another built-in aircraft or airport.</summary>
    private static long BuiltInId(string key)
        => BinaryPrimitives.ReadInt64LittleEndian(SHA256.HashData(Encoding.UTF8.GetBytes(key.ToUpperInvariant()))) | long.MinValue;

    /// <summary>The real links of Sim-managed packages (official content and Marketplace), one per package and ICAO code.</summary>
    internal static IEnumerable<AirportLink> SimManagedAirportLinks(BoardInput input)
        => AirportCatalog.RealLinks(input.Analysis.AirportLinks).SelectMany(g => g)
            .Where(l => l.Package.Source == PackageSource.SimManaged)
            .GroupBy(l => (l.Package.Path.ToUpperInvariant(), l.Code))
            .Select(g => g.First());

    /// <summary>How a Sim-managed package shows on a card and on the World Map.</summary>
    internal static BuiltInPart PartOf(PackageContent content, AirportCode? code)
        => new(content.Name, CardLayout.TitleOrName(content), code)
        {
            Creator = content.Manifest.Creator,
            Version = content.Manifest.PackageVersion,
            Path = content.Path,
        };

    /// <summary>Section, tab, then the cards with a code by that code, then the rest by name. Ties go by name, then card id, never by input order.</summary>
    private static List<Card> Ordered(IEnumerable<Card> cards)
        => [.. cards
            .OrderBy(c => c.Section)
            .ThenBy(c => c.Tab)
            .ThenBy(c => c.SortCode is null ? 1 : 0)
            .ThenBy(c => c.SortCode, Names)
            .ThenBy(c => c.Name, Names)
            .ThenBy(c => c.Id)];

    /// <summary>What card state is read from, gathered once per build.</summary>
    private sealed class Facts
    {
        private readonly IReadOnlyDictionary<PackageName, PackageSummary> summaries;
        private readonly IReadOnlyList<PackageSummary> gsxProfiles;
        private readonly Dictionary<string, PackageContent> contents;

        public Facts(BoardInput input, IReadOnlyDictionary<PackageName, PackageSummary> summaries, IReadOnlyList<PackageSummary> gsxProfiles)
        {
            Input = input;
            this.summaries = summaries;
            this.gsxProfiles = gsxProfiles;
            contents = input.Contents.DistinctBy(c => c.Path, Names).ToDictionary(c => c.Path, Names);
        }

        public BoardInput Input { get; }

        /// <summary>What a flight's type is matched against; a Package whose content isn't read keeps the designators it was last seen with.</summary>
        public IReadOnlyList<string> ProvidedDesignatorsOf(PackageSummary p)
            => contents.TryGetValue(p.Path, out var content) ? AircraftIndex.ProvidedDesignators(content) : p.TypeDesignators;

        /// <summary>A Package is on when a link in Community points to one of its copies, whichever tool made the link (spec 5); a locked Package is never on.</summary>
        public bool IsOn(PackageSummary p) => p.Lock == LockReason.None && CommunityLinks.IsOn(Input.Community, p.Name);

        /// <summary>The GSX facts of each ICAO code of a card, in the card's order; none for a card without ICAO codes.</summary>
        public IReadOnlyList<GsxAirport> GsxAirportsOf(IReadOnlyList<AirportCode> codes)
        {
            // Spec 8: a GSX folder that can't be read changes nothing, so no card claims a status the folder can't back up.
            if (codes.Count == 0 || !Input.GsxFolderFound)
            {
                return [];
            }

            return [.. codes.Select(code => GsxStatus.For(code, gsxProfiles))];
        }
    }
}
