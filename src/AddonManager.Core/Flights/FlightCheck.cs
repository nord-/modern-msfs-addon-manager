using AddonManager.Core.Cards;
using AddonManager.Core.Content;

namespace AddonManager.Core.Flights;

public enum SceneryStatus { On, Off, MarketplaceAddOnOff, Marketplace, None }

public enum FlightGsx { Hidden, On, Off, Missing }

public enum AircraftStatus { Found, Off, None }

public sealed record AirportCheck(FlightAirport Airport, string? Name, SceneryStatus Scenery, FlightGsx Gsx, long? CardId);

public sealed record AircraftCheck(string TypeCode, AircraftStatus Status, int OffCards, long? CardId, BuiltInPart? BuiltIn);

/// <summary>
/// What a flight has and lacks on this machine (SimBrief design section 5). Only an obvious choice is turned on:
/// the one card, or the one profile; nothing is ever turned off.
/// </summary>
public sealed record FlightCheck(
    IReadOnlyList<AirportCheck> Airports,
    AircraftCheck? Aircraft,
    IReadOnlyList<long> CardsToTurnOn,
    IReadOnlyList<string> ProfilesToTurnOn)
{
    public static FlightCheck Of(Board board, Flight flight)
    {
        var cards = new List<long>();
        var profiles = new List<string>();
        var ends = flight.Departure.Code == flight.Arrival.Code ? [flight.Departure] : new[] { flight.Departure, flight.Arrival };
        var airports = ends.Select(end => Airport(board, end, cards, profiles)).ToList();
        var aircraft = flight.TypeCode is { } type ? AircraftOf(board, type, cards) : null;
        return new FlightCheck(airports, aircraft, [.. cards.Distinct()], profiles);
    }

    private static AirportCheck Airport(Board board, FlightAirport end, List<long> cards, List<string> profiles)
    {
        var facts = board.Airports.GetValueOrDefault(end.Code);
        var addOnCards = facts?.AddOnCards ?? [];
        var marketplace = facts?.Marketplace.Count > 0;
        var scenery = facts?.AddOnOn == true ? SceneryStatus.On
            : addOnCards.Count > 0 ? (marketplace ? SceneryStatus.MarketplaceAddOnOff : SceneryStatus.Off)
            : marketplace ? SceneryStatus.Marketplace
            : SceneryStatus.None;
        if (scenery == SceneryStatus.Off && addOnCards.Count == 1)
            cards.Add(addOnCards[0]);

        var found = facts?.Profiles ?? [];
        var gsx = !board.KnowsGsx || !board.ShowsGsx ? FlightGsx.Hidden
            : found.Count == 0 ? FlightGsx.Missing
            : found.All(p => p.Off) ? FlightGsx.Off
            : FlightGsx.On;
        if (gsx == FlightGsx.Off && found.Count == 1)
            profiles.Add(found[0].Path);

        // The sim's generic data names an airport by its code, which SimBrief's name beats.
        var appName = facts?.Name is { } name && !name.Equals(end.Code.Value, StringComparison.OrdinalIgnoreCase) ? name : null;
        var card = facts?.CardId is { } id ? board.Find(id) : null;
        return new AirportCheck(end, card?.Name ?? appName ?? end.Name, scenery, gsx, facts?.CardId);
    }

    private static AircraftCheck AircraftOf(Board board, string type, List<long> turnOn)
    {
        bool IsType(string designator) => designator.Equals(type, StringComparison.OrdinalIgnoreCase);

        // Per Package, not per card: a merged card can hold another type, and a livery is no aircraft of its own.
        var matches = board.Cards
            .Select(card => (card.Id, Packages: card.Packages
                .Where(p => p.CanSwitch && p.Aircraft?.Kind == AircraftPlaceKind.Container && p.TypeDesignators.Any(IsType))
                .ToList()))
            .Where(m => m.Packages.Count > 0)
            .ToList();
        var on = matches.FirstOrDefault(m => m.Packages.Any(p => p.On));
        if (on.Packages is not null)
            return new AircraftCheck(type, AircraftStatus.Found, 0, on.Id, null);

        if (board.BuiltInAircraft.FirstOrDefault(a => a.TypeDesignators.Any(IsType)) is { } builtIn)
        {
            // Its own card, or the livery card that shows it; none for a Package without a card of its own.
            var card = board.Cards.FirstOrDefault(c => c.Section == Category.Aircraft && c.BuiltIns.Any(p => p.Name == builtIn.Part.Name));
            return new AircraftCheck(type, AircraftStatus.Found, 0, card?.Id, builtIn.Part);
        }

        if (matches.Count == 0)
            return new AircraftCheck(type, AircraftStatus.None, 0, null, null);

        if (matches.Count == 1)
            turnOn.Add(matches[0].Id);
        return new AircraftCheck(type, AircraftStatus.Off, matches.Count, matches[0].Id, null);
    }
}
