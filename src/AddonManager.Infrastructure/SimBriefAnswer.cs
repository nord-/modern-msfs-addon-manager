using System.Globalization;
using System.Text.Json;
using AddonManager.Core.Content;
using AddonManager.Core.Flights;

namespace AddonManager.Infrastructure;

/// <summary>Reads SimBrief's <c>json=v2</c> answer, where every value is text and numbers use a decimal point.</summary>
public static class SimBriefAnswer
{
    /// <summary>The flight in the answer, or null when it cannot be read or lacks a required value.</summary>
    public static Flight? Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (Airport(root, "origin") is not { } from || Airport(root, "destination") is not { } to)
                return null;

            var id = Text(root, "params", "request_id");
            return new Flight(
                from,
                to,
                Number(Text(root, "general", "gc_distance")) is { } distance ? (int)Math.Round(distance) : null,
                Text(root, "aircraft", "icao_code"),
                Text(root, "aircraft", "name"),
                DateTimeOffset.TryParse(Text(root, "params", "time_generated"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var made) ? made : null,
                id?.All(char.IsAsciiDigit) == true ? id : null);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static FlightAirport? Airport(JsonElement root, string key)
        => AirportCode.TryParse(Text(root, key, "icao_code"), out var code)
           && Number(Text(root, key, "pos_lat")) is { } latitude and >= -90 and <= 90
           && Number(Text(root, key, "pos_long")) is { } longitude and >= -180 and <= 180
            ? new FlightAirport(code, Text(root, key, "name"), new GeoPoint(latitude, longitude))
            : null;

    /// <summary>A text value that is not empty; SimBrief sends an empty array or object for some values it lacks.</summary>
    private static string? Text(JsonElement root, string section, string key)
        => root.ValueKind == JsonValueKind.Object
           && root.TryGetProperty(section, out var parent) && parent.ValueKind == JsonValueKind.Object
           && parent.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
           && value.GetString() is { Length: > 0 } text
            ? text
            : null;

    private static double? Number(string? text)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number) ? number : null;
}
