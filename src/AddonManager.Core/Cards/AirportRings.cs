using AddonManager.Core.Content;

namespace AddonManager.Core.Cards;

public enum RingColor { Blue, Green, Grey, Yellow }

/// <summary>One airport on the World Map. <c>CardId</c> is the card a click opens; null for a Marketplace airport without one.</summary>
public sealed record AirportRing(
    AirportCode Code, string? Name, GeoPoint Position, RingColor Color, bool Dashed,
    long? CardId, IReadOnlyList<BuiltInPart> Marketplace);

/// <summary>The rings of the World Map (World Map design sections 3 and 4).</summary>
public static class AirportRings
{
    /// <summary>One ring per ICAO code with a known position among the facts; sorted by code.</summary>
    public static IReadOnlyList<AirportRing> Build(IReadOnlyDictionary<AirportCode, AirportFacts> facts, bool gsxFolderFound)
    {
        var rings = new List<AirportRing>();
        foreach (var airport in facts.Values.OrderBy(a => a.Code.Value, StringComparer.Ordinal))
        {
            if (airport.Position is not { } position)
            {
                continue;
            }

            var builtIn = airport.Marketplace.Count > 0;
            var color = airport.AddOnCards.Count == 0 ? RingColor.Blue
                : airport.AddOnOn ? (builtIn ? RingColor.Yellow : RingColor.Green)
                : builtIn ? RingColor.Blue : RingColor.Grey;
            rings.Add(new AirportRing(
                airport.Code,
                airport.Name,
                position,
                color,
                gsxFolderFound && airport.Profiles.All(p => p.Off),
                airport.CardId,
                airport.Marketplace));
        }

        return rings;
    }
}
