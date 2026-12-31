using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Flights;
using AddonManager.Core.Tests.Cards;
using static AddonManager.Core.Tests.Content.ContentBuilder;

namespace AddonManager.Core.Tests.Flights;

public sealed class FlightCheckTests
{
    private static World NewWorld()
    {
        var w = new World();
        w.Library(@"C:\Lib");
        return w;
    }

    private static Flight Plan(string from, string to, string? type)
        => new(
            new FlightAirport(Code(from), "FROM", new GeoPoint(59, 17)),
            new FlightAirport(Code(to), "TO", new GeoPoint(55, 12)),
            295, type, "FBW A32NX", null, null);

    private static FlightCheck Check(World w, string from = "ESSA", string to = "EKCH", string? type = null)
    {
        w.Place();
        return FlightCheck.Of(BoardBuilder.Build(w.State, w.Input()), Plan(from, to, type));
    }

    [Theory]
    //           marketplace add-ons on   expected scenery                    turns on
    [InlineData(false, 1, true,  SceneryStatus.On, 0)]
    [InlineData(true,  1, true,  SceneryStatus.On, 0)]
    [InlineData(false, 1, false, SceneryStatus.Off, 1)]
    [InlineData(false, 2, false, SceneryStatus.Off, 0)]   // two cards: the user must choose
    [InlineData(true,  1, false, SceneryStatus.MarketplaceAddOnOff, 0)]
    [InlineData(true,  0, false, SceneryStatus.Marketplace, 0)]
    [InlineData(false, 0, false, SceneryStatus.None, 0)]
    public void Scenery_follows_the_table(bool marketplace, int addOns, bool on, SceneryStatus expected, int turnsOn)
    {
        var w = NewWorld();
        if (marketplace)
            w.Marketplace("ESSA");
        for (var i = 0; i < addOns; i++)
        {
            w.AddOn($"addon{i}", "ESSA");
            if (on)
                w.Linked($"addon{i}");
            w.Group(Category.Scenery, $"addon{i}");
        }

        var check = Check(w);

        Assert.Equal(expected, check.Airports[0].Scenery);
        Assert.Equal(turnsOn, check.CardsToTurnOn.Count);
    }

    [Theory]
    //           profiles on, off  expected        turns on
    [InlineData(1, 0, FlightGsx.On, 0)]
    [InlineData(1, 1, FlightGsx.On, 0)]
    [InlineData(0, 1, FlightGsx.Off, 1)]
    [InlineData(0, 2, FlightGsx.Off, 0)]
    [InlineData(0, 0, FlightGsx.Missing, 0)]
    public void Gsx_follows_the_table(int on, int off, FlightGsx expected, int turnsOn)
    {
        var w = NewWorld();
        for (var i = 0; i < on; i++)
            w.Profile($"essa-on{i}", "ESSA");
        for (var i = 0; i < off; i++)
            w.Profile($"essa-off{i}", "ESSA", off: true);

        var check = Check(w);

        Assert.Equal(expected, check.Airports[0].Gsx);
        Assert.Equal(turnsOn, check.ProfilesToTurnOn.Count);
    }

    [Theory]
    //           built-in, cards, first on  expected              off cards  turns on
    [InlineData(false, 1, true,  AircraftStatus.Found, 0, 0)]
    [InlineData(false, 2, true,  AircraftStatus.Found, 0, 0)]
    [InlineData(true,  0, false, AircraftStatus.Found, 0, 0)]
    [InlineData(true,  1, false, AircraftStatus.Found, 0, 0)]
    [InlineData(false, 1, false, AircraftStatus.Off, 1, 1)]
    [InlineData(false, 2, false, AircraftStatus.Off, 2, 0)]
    [InlineData(false, 0, false, AircraftStatus.None, 0, 0)]
    public void Aircraft_follows_the_table(bool builtIn, int cards, bool firstOn, AircraftStatus expected, int offCards, int turnsOn)
    {
        var w = NewWorld();
        if (builtIn)
            w.SimManaged(Plane("asobo-a20n", "A20N"));
        for (var i = 0; i < cards; i++)
        {
            w.Add(Plane($"plane{i}", "A20N"));
            if (i == 0 && firstOn)
                w.Linked("plane0");
            w.Group(Category.Aircraft, $"plane{i}");
        }

        var check = Check(w, type: "A20N");
        var aircraft = check.Aircraft!;

        Assert.Equal((expected, offCards), (aircraft.Status, aircraft.OffCards));
        Assert.Equal(turnsOn, check.CardsToTurnOn.Count);
    }

    [Fact]
    public void Only_a_profile_is_no_scenery()
    {
        var w = NewWorld();
        w.Profile("essa-gsx", "ESSA");

        var essa = Check(w).Airports[0];

        Assert.Equal((SceneryStatus.None, FlightGsx.On), (essa.Scenery, essa.Gsx));
    }

    [Fact]
    public void Without_a_gsx_folder_nothing_is_said_about_gsx()
    {
        var w = NewWorld();
        w.GsxFolderFound = false;
        w.Profile("essa-gsx", "ESSA", off: true);

        var check = Check(w);

        Assert.All(check.Airports, a => Assert.Equal(FlightGsx.Hidden, a.Gsx));
        Assert.Empty(check.ProfilesToTurnOn);
    }

    [Fact]
    public void With_gsx_turned_off_in_settings_nothing_is_said_about_it()
    {
        var w = NewWorld();
        w.State.ShowGsx = false;
        w.Profile("essa-gsx", "ESSA", off: true);

        var check = Check(w);

        Assert.All(check.Airports, a => Assert.Equal(FlightGsx.Hidden, a.Gsx));
        Assert.Empty(check.ProfilesToTurnOn);
    }

    [Fact]
    public void A_livery_that_is_on_does_not_make_the_aircraft_found()
    {
        var w = NewWorld();
        w.Add(Plane("plane", "A20N"));
        w.Add(Aircraft("livery", [("livery", "plane")]) with { AircraftConfigs = [new AircraftConfig("livery", "plane", "A20N")] });
        w.Linked("livery");
        var card = w.Group(Category.Aircraft, "plane", "livery");

        var check = Check(w, type: "A20N");

        Assert.Equal(AircraftStatus.Off, check.Aircraft!.Status);
        Assert.Equal([card.Id], check.CardsToTurnOn);
    }

    [Fact]
    public void A_livery_inside_an_aircraft_package_is_not_its_type()
    {
        var w = NewWorld();
        w.Add(Aircraft("pack") with { AircraftConfigs = [new AircraftConfig("own", null, "C152"), new AircraftConfig("paint", "elsewhere", "A20N")] });
        w.Linked("pack");
        w.Group(Category.Aircraft, "pack");

        Assert.Equal(AircraftStatus.None, Check(w, type: "A20N").Aircraft!.Status);
    }

    [Fact]
    public void A_variant_of_the_packages_own_aircraft_counts()
    {
        var w = NewWorld();
        w.Add(Aircraft("pack") with { AircraftConfigs = [new AircraftConfig("own", null, "A320"), new AircraftConfig("neo", "own", "A20N")] });
        w.Linked("pack");
        w.Group(Category.Aircraft, "pack");

        Assert.Equal(AircraftStatus.Found, Check(w, type: "A20N").Aircraft!.Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_built_in_aircraft_names_the_card_that_shows_it(bool livery)
    {
        var w = NewWorld();
        w.SimManaged(Plane("asobo-a20n", "A20N"));
        if (livery)
            w.Add(Aircraft("red", [("red", "asobo-a20n")]));
        w.Place();
        var board = BoardBuilder.Build(w.State, w.Input());

        var check = FlightCheck.Of(board, Plan("ESSA", "EKCH", "A20N"));

        Assert.Equal(Assert.Single(board.Cards).Id, check.Aircraft!.CardId);
        Assert.Empty(check.CardsToTurnOn);
    }

    [Fact]
    public void A_built_in_livery_is_no_built_in_aircraft()
    {
        var w = NewWorld();
        w.SimManaged(Aircraft("asobo-livery") with { AircraftConfigs = [new AircraftConfig("paint", "elsewhere", "A20N")] });

        Assert.Equal(AircraftStatus.None, Check(w, type: "A20N").Aircraft!.Status);
    }

    [Fact]
    public void A_card_of_liveries_only_is_no_aircraft()
    {
        var w = NewWorld();
        w.Add(Aircraft("livery", [("livery", "elsewhere")]) with { AircraftConfigs = [new AircraftConfig("livery", "elsewhere", "A20N")] });
        w.Group(Category.Aircraft, "livery");

        Assert.Equal(AircraftStatus.None, Check(w, type: "A20N").Aircraft!.Status);
    }

    [Fact]
    public void The_other_type_on_a_merged_card_does_not_count()
    {
        var w = NewWorld();
        w.Add(Plane("c152", "C152"));
        w.Add(Plane("c172", "C172"));
        w.Linked("c152");
        w.Group(Category.Aircraft, "c152", "c172");

        Assert.Equal(AircraftStatus.Off, Check(w, type: "C172").Aircraft!.Status);
    }

    [Fact]
    public void The_type_is_compared_without_case()
    {
        var w = NewWorld();
        w.Add(Plane("plane", "a20n"));
        w.Linked("plane");
        w.Group(Category.Aircraft, "plane");

        Assert.Equal(AircraftStatus.Found, Check(w, type: "A20N").Aircraft!.Status);
    }

    [Fact]
    public void The_same_airport_at_both_ends_is_one_row()
    {
        var w = NewWorld();
        w.AddOn("addon", "ESSA");

        var check = Check(w, to: "ESSA");

        Assert.Single(check.Airports);
        Assert.Single(check.CardsToTurnOn);
    }

    [Fact]
    public void A_card_with_both_airports_is_turned_on_once()
    {
        var w = NewWorld();
        w.AddOn("essa", "ESSA");
        w.AddOn("ekch", "EKCH");
        var card = w.Group(Category.Scenery, "essa", "ekch");

        Assert.Equal([card.Id], Check(w).CardsToTurnOn);
    }

    [Fact]
    public void The_name_comes_from_the_card_then_the_app_then_simbrief()
    {
        var w = NewWorld();
        w.AddOn("addon", "ESSA");
        w.Marketplace("EKCH");
        w.Generic("ESGG");
        w.Profile("esgg-gsx", "ESGG", knownAirport: false);
        w.Place();
        var board = BoardBuilder.Build(w.State, w.Input());

        var withCard = FlightCheck.Of(board, Plan("ESSA", "EKCH", null));
        var airports = board.Airports.ToDictionary();
        airports[Code("ESGG")] = airports[Code("ESGG")] with { Name = "ESGG" };
        var generic = FlightCheck.Of(board with { Cards = [], Airports = airports }, Plan("ESGG", "EKCH", null));

        Assert.Equal(board.Find(withCard.Airports[0].CardId!.Value)!.Name, withCard.Airports[0].Name);
        Assert.Equal("EKCH Arlanda", withCard.Airports[1].Name);      // the built-in airport's card
        Assert.Equal("Arlanda", generic.Airports[1].Name);       // no card: the app's name
        Assert.Equal("FROM", generic.Airports[0].Name);          // the sim's generic data names an airport by its code
    }

    [Fact]
    public void Without_a_type_there_is_no_aircraft() => Assert.Null(Check(NewWorld()).Aircraft);

    private static PackageContent Plane(string name, string type)
        => Aircraft(name) with { AircraftConfigs = [new AircraftConfig(name, null, type)] };
}
