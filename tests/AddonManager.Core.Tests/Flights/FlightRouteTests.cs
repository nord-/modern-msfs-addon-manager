using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Flights;
using static AddonManager.Core.Tests.Content.ContentBuilder;

namespace AddonManager.Core.Tests.Flights;

public sealed class FlightRouteTests
{
    private static readonly GeoPoint Lemd = new(40.472222, -3.560833);
    private static readonly GeoPoint Kjfk = new(40.639722, -73.778889);
    private static readonly GeoPoint Rjtt = new(35.553333, 139.781111);
    private static readonly GeoPoint Ksfo = new(37.618889, -122.375);

    private static Flight Plan(string from, GeoPoint at, string to, GeoPoint toAt)
        => new(new(Code(from), null, at), new(Code(to), null, toAt), null, null, null, null, null);

    [Fact]
    public void The_route_ends_at_the_ring_when_there_is_one()
    {
        var ringAt = new GeoPoint(59.6540, 17.9200);
        var ring = new AirportRing(Code("ESSA"), null, ringAt, RingColor.Green, false, null, []);
        var ekch = new GeoPoint(55.617917, 12.655972);

        var route = FlightRoute.Of(Plan("ESSA", new(59.651944, 17.918611), "EKCH", ekch), [ring]);

        Assert.Equal([new RouteEnd(Code("ESSA"), ringAt, true), new RouteEnd(Code("EKCH"), ekch, false)], route.Ends);
        var track = Assert.Single(route.Track);
        Assert.Equal((ringAt, ekch), (track[0], track[^1]));
    }

    [Fact]
    public void A_great_circle_bends_towards_the_pole()
    {
        var part = Assert.Single(FlightRoute.GreatCircle(Lemd, Kjfk));

        Assert.Equal(65, part.Count);
        Assert.InRange(part[32].Latitude, 46, 47);
    }

    [Theory]
    [InlineData(false, 180)]
    [InlineData(true, -180)]
    public void A_route_over_the_pacific_is_split_at_the_date_line(bool back, double firstEnd)
    {
        var parts = back ? FlightRoute.GreatCircle(Ksfo, Rjtt) : FlightRoute.GreatCircle(Rjtt, Ksfo);

        Assert.Equal(2, parts.Count);
        Assert.Equal(firstEnd, parts[0][^1].Longitude);
        Assert.Equal(-firstEnd, parts[1][0].Longitude);
        Assert.Equal(parts[0][^1].Latitude, parts[1][0].Latitude);
        Assert.All(parts, part => Assert.All(part.Zip(part.Skip(1)), step => Assert.True(Math.Abs(step.Second.Longitude - step.First.Longitude) <= 10)));
    }

    [Fact]
    public void The_same_airport_has_one_end_and_no_track()
    {
        var route = FlightRoute.Of(Plan("ESSA", Lemd, "ESSA", Lemd), []);

        Assert.Single(route.Ends);
        Assert.Empty(route.Track);
    }
}
