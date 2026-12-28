using AddonManager.Core.Content;
using AddonManager.Core.Packages;

namespace AddonManager.Core.Cards;

/// <summary>What the app has for one ICAO code; only codes with a Marketplace package, an add-on or a GSX profile have one.</summary>
public sealed record AirportFacts(
    AirportCode Code, string? Name, GeoPoint? Position,
    IReadOnlyList<BuiltInPart> Marketplace,
    IReadOnlyList<long> AddOnCards,
    bool AddOnOn,
    IReadOnlyList<CardPackage> Profiles,
    long? CardId)
{
    /// <summary>
    /// <c>AddOnCards</c> are the cards with a switchable add-on at the code, in board order; <c>Profiles</c> the Found GSX profiles,
    /// on and off; <c>CardId</c> the card a click opens.
    /// </summary>
    public static IReadOnlyDictionary<AirportCode, AirportFacts> Build(Board board, BoardInput input)
    {
        var marketplace = BoardBuilder.SimManagedAirportLinks(input)
            .ToLookup(l => l.Code, l => BoardBuilder.PartOf(l.Package, l.Code));

        // Per code: whether any add-on there is on, and the first card in board order with an add-on or a profile there.
        var addOnOn = new Dictionary<AirportCode, bool>();
        var addOnCards = new Dictionary<AirportCode, List<long>>();
        var profiles = new Dictionary<AirportCode, List<CardPackage>>();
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
                        ListOf(profiles, code).Add(package);
                        cards.TryAdd(code, card.Id);
                    }
                }
                else if (package.Kind == PackageKind.Folder && package.CanSwitch)
                {
                    // A profile's code is the profile's, not a typed one; only an add-on without codes of its own takes it (a merged card).
                    foreach (var code in package.OwnCodes.Concat(typed.Where(c => package.OwnCodes.Count == 0 || !profiled.Contains(c))))
                    {
                        addOnOn[code] = package.On || addOnOn.GetValueOrDefault(code);
                        var at = ListOf(addOnCards, code);
                        if (!at.Contains(card.Id))
                            at.Add(card.Id);
                        cards.TryAdd(code, card.Id);
                    }
                }
            }
        }

        return marketplace.Select(g => g.Key).Union(addOnOn.Keys).Union(profiles.Keys).ToDictionary(code => code, code =>
        {
            var airport = input.Analysis.Airports.GetValueOrDefault(code);
            return new AirportFacts(
                code,
                airport?.Name,
                airport?.Position,
                [.. marketplace[code].OrderBy(p => p.Name.Value, StringComparer.OrdinalIgnoreCase)],
                addOnCards.GetValueOrDefault(code) ?? [],
                addOnOn.GetValueOrDefault(code),
                profiles.GetValueOrDefault(code) ?? [],
                board.MarkerCard(code)?.Id ?? (cards.TryGetValue(code, out var id) ? id : null));
        });
    }

    private static List<T> ListOf<T>(Dictionary<AirportCode, List<T>> lists, AirportCode code)
        => lists.TryGetValue(code, out var list) ? list : lists[code] = [];
}

/// <summary>A built-in aircraft with the type designators its configs name.</summary>
public sealed record BuiltInAircraft(BuiltInPart Part, IReadOnlyList<string> TypeDesignators);
