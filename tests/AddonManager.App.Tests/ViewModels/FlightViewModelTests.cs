using System.Globalization;
using AddonManager.App.ViewModels;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using static AddonManager.App.Tests.ViewModels.Boards;
using static AddonManager.App.Tests.ViewModels.FlightBoards;

namespace AddonManager.App.Tests.ViewModels;

public sealed class FlightViewModelTests
{
    private const string Flightsim = "https://flightsim.to/airports?q=essa";

    private static FlightRowViewModel Departure(Board board) => new FlightViewModel(Plan(), board).Rows[0];

    [Theory]
    //           add-ons on     marketplace status                        tone                 search
    [InlineData(1, true,  false, "On",                         FlightTone.Good,    false)]
    [InlineData(1, false, false, "Off",                        FlightTone.Neutral, false)]
    [InlineData(1, false, true,  "Marketplace, add-on is off", FlightTone.Neutral, false)]
    [InlineData(0, false, true,  "Marketplace",                FlightTone.Neutral, false)]
    [InlineData(0, false, false, "No scenery",                 FlightTone.Missing, true)]
    public void Every_scenery_status_has_its_text(int addOns, bool on, bool marketplace, string text, FlightTone tone, bool search)
    {
        var board = Board().With(Facts("ESSA", addOns: addOns == 0 ? [] : [1], on: on, marketplace: marketplace));

        var row = Departure(board);

        Assert.Equal((text, tone, search ? Flightsim : null), (row.Status, row.StatusTone, row.ScenerySearch));
    }

    [Theory]
    //           profile: none, on, off
    [InlineData(1, "GSX",            FlightTone.Good,    false)]
    [InlineData(2, "GSX is off",     FlightTone.Neutral, false)]
    [InlineData(0, "No GSX profile", FlightTone.Missing, true)]
    public void Every_gsx_status_has_its_text(int profile, string text, FlightTone tone, bool search)
    {
        CardPackage[] profiles = profile == 0 ? [] : [Profile("essa", off: profile == 2)];

        var row = Departure(Board().With(Facts("ESSA", profiles: profiles)));

        Assert.Equal((text, tone), (row.Gsx, row.GsxTone));
        Assert.Equal(search, row.GsxSearch is not null);
    }

    [Fact]
    public void Without_gsx_a_row_says_nothing_about_it()
    {
        var row = Departure(Board() with { KnowsGsx = false });

        Assert.Null(row.Gsx);
        Assert.Null(row.GsxSearch);
    }

    [Theory]
    [InlineData(1, true,  "Found",   FlightTone.Good)]
    [InlineData(1, false, "Off",     FlightTone.Neutral)]
    [InlineData(2, false, "Off (2)", FlightTone.Neutral)]
    [InlineData(0, false, "No aircraft with type code A20N", FlightTone.Missing)]
    public void Every_aircraft_status_has_its_text(int cards, bool on, string text, FlightTone tone)
    {
        var board = Board([.. Enumerable.Range(1, cards).Select(i => Jet(i, on))]);

        var row = new FlightViewModel(Plan(type: "A20N"), board).Rows[^1];

        Assert.Equal((text, tone, "Aircraft", "A20N"), (row.Status, row.StatusTone, row.Role, row.Code));
        Assert.Null(row.Gsx);
    }

    private static Card Jet(long id, bool on)
        => Card(id, $"A20N Jet {id}", Category.Aircraft, CardTab.Aircraft, image: @"C:\jet.png") with
        {
            Packages = [Package($"jet{id}") with { Aircraft = new AircraftPlace(AircraftPlaceKind.Container, "jet"), TypeDesignators = ["A20N"], On = on }],
        };

    [Fact]
    public void The_aircraft_row_shows_the_card_and_without_one_simbriefs_name()
    {
        var found = new FlightViewModel(Plan(type: "A20N"), Board(Jet(1, true))).Rows[^1];
        var missing = new FlightViewModel(Plan(type: "A20N"), Board()).Rows[^1];

        Assert.Equal(("Jet 1", 1L, @"C:\jet.png"), (found.Name, found.CardId, found.ImagePath));
        Assert.Equal(("FBW A32NX", null, null), (missing.Name, missing.CardId, missing.ImagePath));
    }

    [Fact]
    public void The_rows_name_their_role()
    {
        Assert.Equal(["Departure", "Arrival"], new FlightViewModel(Plan(), Board()).Rows.Select(r => r.Role));
        Assert.Equal(["Departure and arrival"], new FlightViewModel(Plan(to: "ESSA"), Board()).Rows.Select(r => r.Role));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("sv-SE")]
    public void The_head_shows_the_route_the_distance_and_the_plan(string culture)
    {
        var made = new DateTimeOffset(2025, 7, 19, 18, 15, 42, TimeSpan.Zero);
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo(culture);
        try
        {
            var vm = new FlightViewModel(Plan(type: "A20N", made: made), Board());

            Assert.Equal("ESSA → EKCH", vm.Route);
            Assert.Equal("295 nm direct", vm.Distance);
            Assert.Equal("A20N · made " + made.ToLocalTime().ToString("d MMM HH:mm", CultureInfo.InvariantCulture), vm.Plan);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void A_missing_part_of_the_head_is_not_shown()
    {
        var bare = new FlightViewModel(Plan(distance: null, briefing: null), Board());
        var typed = new FlightViewModel(Plan(type: "A20N"), Board());

        Assert.Equal((null, null, null), (bare.Distance, bare.Plan, bare.BriefingLink));
        Assert.Equal("A20N", typed.Plan);
        Assert.Equal("https://dispatch.simbrief.com/briefing/123456789", typed.BriefingLink);
    }

    [Fact]
    public void The_button_counts_cards_and_profiles()
    {
        var vm = new FlightViewModel(Plan(), Board().With(Facts("ESSA", addOns: [1], on: true)));
        Assert.Null(vm.TurnOnText);

        vm.Update(Board().With(Facts("ESSA", addOns: [1])));
        Assert.Equal("Turn on 1 add-on", vm.TurnOnText);

        vm.Update(Board().With(Facts("ESSA", addOns: [1], profiles: Profile("essa", off: true))));
        Assert.Equal("Turn on 2 add-ons", vm.TurnOnText);
    }
}
