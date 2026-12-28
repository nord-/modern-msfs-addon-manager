using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using static AddonManager.Core.Tests.Content.ContentBuilder;

namespace AddonManager.Core.Tests.Cards;

public sealed class AirportFactsTests
{
    private static World NewWorld()
    {
        var w = new World();
        w.Library(@"C:\Lib");
        return w;
    }

    private static Board Build(World w) => BoardBuilder.Build(w.State, w.Input());

    [Fact]
    public void A_code_with_nothing_has_no_facts()
    {
        var w = NewWorld();
        w.Generic("ESSA");

        Assert.False(Build(w).Airports.ContainsKey(Code("ESSA")));
    }

    [Fact]
    public void An_add_on_without_a_position_still_has_facts()
    {
        var w = NewWorld();
        w.Add(Scenery("addon", records: ["ESSA"]));
        w.Place();

        var board = Build(w);

        var facts = board.Airports[Code("ESSA")];
        Assert.Null(facts.Position);
        Assert.Single(facts.AddOnCards);
        Assert.Empty(board.Rings);
    }

    [Fact]
    public void Add_ons_on_two_cards_are_both_listed()
    {
        var w = NewWorld();
        w.AddOn("one", "ESSA");
        w.AddOn("two", "ESSA");
        w.Linked("two");
        var first = w.Group(Category.Scenery, "one");
        var second = w.Group(Category.Scenery, "two");

        var facts = Build(w).Airports[Code("ESSA")];

        Assert.Equal([first.Id, second.Id], facts.AddOnCards.Order());
        Assert.True(facts.AddOnOn);
    }

    [Fact]
    public void Profiles_on_and_off_are_listed()
    {
        var w = NewWorld();
        w.Profile("essa-a", "ESSA");
        w.Profile("essa-b", "ESSA", off: true);
        w.Place();

        var profiles = Build(w).Airports[Code("ESSA")].Profiles.OrderBy(p => p.Path, StringComparer.Ordinal);

        Assert.Equal([(@"C:\GSX\essa-a.ini", false), (@"C:\GSX\essa-b.off", true)], profiles.Select(p => (p.Path, p.Off)));
    }

    [Fact]
    public void The_board_lists_the_built_in_aircraft_with_a_type()
    {
        var w = NewWorld();
        BuiltIn(w, "asobo-aircraft-c152", "C152");
        BuiltIn(w, "asobo-aircraft-plain", null);
        BuiltIn(w, "asobo-traffic", "B738", isAirTraffic: true);

        var aircraft = Assert.Single(Build(w).BuiltInAircraft);

        Assert.Equal("asobo-aircraft-c152", aircraft.Part.Name.Value);
        Assert.Equal(["C152"], aircraft.TypeDesignators);
    }

    [Fact]
    public void A_package_carries_its_own_type_designators()
    {
        var w = NewWorld();
        w.Add(Plane("c152", "C152"));
        w.Add(Plane("c172", "C172"));
        w.Group(Category.Aircraft, "c152", "c172");

        var packages = Assert.Single(Build(w).Cards).Packages;

        Assert.Equal(["C152"], packages.Single(p => p.Name.Value == "c152").TypeDesignators);
        Assert.Equal(["C172"], packages.Single(p => p.Name.Value == "c172").TypeDesignators);
    }

    [Fact]
    public void Without_a_gsx_folder_the_board_knows_no_gsx()
    {
        var w = NewWorld();
        w.GsxFolderFound = false;

        Assert.False(Build(w).KnowsGsx);
    }

    private static PackageContent Plane(string name, string type)
        => Aircraft(name) with { AircraftConfigs = [new AircraftConfig(name, null, type)] };

    private static void BuiltIn(World w, string name, string? type, bool isAirTraffic = false)
        => w.SimManaged(Aircraft(name, isAirTraffic: isAirTraffic) with { AircraftConfigs = [new AircraftConfig(name, null, type)] });
}
