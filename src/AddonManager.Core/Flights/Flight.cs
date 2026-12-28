using AddonManager.Core.Content;

namespace AddonManager.Core.Flights;

/// <summary>One end of a flight, as SimBrief gives it.</summary>
public sealed record FlightAirport(AirportCode Code, string? Name, GeoPoint Position);

/// <summary>The user's latest SimBrief flight plan. It is never stored.</summary>
public sealed record Flight(
    FlightAirport Departure, FlightAirport Arrival, int? DistanceNm,
    string? TypeCode, string? AircraftName, DateTimeOffset? MadeAt, string? BriefingId);
