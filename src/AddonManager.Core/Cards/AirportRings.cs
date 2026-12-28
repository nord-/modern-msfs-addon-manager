using AddonManager.Core.Content;
using AddonManager.Core.Packages;

namespace AddonManager.Core.Cards;

public enum RingColor { Blue, Green, Grey, Yellow }

/// <summary>One airport on the World Map. <c>CardId</c> is the card a click opens; null for a Marketplace airport without one.</summary>
public sealed record AirportRing(
    AirportCode Code, string? Name, GeoPoint Position, RingColor Color, bool Dashed,
    long? CardId, IReadOnlyList<BuiltInPart> Marketplace);

/// <summary>The rings of the World Map (World Map design sections 3 and 4).</summary>
public static class AirportRings
{
    /// <summary>One ring per ICAO code with a known position and a Marketplace package, an add-on or a GSX profile; sorted by code.</summary>
    public static IReadOnlyList<AirportRing> Build(Board board, BoardInput input)
    {
        var marketplace = BoardBuilder.SimManagedAirportLinks(input)
            .ToLookup(l => l.Code, l => BoardBuilder.PartOf(l.Package, l.Code));

        // Per code: whether any add-on there is on, and the first card in board order with an add-on or a profile there.
        var addOnOn = new Dictionary<AirportCode, bool>();
        var profiles = new HashSet<AirportCode>();
        var profilesOn = new HashSet<AirportCode>();
        var cards = new Dictionary<AirportCode, long>();
        foreach (var card in board.Cards)
        {
            var owned = card.Packages.Where(p => p.Kind == PackageKind.Folder).SelectMany(p => p.OwnCodes).ToHashSet();
            var typed = card.Codes.Where(c => !owned.Contains(c)).ToList();
            var profiled = card.Packages.Where(p => p.Kind == PackageKind.GsxProfile && p.Presence == Presence.Found).SelectMany(p => p.Codes).ToHashSet();
            foreach (var package in card.Packages)
            {
                if (package.Kind == PackageKind.GsxProfile && package.Presence == Presence.Found)
                {
                    foreach (var code in package.Codes)
                    {
                        profiles.Add(code);
                        if (!package.Off)
                            profilesOn.Add(code);
                        cards.TryAdd(code, card.Id);
                    }
                }
                else if (package.Kind == PackageKind.Folder && package.CanSwitch)
                {
                    // A profile's code is the profile's, not a typed one; only an add-on without codes of its own takes it (a merged card).
                    foreach (var code in package.OwnCodes.Concat(typed.Where(c => package.OwnCodes.Count == 0 || !profiled.Contains(c))))
                    {
                        addOnOn[code] = package.On || addOnOn.GetValueOrDefault(code);
                        cards.TryAdd(code, card.Id);
                    }
                }
            }
        }

        var rings = new List<AirportRing>();
        foreach (var code in marketplace.Select(g => g.Key).Union(addOnOn.Keys).Union(profiles).OrderBy(c => c.Value, StringComparer.Ordinal))
        {
            if (!input.Analysis.Airports.TryGetValue(code, out var airport) || airport.Position is not { } position)
            {
                continue;
            }

            var builtIn = marketplace[code].Any();
            var color = !addOnOn.TryGetValue(code, out var on) ? RingColor.Blue
                : on ? (builtIn ? RingColor.Yellow : RingColor.Green)
                : builtIn ? RingColor.Blue : RingColor.Grey;
            rings.Add(new AirportRing(
                code,
                airport.Name,
                position,
                color,
                input.GsxFolderFound && !profilesOn.Contains(code),
                board.MarkerCard(code)?.Id ?? (cards.TryGetValue(code, out var id) ? id : null),
                [.. marketplace[code].OrderBy(p => p.Name.Value, StringComparer.OrdinalIgnoreCase)]));
        }

        return rings;
    }
}
