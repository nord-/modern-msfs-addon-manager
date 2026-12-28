using AddonManager.Core.Cards;
using AddonManager.Core.Content;

namespace AddonManager.Core.Flights;

/// <summary>One end of the route; without a ring the page draws a white marker.</summary>
public sealed record RouteEnd(AirportCode Code, GeoPoint Position, bool HasRing);

/// <summary>The line a flight draws on the World Map: the great circle between its airports, not the planned waypoints.</summary>
public sealed record FlightRoute(IReadOnlyList<RouteEnd> Ends, IReadOnlyList<IReadOnlyList<GeoPoint>> Track)
{
    private const int Steps = 64;

    public static FlightRoute Of(Flight flight, IReadOnlyList<AirportRing> rings)
    {
        // The line ends at the ring, since SimBrief's position can differ from it.
        RouteEnd End(FlightAirport airport)
        {
            var ring = rings.FirstOrDefault(r => r.Code == airport.Code);
            return new RouteEnd(airport.Code, ring?.Position ?? airport.Position, ring is not null);
        }

        var from = End(flight.Departure);
        if (flight.Departure.Code == flight.Arrival.Code)
            return new FlightRoute([from], []);

        var to = End(flight.Arrival);
        return new FlightRoute([from, to], GreatCircle(from.Position, to.Position));
    }

    /// <summary>The great circle in 64 steps, in two parts when it crosses the 180° meridian; empty when both ends are the same place.</summary>
    public static IReadOnlyList<IReadOnlyList<GeoPoint>> GreatCircle(GeoPoint from, GeoPoint to)
    {
        var a = Vector(from);
        var b = Vector(to);
        var angle = Math.Acos(Math.Clamp(a.X * b.X + a.Y * b.Y + a.Z * b.Z, -1, 1));
        if (angle < 1e-9)
            return [];

        var parts = new List<IReadOnlyList<GeoPoint>>();
        var part = new List<GeoPoint> { from };
        for (var i = 1; i <= Steps; i++)
        {
            var point = i == Steps ? to : Between(a, b, angle, (double)i / Steps);
            var last = part[^1];
            if (Math.Abs(point.Longitude - last.Longitude) > 180)
            {
                var edge = last.Longitude > 0 ? 180d : -180d;
                var unwrapped = point.Longitude + 2 * edge;
                var latitude = last.Latitude + (point.Latitude - last.Latitude) * ((edge - last.Longitude) / (unwrapped - last.Longitude));
                part.Add(new GeoPoint(latitude, edge));
                parts.Add(part);
                part = [new GeoPoint(latitude, -edge)];
            }

            part.Add(point);
        }

        parts.Add(part);
        return parts;
    }

    private static GeoPoint Between((double X, double Y, double Z) a, (double X, double Y, double Z) b, double angle, double f)
    {
        var p = Math.Sin((1 - f) * angle) / Math.Sin(angle);
        var q = Math.Sin(f * angle) / Math.Sin(angle);
        var (x, y, z) = (p * a.X + q * b.X, p * a.Y + q * b.Y, p * a.Z + q * b.Z);
        return new GeoPoint(Degrees(Math.Atan2(z, Math.Sqrt(x * x + y * y))), Degrees(Math.Atan2(y, x)));
    }

    private static (double X, double Y, double Z) Vector(GeoPoint point)
    {
        var (lat, lon) = (Radians(point.Latitude), Radians(point.Longitude));
        return (Math.Cos(lat) * Math.Cos(lon), Math.Cos(lat) * Math.Sin(lon), Math.Sin(lat));
    }

    private static double Radians(double degrees) => degrees * Math.PI / 180;

    private static double Degrees(double radians) => radians * 180 / Math.PI;
}
