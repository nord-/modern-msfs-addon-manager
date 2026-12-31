using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.State;

namespace AddonManager.Core.Cards;

/// <summary>
/// Applies the user's card edits to <see cref="UserState"/> and saves once per call (spec 6.5 "User changes"). Each method opens a change scope first, so a locked file refuses it before anything changes. Every operation keeps
/// rule R2 (a Package is on at most one card; a card has a Package) and checks before it changes anything.
/// </summary>
public sealed class CardEditor(IUserStateStore store, TimeProvider clock)
{
    /// <summary>
    /// Moves the Packages of <paramref name="dragged"/> onto <paramref name="target"/>, which takes the dragged card's ICAO codes,
    /// and removes the emptied card.
    /// </summary>
    public void Merge(UserState state, long dragged, long target)
    {
        using var change = store.BeginChange();
        if (dragged == target)
        {
            throw new ArgumentException("A card cannot be merged into itself.", nameof(target));
        }

        var from = Require(state, dragged);
        var into = Require(state, target);

        if (from.Section != into.Section)
        {
            throw new InvalidOperationException("Cards in different sections are merged by first moving one of them to the other's section.");
        }

        MoveOnto(state, from, into);
        store.Save(state);
    }

    /// <summary>The card that stores the user's name, image and tags of a built-in aircraft or airport (#76), made when there is none; the edit that follows saves it.</summary>
    public long CustomizeBuiltIn(UserState state, Card builtIn)
    {
        using var change = store.BeginChange();
        if (state.StoredFor(builtIn) is { } own)
        {
            return own.Id;
        }

        var created = state.NewCard(builtIn.Section, builtIn.Codes, clock.GetUtcNow());
        created.BuiltIn = builtIn.BuiltIns[0].Name.Value;
        return created.Id;
    }

    /// <summary>
    /// Puts a card on the card of a built-in aircraft (#74) or airport (#76): it is shown as that aircraft from then on, or takes the airport's
    /// ICAO code. When the user has given the built-in one a name, image or tag, the card is merged into the one that holds them.
    /// </summary>
    public void LinkBuiltIn(UserState state, long card, Card builtIn)
    {
        using var change = store.BeginChange();
        var record = Require(state, card);
        if (record.Section != builtIn.Section)
        {
            throw new InvalidOperationException("A card can only be put on a built-in card of its own section.");
        }

        if (state.StoredFor(builtIn) is { } own && own != record)
        {
            MoveOnto(state, record, own);
        }
        else
        {
            record.BuiltIn = builtIn.BuiltIns[0].Name.Value;
            foreach (var code in builtIn.Codes)
            {
                record.AddCode(code);
            }
        }

        store.Save(state);
    }

    /// <summary>
    /// Takes a card off its built-in aircraft. A name, image or tag of the user's stays with the aircraft, so what is not the aircraft's
    /// own moves to a card of its own (#76).
    /// </summary>
    public void UnlinkBuiltIn(UserState state, Board board, long card)
    {
        using var change = store.BeginChange();
        var record = Require(state, card);
        var place = record.BuiltIn is { } aircraft ? new AircraftPlace(AircraftPlaceKind.BuiltIn, aircraft) : null;
        var others = board.Find(card)?.Packages.Where(p => place?.SameAs(p.Aircraft) != true).ToList() ?? [];
        if (others.Count > 0 && (record.Name is not null || record.ImagePath is not null || record.AddedTags.Count > 0))
        {
            var split = state.NewCard(record.Section, [], clock.GetUtcNow());
            split.RemovedTags.UnionWith(record.RemovedTags);
            foreach (var package in others)
            {
                state.SetCard(new PackageKey(package.Kind, package.Name), split.Id);
            }
        }
        else
        {
            record.BuiltIn = null;
        }

        store.Save(state);
    }

    /// <summary>
    /// Moves a card to a section. Its ICAO codes are kept, and used only in Scenery. A card entering Scenery without codes takes the
    /// ones every Package shares, and one with codes another card already covers is merged into that card. A move to the card's own
    /// section does nothing. <paramref name="input"/> must hold the analysis for the current cards.
    /// </summary>
    public void MoveToSection(UserState state, BoardInput input, long card, Category section)
    {
        using var change = store.BeginChange();
        var record = Require(state, card);
        if (record.Section == section)
        {
            return;
        }

        CardRecord? holder = null;
        if (section == Category.Scenery)
        {
            if (record.Codes.Count == 0)
            {
                var keys = state.PackagesOn(card);
                // A GSX profile belongs to its own ICAO code, so a card of profiles gets it when it moves into Scenery.
                var packages = ProfileCatalog.Resolve(keys, PackageCatalog.Build(state, input), ProfileCatalog.Build(state, input));

                // Only a set every Package agrees on is the card's own; Packages without a summary agree with nothing.
                var shared = packages.Count == keys.Count && packages.Count > 0 ? packages[0].Codes : [];
                if (shared.Count > 0 && packages.All(p => p.Codes.ToHashSet().SetEquals(shared)))
                {
                    foreach (var code in shared)
                    {
                        record.AddCode(code);
                    }
                }
            }

            // Looked up while the card is still outside Scenery, so it never finds itself.
            holder = record.Codes.Count > 0 ? CardPlacer.JoinableCard(state, record.Codes) : null;
        }

        // The airport is found by its code; on a card of another section the link would read as an aircraft.
        if (record.Section == Category.Scenery)
        {
            record.BuiltIn = null;
        }

        record.Section = section;
        if (holder is not null)
        {
            MoveOnto(state, record, holder);
        }

        store.Save(state);
    }

    /// <summary>Splits one Package off onto a new card of its own in the same section. Returns the new card's id.</summary>
    public long Split(UserState state, long card, PackageKey package)
    {
        using var change = store.BeginChange();
        var source = Require(state, card);
        if (package.Kind == PackageKind.GsxProfile)
        {
            throw new InvalidOperationException("A GSX profile cannot be split off its card.");
        }

        if (state.CardOf(package)?.Id != card)
        {
            throw new InvalidOperationException($"{package} is not on this card.");
        }

        if (state.PackagesOn(card).Count(k => k.Kind != PackageKind.GsxProfile) < 2)
        {
            throw new InvalidOperationException("A card needs two Packages that are not GSX profiles to be split.");
        }

        var created = state.NewCard(source.Section, [], clock.GetUtcNow());
        state.SetCard(package, created.Id);
        store.Save(state);
        return created.Id;
    }

    public void Rename(UserState state, long card, string? name)
    {
        using var change = store.BeginChange();
        Require(state, card).Name = string.IsNullOrWhiteSpace(name) ? null : name;
        store.Save(state);
    }

    public void SetImage(UserState state, long card, string? path)
    {
        using var change = store.BeginChange();
        Require(state, card).ImagePath = string.IsNullOrWhiteSpace(path) ? null : path;
        store.Save(state);
    }

    /// <summary>Adds a tag to a card of any section; a blank one is ignored.</summary>
    public void AddTag(UserState state, long card, string tag)
    {
        using var change = store.BeginChange();
        var record = Require(state, card);
        if (string.IsNullOrWhiteSpace(tag))
        {
            return;
        }

        record.AddTag(tag.Trim());
        store.Save(state);
    }

    /// <summary>Removes a tag from a card, also one that comes from its folders.</summary>
    public void RemoveTag(UserState state, Board board, long card, string tag)
    {
        using var change = store.BeginChange();
        Require(state, card).RemoveTag(tag, FromFolder(board, card, tag));
        store.Save(state);
    }

    /// <summary>Removes a tag from every card (#69), as <see cref="RemoveTag"/> does from one; also from a card the board does not show.</summary>
    public void RemoveTagEverywhere(UserState state, Board board, string tag)
    {
        using var change = store.BeginChange();
        foreach (var record in state.Cards)
        {
            record.RemoveTag(tag, FromFolder(board, record.Id, tag));
        }

        state.RemoveEmptyCards();

        store.Save(state);
    }

    private static bool FromFolder(Board board, long card, string tag)
        => board.Find(card) is { } shown && CardTags.Folders(shown.Packages.Select(p => (p.Library, p.Path))).Contains(tag, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Adds an ICAO code to a Scenery card. Any 3 to 5 letters or digits are accepted, stored upper-case. An ICAO code another
    /// Scenery card has is refused with the oldest such card's id and name, which <paramref name="board"/> supplies.
    /// </summary>
    public CodeOutcome AddCode(UserState state, Board board, long card, string text)
    {
        using var change = store.BeginChange();
        var record = RequireScenery(state, card);
        if (!AirportCode.TryParse(text, out var code))
        {
            return new CodeOutcome(CodeResult.Invalid);
        }

        if (record.Codes.Contains(code))
        {
            return new CodeOutcome(CodeResult.Added);
        }

        var holders = state.Cards.Where(c => c.Id != card && c.Section == Category.Scenery && c.Codes.Contains(code)).ToLookup(c => state.PackagesOn(c.Id).Count > 0);
        var holder = holders[true].MinBy(c => c.Id);
        if (holder is not null)
        {
            return new CodeOutcome(CodeResult.Taken, holder.Id, board.Find(holder.Id)?.Name);
        }

        // What the user chose for the built-in airport gives way to this card, which keeps its tags.
        foreach (var own in holders[false])
        {
            MoveOnto(state, own, record);
        }

        record.AddCode(code);
        store.Save(state);
        return new CodeOutcome(CodeResult.Added);
    }

    /// <summary>Removes an ICAO code from a Scenery card.</summary>
    public void RemoveCode(UserState state, long card, AirportCode code)
    {
        using var change = store.BeginChange();
        var record = RequireScenery(state, card);
        if (!record.Codes.Contains(code))
        {
            throw new InvalidOperationException($"The card has no ICAO code {code}.");
        }

        record.RemoveCode(code);
        store.Save(state);
    }

    internal static void MoveOnto(UserState state, CardRecord from, CardRecord into)
    {
        foreach (var code in from.Codes)
        {
            into.AddCode(code);
        }

        // A tag the user added to either card stays, also when it was removed from the other.
        into.RemovedTags.UnionWith(from.RemovedTags);
        into.AddedTags.UnionWith(from.AddedTags);
        into.RemovedTags.ExceptWith(into.AddedTags);

        foreach (var package in state.PackagesOn(from.Id))
        {
            state.SetCard(package, into.Id);
        }

        state.Cards.Remove(from);
    }

    private static CardRecord RequireScenery(UserState state, long id)
    {
        var record = Require(state, id);
        return record.Section == Category.Scenery
            ? record
            : throw new InvalidOperationException("Only Scenery cards have ICAO codes.");
    }

    private static CardRecord Require(UserState state, long id)
        => state.FindCard(id) ?? throw new ArgumentException($"Unknown card: {id}", nameof(id));
}
