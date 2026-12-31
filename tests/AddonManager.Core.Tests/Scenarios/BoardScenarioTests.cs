using AddonManager.Core.Cards;
using AddonManager.Core.Community;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using AddonManager.Core.Tests.Cards;
using AddonManager.Core.Tests.Fakes;

namespace AddonManager.Core.Tests.Scenarios;

/// <summary>The card wall over Rickard's sanitised content (spec 13); every expectation is a real-world example from spec 6.4 to 6.6.</summary>
public sealed class BoardScenarioTests
{
    private static (UserState State, BoardInput Input, Board Board, IReadOnlyDictionary<PackageName, PackageSummary> Catalog) Wall(LibraryRoot[]? libraries = null)
    {
        var (state, input) = RickardWorld.Build(libraries);
        Settlement.Apply(state, input.Reanalyze(state), World.Now);
        var settled = input.Reanalyze(state);
        return (state, input, BoardBuilder.Build(state, settled), PackageCatalog.Build(state, settled));
    }

    private static readonly Board Shared = Wall().Board;

    private static AirportCode Code(string text) => Assert.IsType<AirportCode>(AirportCode.TryParse(text, out var c) ? c : null);

    private static string[] Codes(Card card) => [.. card.Codes.Select(c => c.Value)];

    private static Card CardOf(string name, Board? board = null)
        => Assert.IsType<Card>((board ?? Shared).CardOf(PackageKey.Folder(new PackageName(name))));

    private static CardPackage PackageOf(string name)
        => CardOf(name).Packages.First(p => p.Name == new PackageName(name));

    private static string[] Names(Card card) => [.. card.Packages.Select(p => p.Name.Value).Order(StringComparer.Ordinal)];

    [Fact]
    public void Eham_is_one_airport_card_with_three_packages()
    {
        var card = Assert.Single(Shared.CardsAt(Code("EHAM")));

        Assert.Equal(Category.Scenery, card.Section);
        Assert.Equal(CardTab.Airports, card.Tab);
        Assert.Equal(["EHAM"], Codes(card));
        Assert.Equal(
            ["brickbybrickdesign-airport-eham-amsterdam", "duijffmedia-airport-eham-amsterdam", "duijffmedia-schiphol-amsterdam-mega-enhancement-lighting"],
            Names(card));
    }

    [Fact]
    public void Mount_mulligan_is_a_several_card_with_both_icao_codes()
    {
        var card = CardOf("sltcreations-airport-yq05-mount-mulligan");

        Assert.True(card.Several);
        Assert.Equal(["YMUZ", "YQ05"], Codes(card));
        Assert.Equal(CardTab.Airports, card.Tab);
        Assert.Equal(PackageOf("sltcreations-airport-yq05-mount-mulligan").DisplayName, card.Name);
    }

    [Fact]
    public void Asf_mission_demo_is_a_several_card()
    {
        var card = CardOf("asf-mission-demo");

        Assert.True(card.Several);
        Assert.Equal(["FEFA", "FEGK"], Codes(card));
        Assert.Equal(Category.Scenery, card.Section);
        Assert.Equal(CardTab.Airports, card.Tab);
    }

    [Fact]
    public void Alice_springs_is_a_plain_ybas_card()
    {
        var card = CardOf("tag21-airport-ybas-alice-springs");

        Assert.Equal(["YBAS"], Codes(card));
        Assert.False(card.Several);
        Assert.Equal(CardTab.Airports, card.Tab);
    }

    [Fact]
    public void Both_sal1800_170b_packages_share_one_aircraft_card()
    {
        var card = CardOf("sal1800-cessna-170b-backcountry");

        Assert.Equal(card.Id, CardOf("sal1800-cessna-super-170b-OPTIONAL").Id);
        Assert.Equal(Category.Aircraft, card.Section);
        Assert.Equal(["C170"], card.TypeDesignators);
    }

    [Fact]
    public void A_livery_for_an_add_on_aircraft_is_on_that_aircrafts_card()
    {
        var card = CardOf("AS_CRJ_900_SAS_New_EIGEH");

        Assert.Equal(Category.Aircraft, card.Section);
        Assert.Contains(card.Packages, p => p.Name.Value == "aerosoft-crj");
        Assert.Empty(card.BuiltIns);
    }

    [Fact]
    public void Photo_textures_without_bgl_are_scenery()
    {
        var (_, _, _, catalog) = Wall();

        Assert.Equal(Category.Scenery, catalog[new PackageName("yara-cj-aerial")].Section);
        Assert.Equal(Category.Scenery, CardOf("yara-cj-aerial").Section);
    }

    [Fact]
    public void Settling_twice_changes_nothing()
    {
        var (state, input) = RickardWorld.Build();

        Assert.True(Settlement.Apply(state, input.Reanalyze(state), World.Now));
        Assert.False(Settlement.Apply(state, input.Reanalyze(state), World.Now));
    }

    [Fact]
    public void Every_package_is_on_at_most_one_card_and_no_card_is_empty()
    {
        var (state, _, board, catalog) = Wall();
        var held = board.Cards.SelectMany(c => c.Packages).Select(p => (p.Kind, p.Name)).ToList();

        Assert.Equal(held.Count, held.Distinct().Count());
        Assert.All(board.Cards, c => Assert.Equal(c.IsStored, c.Packages.Count > 0));
        Assert.All(state.Cards, c => Assert.NotEmpty(state.PackagesOn(c.Id)));
        Assert.Empty(catalog.Keys.Except(held.Where(h => h.Kind == PackageKind.Folder).Select(h => h.Name)));
    }

    [Fact]
    public void Lszr_and_gran_canaria_are_landscapes()
    {
        Assert.Equal(CardTab.Landscapes, CardOf("005builds-lszrsceneryv11").Tab);
        Assert.Equal(CardTab.Landscapes, CardOf("grancanaria").Tab);
    }

    [Fact]
    public void Human_library_animated_is_a_landscape()
        => Assert.Equal(CardTab.Landscapes, CardOf("human-library-animated").Tab);

    [Theory]
    [InlineData("yara-cj-aerial")]
    [InlineData("ywbl-cj-aerial")]
    [InlineData("yhsm-txt-cj")]
    [InlineData("yhsm-txt-e-cj")]
    [InlineData("tsr-windy-things")]
    [InlineData("tsr-windy-things-AUS")]
    [InlineData("neofly-neofly-objects")]
    [InlineData("neofly-neofly-smokes")]
    public void No_bgl_scenery_packages_are_in_scenery(string name)
    {
        var card = CardOf(name);

        Assert.Equal((Category.Scenery, CardTab.Landscapes), (card.Section, card.Tab));
    }

    [Fact]
    public void The_two_instrument_packages_are_on_the_other_tab_of_aircraft()
    {
        var names = Shared.On(Category.Aircraft, CardTab.Other).SelectMany(c => c.Packages).Select(p => p.Name.Value).Where(n => n is "pms50-instrument-gtn750-pro" or "sky4sim-os").Order(StringComparer.Ordinal);

        Assert.Equal(["pms50-instrument-gtn750-pro", "sky4sim-os"], names);
    }

    [Fact]
    public void A_mod_of_a_built_in_aircraft_has_that_aircrafts_part()
        => Assert.Equal("asobo-aircraft-c152", Assert.Single(CardOf("mge-asobo-aircraft-c152").BuiltIns).Name.Value);

    [Theory]
    [InlineData("pms50-instrument-gtn750-pro")]
    [InlineData("sky4sim-os")]
    [InlineData("fsltl-traffic-base")]
    public void Instruments_and_air_traffic_have_cards_of_their_own(string name)
        => Assert.Single(CardOf(name).Packages);

    [Fact]
    public void Air_traffic_follows_its_content_type_into_aircraft()
    {
        var card = CardOf("fsltl-traffic-base");

        Assert.Equal((Category.Aircraft, CardTab.Other), (card.Section, card.Tab));
    }
}
