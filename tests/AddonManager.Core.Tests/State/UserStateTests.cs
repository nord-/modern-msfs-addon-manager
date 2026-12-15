using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using static AddonManager.Core.Tests.TestData;

namespace AddonManager.Core.Tests.State;

public class UserStateTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 30, 12, 0, 0, TimeSpan.Zero);

    private static PackageKey Key(string name) => PackageKey.Folder(new PackageName(name));

    private static readonly PackageMemo Memo = new(@"C:\Lib\b", PackageSource.Library, "B", null, null, null, [], [], AircraftRole.None, []);

    [Fact]
    public void Forget_removes_a_card_left_without_packages()
    {
        var state = new UserState();
        var two = state.NewCard(Category.Scenery, CardTab.Airports, [], Now);
        var one = state.NewCard(Category.Scenery, CardTab.Airports, [], Now);
        state.SetCard(Key("a"), two.Id);
        state.SetCard(Key("b"), two.Id);
        state.SetCard(Key("c"), one.Id);

        state.Forget(Key("A"));
        state.Forget(Key("c"));

        Assert.Equal([Key("b")], state.PackagesOn(two.Id));
        Assert.Same(two, Assert.Single(state.Cards));
        Assert.Null(state.CardOf(Key("c")));
        Assert.Same(two, state.CardOf(Key("B")));
        Assert.Same(two, state.FindCard(two.Id));
        Assert.Null(state.FindCard(one.Id));
    }

    [Fact]
    public void New_cards_get_increasing_ids_that_are_never_reused()
    {
        var state = new UserState();

        var first = state.NewCard(Category.Other, CardTab.Other, [], Now);
        var second = state.NewCard(Category.Other, CardTab.Other, [], Now);
        state.Cards.Remove(second);
        var third = state.NewCard(Category.Other, CardTab.Other, [], Now);

        Assert.Equal([1, 2, 3], [first.Id, second.Id, third.Id]);
        Assert.Equal(4, state.NextCardId);
        Assert.Equal(Now, first.Created);
    }

    [Fact]
    public void Only_a_scenery_card_gets_icao_codes_and_they_are_sorted()
    {
        var state = new UserState();
        AirportCode.TryParse("EHRD", out var ehrd);
        AirportCode.TryParse("EHAM", out var eham);

        var scenery = state.NewCard(Category.Scenery, CardTab.Airports, [ehrd, eham, ehrd], Now);
        var aircraft = state.NewCard(Category.Aircraft, CardTab.Other, [eham], Now);

        Assert.Equal([eham, ehrd], scenery.Codes);
        Assert.Empty(aircraft.Codes);
    }

    [Fact]
    public void SetCard_adds_a_state_for_a_package_without_one_and_keeps_the_other_fields_of_one_with()
    {
        var state = new UserState();
        var card = state.NewCard(Category.Other, CardTab.Other, [], Now);
        state.Packages[new("b")] = new PackageState { Memo = Memo };

        state.SetCard(Key("a"), card.Id);
        state.SetCard(Key("b"), card.Id);

        Assert.Equal(new PackageState { CardId = card.Id }, state.Packages[new("a")]);
        Assert.Equal(new PackageState { Memo = Memo, CardId = card.Id }, state.Packages[new("b")]);
        Assert.Equal([Key("a"), Key("b")], state.PackagesOn(card.Id));
    }

    [Fact]
    public void RemoveEmptyCards_keeps_only_cards_with_a_package()
    {
        var state = new UserState();
        var used = state.NewCard(Category.Other, CardTab.Other, [], Now);
        state.NewCard(Category.Other, CardTab.Other, [], Now);
        state.SetCard(Key("a"), used.Id);

        state.RemoveEmptyCards();

        Assert.Same(used, Assert.Single(state.Cards));
    }

    [Fact]
    public void The_in_memory_store_returns_independent_copies()
    {
        var store = new Fakes.InMemoryUserStateStore();
        var state = new UserState();
        var card = state.NewCard(Category.Scenery, CardTab.Airports, [], Now);
        state.SetCard(Key("a"), card.Id);
        store.Save(state);

        var loaded = store.Load();
        loaded.Cards[0].Name = "changed";
        loaded.Cards[0].AddCode(Assert.IsType<AirportCode>(AirportCode.TryParse("EHAM", out var eham) ? eham : null));
        loaded.SetCard(Key("b"), card.Id);

        var again = store.Load();
        Assert.Null(again.Cards[0].Name);
        Assert.Empty(again.Cards[0].Codes);
        Assert.Equal([Key("a")], again.PackagesOn(card.Id));
        Assert.Equal(2, again.NextCardId);
    }

    [Fact]
    public void Forget_removes_the_stored_state()
    {
        var state = new UserState();
        state.Packages[new("x")] = new PackageState { Memo = Memo };

        state.Forget(Key("X"));

        Assert.Empty(state.Packages);
    }
}
