using System.Globalization;
using System.Windows.Media;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Flights;
using AddonManager.Core.Gsx;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AddonManager.App.ViewModels;

public enum FlightTone { Good, Neutral, Missing }

/// <summary>A row of the flight panel: an airport or the aircraft. Made anew for every board.</summary>
public sealed partial class FlightRowViewModel : ObservableObject
{
    public required string Code { get; init; }

    public required string Name { get; init; }

    public required string Role { get; init; }

    public required string Status { get; init; }

    public required FlightTone StatusTone { get; init; }

    /// <summary>Null for the aircraft and when GSX is hidden.</summary>
    public string? Gsx { get; init; }

    public FlightTone GsxTone { get; init; }

    /// <summary>Only with "No scenery".</summary>
    public string? ScenerySearch { get; init; }

    /// <summary>Only with "No GSX profile".</summary>
    public string? GsxSearch { get; init; }

    /// <summary>Null for the aircraft.</summary>
    public AirportCode? Airport { get; init; }

    public long? CardId { get; init; }

    public string? ImagePath { get; init; }

    /// <summary>Shown when <see cref="ImagePath"/> cannot be loaded.</summary>
    public string? AutomaticImagePath { get; init; }

    [ObservableProperty]
    private ImageSource? image;
}

/// <summary>The texts and rows of the flight panel (SimBrief design sections 4 and 5), for the latest board.</summary>
public sealed partial class FlightViewModel : ObservableObject
{
    [ObservableProperty]
    private IReadOnlyList<FlightRowViewModel> rows = [];

    /// <summary>Null when there is nothing to turn on.</summary>
    [ObservableProperty]
    private string? turnOnText;

    public FlightViewModel(Flight flight, Board board)
    {
        Flight = flight;
        Route = $"{flight.Departure.Code.Value} → {flight.Arrival.Code.Value}";
        Distance = flight.DistanceNm is { } nm ? string.Create(CultureInfo.InvariantCulture, $"{nm} nm direct") : null;
        var made = flight.MadeAt is { } at ? "made " + at.ToLocalTime().ToString("d MMM HH:mm", CultureInfo.InvariantCulture) : null;
        Plan = string.Join(" · ", new[] { flight.TypeCode, made }.OfType<string>()) is { Length: > 0 } plan ? plan : null;
        BriefingLink = flight.BriefingId is { } id ? $"https://dispatch.simbrief.com/briefing/{id}" : null;
        Update(board);
    }

    public Flight Flight { get; }

    /// <summary>The check against the latest board.</summary>
    public FlightCheck Check { get; private set; } = null!;

    public string Route { get; }

    public string? Distance { get; }

    public string? Plan { get; }

    public string? BriefingLink { get; }

    public void Update(Board board)
    {
        Check = FlightCheck.Of(board, Flight);
        List<FlightRowViewModel> next = [.. Check.Airports.Select(a => Airport(board, a, Check.Airports.Count == 1
            ? "Departure and arrival"
            : a.Airport == Flight.Departure ? "Departure" : "Arrival"))];
        if (Check.Aircraft is { } aircraft)
            next.Add(Aircraft(board, aircraft));
        Rows = next;

        var count = Check.CardsToTurnOn.Count + Check.ProfilesToTurnOn.Count;
        TurnOnText = count == 0 ? null : count == 1 ? "Turn on 1 add-on" : $"Turn on {count} add-ons";
    }

    private static FlightRowViewModel Airport(Board board, AirportCheck check, string role)
    {
        var code = check.Airport.Code;
        var (status, tone) = check.Scenery switch
        {
            SceneryStatus.On => ("On", FlightTone.Good),
            SceneryStatus.Off => ("Off", FlightTone.Neutral),
            SceneryStatus.MarketplaceAddOnOff => ("Marketplace, add-on is off", FlightTone.Neutral),
            SceneryStatus.Marketplace => ("Marketplace", FlightTone.Neutral),
            _ => ("No scenery", FlightTone.Missing),
        };
        var (gsx, gsxTone) = check.Gsx switch
        {
            FlightGsx.On => ("GSX", FlightTone.Good),
            FlightGsx.Off => ("GSX is off", FlightTone.Neutral),
            FlightGsx.Missing => ("No GSX profile", FlightTone.Missing),
            _ => ((string?)null, FlightTone.Neutral),
        };
        var card = check.CardId is { } id ? board.Find(id) : null;
        return new FlightRowViewModel
        {
            Code = code.Value,
            Name = CardViewModel.TitleOf(code.Value, check.Name ?? ""),
            Role = role,
            Status = status,
            StatusTone = tone,
            Gsx = gsx,
            GsxTone = gsxTone,
            ScenerySearch = check.Scenery == SceneryStatus.None ? $"https://flightsim.to/airports?q={code.Value.ToLowerInvariant()}" : null,
            GsxSearch = check.Gsx == FlightGsx.Missing ? GsxStatus.SearchLink(code) : null,
            Airport = code,
            CardId = check.CardId,
            ImagePath = card?.ImagePath,
            AutomaticImagePath = card?.AutomaticImagePath,
        };
    }

    private FlightRowViewModel Aircraft(Board board, AircraftCheck check)
    {
        var card = check.CardId is { } id ? board.Find(id) : null;
        var (status, tone) = check.Status switch
        {
            AircraftStatus.Found => ("Found", FlightTone.Good),
            AircraftStatus.Off => (check.OffCards > 1 ? $"Off ({check.OffCards})" : "Off", FlightTone.Neutral),
            _ => ($"No aircraft with type code {check.TypeCode}", FlightTone.Missing),
        };
        return new FlightRowViewModel
        {
            Code = check.TypeCode,
            Name = CardViewModel.TitleOf(check.TypeCode, card?.Name ?? check.BuiltIn?.DisplayName ?? Flight.AircraftName ?? ""),
            Role = "Aircraft",
            Status = status,
            StatusTone = tone,
            CardId = check.CardId,
            ImagePath = card?.ImagePath,
            AutomaticImagePath = card?.AutomaticImagePath,
        };
    }
}
