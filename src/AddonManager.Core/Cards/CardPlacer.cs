using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.State;

namespace AddonManager.Core.Cards;

/// <summary>
/// Gives Packages that are on no card a card of their own (spec 6.5). Placement only adds cards: it never moves, merges or edits
/// an existing one. New Scenery Packages are placed one at a time, fewest ICAO codes first, and may join a card made in the same call.
/// A new aircraft Package joins the oldest Aircraft card of the same place (Container or built-in aircraft).
/// </summary>
public static class CardPlacer
{
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    /// <summary>
    /// Makes a card in its section for every candidate that is on no card, in name order. <paramref name="packages"/> holds every
    /// summary; only <paramref name="candidates"/> are placed, and <see cref="Settlement"/> decides which those are. Returns true when <c>state</c> changed; the caller saves.
    /// <paramref name="profiles"/> are the GSX profile Packages from <see cref="ProfileCatalog"/>: every Found one gets a stored state and memo, and
    /// those on no card are placed together with the new folder Packages, as Scenery Packages with one ICAO code each.
    /// </summary>
    public static bool Place(
        UserState state,
        IReadOnlyDictionary<PackageName, PackageSummary> packages,
        IReadOnlySet<PackageName> candidates,
        DateTimeOffset now,
        IReadOnlyList<PackageSummary>? profiles = null)
    {
        var found = (profiles ?? []).Where(p => p.Presence == Presence.Found).ToList();
        var placed = StoreProfiles(state, found);
        var unplaced = candidates
            .Where(packages.ContainsKey)
            .Select(n => packages[n])
            .Where(s => state.CardOf(PackageKey.Folder(s.Name)) is null)
            .Concat(found.Where(p => state.CardOf(p.Key) is null))
            // Folder Packages first, fewest codes first, so a pack with many airports doesn't take every airport placed after it.
            .OrderBy(s => s.Kind)
            .ThenBy(s => s.Section == Category.Scenery ? s.Codes.Count : 0)
            .ThenBy(s => s.Name.Value, Names)
            .ThenBy(s => s.Path, Names)
            .ToList();


        foreach (var summary in unplaced)
        {
            if (summary.Section == Category.Scenery && summary.Codes.Count > 0)
            {
                var card = JoinableCard(state, summary.Codes) ?? state.NewCard(Category.Scenery, summary.Codes, now);
                state.SetCard(summary.Key, card.Id);
                placed = true;
                continue;
            }

            if (summary.Section == Category.Aircraft && summary.Aircraft is { } place)
            {
                var card = AircraftCard(state, packages, place) ?? state.NewCard(Category.Aircraft, [], now);
                state.SetCard(summary.Key, card.Id);
                placed = true;
                continue;
            }

            var own = state.NewCard(summary.Section, [], now);
            state.SetCard(summary.Key, own.Id);
            placed = true;
        }

        return placed;
    }

    /// <summary>Gives every Found profile a stored state with its memo; a profile's section is always Scenery and is not stored (spec 3.2). Returns true when anything changed.</summary>
    private static bool StoreProfiles(UserState state, List<PackageSummary> found)
    {
        var changed = false;
        foreach (var profile in found)
        {
            var memo = ProfileCatalog.MemoOf(profile);
            var current = state.Profiles.GetValueOrDefault(profile.Name);
            if (current is not null && memo.SameAs(current.Memo))
            {
                continue;
            }

            state.Profiles[profile.Name] = (current ?? new PackageState()) with { Memo = memo };
            changed = true;
        }

        return changed;
    }

    /// <summary>The oldest Aircraft card of that aircraft: one holding a Package with the same place, or one the user put on that built-in aircraft.</summary>
    internal static CardRecord? AircraftCard(
        UserState state, IReadOnlyDictionary<PackageName, PackageSummary> packages, AircraftPlace place, long? except = null)
        => state.Cards
            .Where(c => c.Id != except && c.Section == Category.Aircraft
                && ((c.BuiltIn is { } linked && place.SameAs(new AircraftPlace(AircraftPlaceKind.BuiltIn, linked)))
                    || state.PackagesOn(c.Id).Any(k => k.Kind == PackageKind.Folder && place.SameAs(packages.GetValueOrDefault(k.Name)?.Aircraft))))
            .MinBy(c => c.Id);

    /// <summary>The Scenery card with exactly these ICAO codes, else the oldest that has them all.</summary>
    internal static CardRecord? JoinableCard(UserState state, IReadOnlyList<AirportCode> set)
    {
        var scenery = state.Cards.Where(c => c.Section == Category.Scenery).ToList();
        return scenery.Where(c => c.Codes.ToHashSet().SetEquals(set)).MinBy(c => c.Id)
            ?? scenery.Where(c => set.All(c.Codes.Contains)).MinBy(c => c.Id);
    }
}
