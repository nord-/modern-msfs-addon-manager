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
                cards.Add(MakeCard(record, packages, CardLayout.Compute(record, packages, input.Analysis, record.Section), facts));
            }
        }

        foreach (var summary in summaries.Values.Where(s => state.CardOf(PackageKey.Folder(s.Name)) is null))
        {
            // Spec 6.4, 6.5: it waits as a provisional card in its section when a Library registered for that section holds it; else it gets nothing.
            if (summary.IsEligible(summary.Section))
            {
                cards.Add(MakeCard(null, [summary], CardLayout.Compute(null, [summary], input.Analysis, summary.Section), facts));
            }
        }

        // A profile on no card waits as a provisional card on Scenery → Landscapes (spec 6.5).
        foreach (var profile in profiles.Where(p => p.Presence == Presence.Found && state.CardOf(p.Key) is null))
        {
            cards.Add(MakeCard(null, [profile], CardLayout.Compute(null, [profile], input.Analysis, Category.Scenery), facts));
        }

        var banner = MakeBanner(state, input);
        return new Board(WithBuiltIns(Ordered(cards), banner, facts), banner);
    }

    private static List<PackageSummary> PackagesOf(IEnumerable<PackageKey> keys, IReadOnlyDictionary<PackageName, PackageSummary> summaries, IReadOnlyList<PackageSummary> profiles)
        => [.. ProfileCatalog.Resolve(keys, summaries, profiles)
            .OrderBy(p => p.Name.Value, Names)
            .ThenBy(p => p.Kind)
            .ThenBy(p => p.Path, Names)];

    private static Card MakeCard(CardRecord? record, List<PackageSummary> packages, CardLayout layout, Facts facts)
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
            p.Role,
            p.Copies,
            p.Codes,
            facts.IsOn(p),
            p.Presence == Presence.Found && p.Lock == LockReason.None && p.Copies.Count > 0,
            DisabledReason(p),
            p.Presence == Presence.NotFound || p.Lock == LockReason.NotInRegisteredLibrary) { ThumbnailPath = p.ThumbnailPath, Airports = p.Airports, Creator = p.Creator }).ToList();

        // Type designators are shown on Aircraft cards only (spec 6.4).
        IReadOnlyList<string> designators = layout.Section == Category.Aircraft
            ? [.. packages.SelectMany(p => p.TypeDesignators).Distinct(Names).Order(Names)]
            : [];
        var gsxAirports = facts.GsxAirportsOf(layout.Codes);
        return new Card(
            record?.Id,
            record is null ? packages[0].Key : null,
            layout.Section,
            layout.Tab,
            layout.Name,
            layout.ImagePath,
            layout.Codes,
            layout.RemovedCodes,
            layout.AirportName,
            cardPackages,
            designators,
            StateOf(cardPackages),
            [],
            facts.WarningsOf(packages))
        {
            Gsx = gsxAirports.Count > 0 ? gsxAirports[0].Status : GsxMark.None,
            GsxAirports = gsxAirports,
        };
    }

    /// <summary>
    /// Only Packages that can be switched count (spec 5): not a Not found Package, not one no registered Library holds, not a GSX profile.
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

    private static string? DisabledReason(PackageSummary p)
        => p.Presence == Presence.NotFound
            ? $"Not found — {p.Path} is gone"
            : p.Lock switch
            {
                LockReason.NotInRegisteredLibrary => "Not in a registered Library",
                LockReason.GsxProfile => "Locked — GSX profile",
                _ => null,
            };

    // Plan 4, D3: only a machine that has stored profiles on cards can have lost the folder.
    private static Banner MakeBanner(UserState state, BoardInput input)
        => new(!input.GsxFolderFound && state.Profiles.Any(p => p.Value.CardId is not null));

    /// <summary>
    /// Attaches Sim-managed content to the cards (spec 6.4): an official Airport to every Scenery card with its ICAO code; an aircraft
    /// base, livery or add-on to every Aircraft card whose Packages provide or repaint its container. No card is ever created for them.
    /// </summary>
    private static List<Card> WithBuiltIns(List<Card> cards, Banner banner, Facts facts)
    {
        var parts = cards.Select(_ => new List<BuiltInPart>()).ToList();
        var board = new Board(cards, banner);

        var airports = facts.SimManagedLinks().GroupBy(l => (l.Package.Path.ToUpperInvariant(), l.Code)).Select(g => g.First());
        foreach (var link in airports)
        {
            foreach (var target in board.CardsAt(link.Code).Where(c => c.Section == Category.Scenery))
            {
                parts[cards.FindIndex(c => ReferenceEquals(c, target))].Add(Part(link.Package, link.Code, null, AircraftRole.None));
            }
        }

        foreach (var group in facts.Input.Analysis.Aircraft.Groups.Values)
        {
            var holders = cards.Select((c, i) => (Card: c, Index: i))
                .Where(h => h.Card.Section == Category.Aircraft && h.Card.Packages.Any(p => ProvidesOrRepaints(p, group.Container, facts)));
            foreach (var holder in holders)
            {
                parts[holder.Index].AddRange(Members(group, group.LockedBases, AircraftRole.LockedBase));
                parts[holder.Index].AddRange(Members(group, group.Liveries, AircraftRole.Livery));
                parts[holder.Index].AddRange(Members(group, group.Attached, AircraftRole.Attached));
            }
        }

        return [.. cards.Select((c, i) => c with
        {
            BuiltIns = [.. parts[i].DistinctBy(p => (p.Name, p.Code, p.Container?.ToUpperInvariant()))
                .OrderBy(p => p.Name.Value, Names).ThenBy(p => p.Container ?? "", Names).ThenBy(p => p.Code?.Value ?? "", StringComparer.Ordinal)],
        })];

        static IEnumerable<BuiltInPart> Members(ContainerGroup group, IEnumerable<PackageContent> contents, AircraftRole role)
            => contents.Where(c => c.Source == PackageSource.SimManaged).Select(c => Part(c, null, group.Container, role));

        static BuiltInPart Part(PackageContent content, AirportCode? code, string? container, AircraftRole role)
            => new(content.Name, CardLayout.TitleOrName(content), code, container, role)
            {
                Creator = content.Manifest.Creator,
                Version = content.Manifest.PackageVersion,
            };
    }

    /// <summary>A Package makes a built-in aircraft visible as a Provider, Mod, locked base, Livery or attached Package (spec 6.4).</summary>
    private static bool ProvidesOrRepaints(CardPackage package, string container, Facts facts)
        => package.Role is AircraftRole.Provider or AircraftRole.Mod or AircraftRole.LockedBase or AircraftRole.Livery or AircraftRole.Attached
           && facts.ContainersOf(package).Contains(container, Names);

    /// <summary>Section, tab, then the stored cards, then the provisional ones by Package name, then name; on Airports the cards with ICAO codes come first, by first ICAO code. Ties go by card id, then Package name, never by input order.</summary>
    private static List<Card> Ordered(IEnumerable<Card> cards)
        => [.. cards
            .OrderBy(c => c.Section)
            .ThenBy(c => c.Tab)
            .ThenBy(c => c.Id is null ? 1 : 0)
            .ThenBy(c => c.ProvisionalPackage?.Name.Value ?? "", Names)
            .ThenBy(c => c.Tab == CardTab.Airports && c.Codes.Count > 0 ? 0 : 1)
            .ThenBy(c => c.Tab == CardTab.Airports && c.Codes.Count > 0 ? c.Codes[0].Value : "", StringComparer.Ordinal)
            .ThenBy(c => c.Name, Names)
            .ThenBy(c => c.Id ?? long.MaxValue)
            .ThenBy(c => c.ProvisionalPackage?.Name.Value ?? "", Names)
            .ThenBy(c => c.ProvisionalPackage?.Kind ?? PackageKind.Folder)];

    /// <summary>What card state and warnings are read from, gathered once per build.</summary>
    private sealed class Facts
    {
        private readonly IReadOnlyDictionary<PackageName, PackageSummary> summaries;
        private readonly IReadOnlyList<PackageSummary> gsxProfiles;

        public Facts(BoardInput input, IReadOnlyDictionary<PackageName, PackageSummary> summaries, IReadOnlyList<PackageSummary> gsxProfiles)
        {
            Input = input;
            this.summaries = summaries;
            this.gsxProfiles = gsxProfiles;
        }

        public BoardInput Input { get; }

        /// <summary>A Package is on when a link in Community points to one of its copies, whichever tool made the link (spec 5); a locked Package is never on.</summary>
        public bool IsOn(PackageSummary p) => p.Lock == LockReason.None && CommunityLinks.IsOn(Input.Community, p.Name);

        /// <summary>The Containers of a card's Package, from its summary (the memo's for a Not found Package).</summary>
        public IReadOnlyList<string> ContainersOf(CardPackage p) => p.Kind == PackageKind.Folder && summaries.TryGetValue(p.Name, out var s) ? s.Containers : [];

        public IEnumerable<AirportLink> SimManagedLinks()
            => AirportCatalog.RealLinks(Input.Analysis.AirportLinks).SelectMany(g => g).Where(l => l.Package.Source == PackageSource.SimManaged);

        /// <summary>The GSX facts of each ICAO code of a card, in the card's order; none for a card without ICAO codes.</summary>
        public IReadOnlyList<GsxAirport> GsxAirportsOf(IReadOnlyList<AirportCode> codes)
        {
            // Spec 8: a GSX folder that can't be read changes nothing, so no card claims a status the folder can't back up; the banner says why.
            if (codes.Count == 0 || !Input.GsxFolderFound)
            {
                return [];
            }

            return [.. codes.Select(code => GsxStatus.For(code, gsxProfiles))];
        }

        public IReadOnlyList<CardWarning> WarningsOf(IEnumerable<PackageSummary> packages)
        {
            var warnings = new List<CardWarning>();
            foreach (var p in packages)
            {
                // A profile is not a folder: only its own Not found warns.
                if (p.Kind == PackageKind.GsxProfile)
                {
                    if (p.Presence == Presence.NotFound)
                    {
                        warnings.Add(new CardWarning(WarningKind.NotFound, p.Name));
                    }

                    continue;
                }

                if (Input.Index.IsDuplicateCopy(p.Name))
                {
                    warnings.Add(new CardWarning(WarningKind.DuplicateCopy, p.Name));
                }

                if (p.Presence == Presence.NotFound)
                {
                    warnings.Add(new CardWarning(WarningKind.NotFound, p.Name));
                }
            }

            return [.. warnings.OrderBy(w => w.Package.Value, Names).ThenBy(w => w.Kind)];
        }
    }
}
