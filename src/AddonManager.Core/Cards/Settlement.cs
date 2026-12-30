using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.State;

namespace AddonManager.Core.Cards;

/// <summary>
/// What runs after every completed scan (spec 6.1, 6.4, 6.5): remembers what was seen, forgets Packages that vanished without ever
/// being on a card, and places the Packages that qualify for a card.
/// </summary>
public static class Settlement
{
    /// <summary>
    /// Settles a completed scan into <paramref name="state"/>. Returns true when anything changed; the caller saves.
    /// Throws <see cref="ArgumentException"/> for an input whose scan is not complete (rule R3). Plan 5's caller wraps this call and its
    /// <c>Save</c> in one <see cref="IUserStateStore.BeginChange"/> scope, so a locked file refuses the settle before it changes anything.
    /// </summary>
    public static bool Apply(UserState state, BoardInput input, DateTimeOffset now)
    {
        if (!input.ScanComplete)
        {
            throw new ArgumentException("Settlement needs the contents of a completed scan.", nameof(input));
        }

        if (!input.Reanalyzed)
        {
            // Without Reanalyze the memo's own ICAO codes would be stored empty.
            throw new ArgumentException("Settlement needs an input built by BoardInput.Reanalyze(state).", nameof(input));
        }

        var summaries = PackageCatalog.Build(state, input);
        // Read before Remember overwrites it.
        var before = state.Packages.ToDictionary(p => p.Key, p => p.Value.Memo?.Aircraft);
        var changed = PackageCatalog.Remember(state, summaries, input);
        changed |= Forget(state, input, summaries);

        var candidates = summaries.Values
            .Where(s => IsCandidate(state, input, s))
            .Select(s => s.Name)
            .ToHashSet();
        var profiles = ProfileCatalog.Build(state, input);
        changed |= ForgetProfiles(state, input, profiles);
        changed |= CardPlacer.Place(state, summaries, candidates, now, profiles);
        changed |= Regroup(state, summaries, before);
        return changed;
    }

    /// <summary>
    /// Moves a Package whose aircraft has changed since it was last seen to the card of that aircraft, when it sits alone on a card without
    /// a name, image or built-in aircraft of the user's. Once only: the memo then holds the new place, so a card the user splits off stays.
    /// </summary>
    private static bool Regroup(UserState state, IReadOnlyDictionary<PackageName, PackageSummary> summaries, IReadOnlyDictionary<PackageName, AircraftPlace?> before)
    {
        var changed = false;
        foreach (var summary in summaries.Values.OrderBy(s => s.Name.Value, StringComparer.OrdinalIgnoreCase))
        {
            var key = PackageKey.Folder(summary.Name);
            // The aircraft itself never moves to its livery: only a livery, added files or a mod of a built-in one.
            if (summary.Aircraft is not { } place || place is { Kind: AircraftPlaceKind.Container, Extends: false } || !before.TryGetValue(summary.Name, out var was) || place.SameAs(was)
                || state.CardOf(key) is not { Section: Category.Aircraft, Name: null, ImagePath: null, BuiltIn: null } card
                || state.PackagesOn(card.Id).Count() > 1)
            {
                continue;
            }

            if (CardPlacer.AircraftCard(state, summaries, place, except: card.Id) is not { } target)
            {
                continue;
            }

            // Tags go along, so they are no reason to leave a card behind.
            CardEditor.MoveOnto(state, card, target);
            changed = true;
        }

        return changed;
    }

    /// <summary>
    /// Forgets every Package that has no summary, and the card it leaves empty, unless its memo sits on an unreachable Library or
    /// in a folder discovery could not read: those may come back.
    /// </summary>
    private static bool Forget(UserState state, BoardInput input, IReadOnlyDictionary<PackageName, PackageSummary> summaries)
    {
        bool MayReturn(string? path)
            => path is not null && (input.Index.IsUnreachable(path) || input.Index.IsInaccessible(path));

        var changed = false;
        foreach (var (name, package) in state.Packages.ToList())
        {
            var key = PackageKey.Folder(name);
            if (summaries.ContainsKey(name) || MayReturn(package.Memo?.Path))
            {
                continue;
            }

            state.Forget(key);
            changed = true;
        }

        return changed;
    }

    /// <summary>
    /// Forgets every stored profile that has no summary (its file is gone, or no longer a Package), also one on a card, and the card it leaves
    /// empty: a profile exists only while its file does, and a card nothing resolves to is invisible yet would keep its codes. While the GSX
    /// folder is missing nothing is forgotten: the profiles may come back (spec 8).
    /// </summary>
    private static bool ForgetProfiles(UserState state, BoardInput input, IReadOnlyList<PackageSummary> profiles)
    {
        if (!input.GsxFolderFound)
        {
            return false;
        }

        var shown = profiles.Select(p => p.Name).ToHashSet();
        var changed = false;
        foreach (var name in state.Profiles.Keys.ToList())
        {
            if (!shown.Contains(name))
            {
                state.Forget(new PackageKey(PackageKind.GsxProfile, name));
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>Spec 6.1, 6.5: a card comes only from a scan that read the Package without errors, and only for an eligible Package.</summary>
    private static bool IsCandidate(UserState state, BoardInput input, PackageSummary s)
        => s.Presence == Presence.Found
           && s.Source != PackageSource.SimManaged
           && s.HasContent
           && input.IsSettled(s.Path)
           && s.IsEligible
           && state.CardOf(PackageKey.Folder(s.Name)) is null;
}
