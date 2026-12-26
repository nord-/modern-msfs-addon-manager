using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;
using static AddonManager.Core.Tests.Content.ContentBuilder;

namespace AddonManager.Core.Tests.Cards;

public sealed class GsxCardTests
{
    private static World NewWorld()
    {
        var w = new World();
        w.Library(@"C:\Sim\Addons");
        return w;
    }

    private static Board Wall(World w)
    {
        w.Place();
        return BoardBuilder.Build(w.State, w.Input());
    }

    private static Card OnlyCard(Board board) => Assert.Single(board.Cards);

    [Fact]
    public void An_airport_card_with_one_profile_is_marked_installed()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.Profile("eham", "EHAM");

        var card = OnlyCard(Wall(w));

        Assert.Equal(GsxMark.Installed, card.Gsx);
        Assert.Equal([new PackageName("eham")], Assert.Single(card.GsxAirports).Profiles.Select(p => p.Name));
    }

    [Fact]
    public void An_airport_card_without_a_profile_is_marked_missing_with_a_search_link()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", ["EHAM"]));

        var card = OnlyCard(Wall(w));

        Assert.Equal(GsxMark.Missing, card.Gsx);
        Assert.Equal("https://flightsim.to/miscellaneous/gsx-pro?q=eham", Assert.Single(card.GsxAirports).SearchLink);
    }

    [Fact]
    public void A_profile_package_carries_its_creator()
    {
        var w = NewWorld();
        w.Add(Scenery("ensb-x", ["ENSB"]));
        w.Profile("ENSB-LukSid", "ENSB", creator: "LukSid");

        var card = OnlyCard(Wall(w));

        Assert.Equal("LukSid", card.Packages.Single(p => p.Kind == PackageKind.GsxProfile).Creator);
    }

    [Fact]
    public void Two_profiles_mark_the_card()
    {
        var w = NewWorld();
        w.Add(Scenery("lfpg-x", ["LFPG"]));
        w.Profile("lfpg-b", "LFPG");
        w.Profile("lfpg-a", "LFPG");

        var card = OnlyCard(Wall(w));

        Assert.Equal(GsxMark.TwoProfiles, card.Gsx);
        Assert.Equal([new PackageName("lfpg-a"), new PackageName("lfpg-b")], Assert.Single(card.GsxAirports).Profiles.Select(p => p.Name));
    }

    [Fact]
    public void A_card_sharing_an_icao_code_with_two_profiles_is_marked_too()
    {
        var w = NewWorld();
        w.Add(Scenery("yq05-x", ["YQ05"]));
        w.Add(Scenery("pair", ["YMUZ", "YQ05"]));
        w.Profile("yq05-a", "YQ05");
        w.Profile("yq05-b", "YQ05");

        var board = Wall(w);

        Assert.Equal(2, board.Cards.Count);
        foreach (var card in board.Cards)
        {
            Assert.Equal(GsxMark.TwoProfiles, card.GsxAirports.Single(a => a.Code == Code("YQ05")).Status);
        }
    }

    [Fact]
    public void A_several_card_is_marked_by_its_first_icao_code()
    {
        var w = NewWorld();
        w.Add(Scenery("pair", ["YMUZ", "YQ05"]));
        w.Place();
        w.Profile("yq05", "YQ05");

        var card = OnlyCard(Wall(w));

        Assert.Equal(GsxMark.Missing, card.Gsx);
        Assert.Equal([Code("YMUZ"), Code("YQ05")], card.GsxAirports.Select(a => a.Code));
        Assert.Equal([GsxMark.Missing, GsxMark.Installed], card.GsxAirports.Select(a => a.Status));
    }

    [Fact]
    public void A_card_without_an_icao_code_has_no_gsx_mark()
    {
        var w = NewWorld();
        w.Add(Scenery("landscape", hasBgl: true));

        var card = OnlyCard(Wall(w));

        Assert.Empty(card.Codes);
        Assert.Equal(GsxMark.None, card.Gsx);
        Assert.Empty(card.GsxAirports);
    }

    [Fact]
    public void Without_a_gsx_folder_there_are_no_pills_and_the_cards_stay()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.Add(Scenery("lfpg-x", ["LFPG"]));
        w.Profile("eham", "EHAM");
        w.Profile("lfpg-a", "LFPG");
        w.Profile("lfpg-b", "LFPG");
        w.Place();
        w.WithoutProfile("eham");
        w.WithoutProfile("lfpg-a");
        w.WithoutProfile("lfpg-b");
        w.GsxFolderFound = false;

        var board = BoardBuilder.Build(w.State, w.Input());

        Assert.Equal(2, board.Cards.Count);
        Assert.All(board.Cards, card =>
        {
            Assert.Equal(GsxMark.None, card.Gsx);
            Assert.Empty(card.GsxAirports);
        });
    }
}
