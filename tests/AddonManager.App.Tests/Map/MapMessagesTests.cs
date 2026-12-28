using System.Globalization;
using AddonManager.App.Map;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Flights;
using static AddonManager.App.Tests.ViewModels.Boards;

namespace AddonManager.App.Tests.Map;

public sealed class MapMessagesTests
{
    [Fact]
    public void Rings_are_written_the_same_on_swedish_windows()
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("sv-SE");
        try
        {
            var ring = new AirportRing(Code("EHAM"), "Schiphol", new GeoPoint(52.3, 4.75), RingColor.Yellow, true, 1, []);
            Assert.Equal(
                """{"type":"rings","rings":[{"code":"EHAM","name":"Schiphol","lat":52.3,"lon":4.75,"color":"yellow","dashed":true}]}""",
                MapMessages.Rings([ring]));
        }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Fact]
    public void Center_names_the_code() => Assert.Equal("""{"type":"center","code":"EHAM"}""", MapMessages.Center(Code("EHAM")));

    [Fact]
    public void A_flight_is_written_the_same_on_swedish_windows()
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("sv-SE");
        try
        {
            var route = new FlightRoute(
                [new RouteEnd(Code("RJTT"), new GeoPoint(35.5, 139.75), true), new RouteEnd(Code("KSFO"), new GeoPoint(37.6, -122.375), false)],
                [[new GeoPoint(35.5, 139.75), new GeoPoint(45.25, 180)], [new GeoPoint(45.25, -180), new GeoPoint(37.6, -122.375)]]);

            Assert.Equal(
                """{"type":"flight","ends":[{"code":"RJTT","lat":35.5,"lon":139.75,"ring":true},{"code":"KSFO","lat":37.6,"lon":-122.375,"ring":false}],"track":[[[139.75,35.5],[180,45.25]],[[-180,45.25],[-122.375,37.6]]],"fit":true}""",
                MapMessages.Flight(route, true));
        }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Fact]
    public void No_flight_is_a_message_of_its_own() => Assert.Equal("""{"type":"noflight"}""", MapMessages.NoFlight);

    [Fact]
    public void Page_events_are_read()
    {
        Assert.Equal(new MapEvent("ready", null), MapMessages.Parse("""{"type":"ready"}"""));
        Assert.Equal(new MapEvent("failed", null), MapMessages.Parse("""{"type":"failed"}"""));
        Assert.Equal(new MapEvent("click", "EHAM"), MapMessages.Parse("""{"type":"click","code":"EHAM"}"""));
        Assert.Equal(new MapEvent("key", "F5"), MapMessages.Parse("""{"type":"key","key":"F5"}"""));
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"type":7}""")]
    [InlineData("""{"type":"click"}""")]
    [InlineData("""{"type":"click","code":7}""")]
    [InlineData("""{"type":"delete","code":"EHAM"}""")]
    public void Anything_else_is_ignored(string json) => Assert.Null(MapMessages.Parse(json));
}
