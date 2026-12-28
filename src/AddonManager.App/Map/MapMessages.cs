using System.Text.Json;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;

namespace AddonManager.App.Map;

/// <summary>A message from the page: "ready", "failed", "click" with an ICAO code, or "key" with F5 or Escape.</summary>
public sealed record MapEvent(string Type, string? Value);

/// <summary>The JSON between the app and the map page.</summary>
public static class MapMessages
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string Rings(IReadOnlyList<AirportRing> rings) => JsonSerializer.Serialize(new
    {
        type = "rings",
        rings = rings.Select(r => new
        {
            code = r.Code.Value,
            name = r.Name,
            lat = r.Position.Latitude,
            lon = r.Position.Longitude,
            color = r.Color.ToString().ToLowerInvariant(),
            dashed = r.Dashed,
        }),
    }, Options);

    public static string Center(AirportCode code) => JsonSerializer.Serialize(new { type = "center", code = code.Value }, Options);

    /// <summary>The page's message, or <c>null</c> for anything else.</summary>
    public static MapEvent? Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            return Text(root, "type") switch
            {
                "ready" or "failed" => new MapEvent(Text(root, "type")!, null),
                "click" when Text(root, "code") is { } code => new MapEvent("click", code),
                "key" when Text(root, "key") is { } key => new MapEvent("key", key),
                _ => null,
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Text(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
