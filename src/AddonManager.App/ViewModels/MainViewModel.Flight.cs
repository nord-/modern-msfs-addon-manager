using System.Windows.Media;
using AddonManager.App.Session;
using AddonManager.Core.Flights;
using AddonManager.Infrastructure;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AddonManager.App.ViewModels;

/// <summary>The SimBrief flight (#45): getting it, what its panel opens, and turning on what it lacks.</summary>
public sealed partial class MainViewModel
{
    public const string SimAlreadyRunsText = "MSFS is already running.";

    public const string NoSimBriefNameText = "Add your Navigraph alias or Pilot ID under SimBrief in Settings.";

    /// <summary>The flight on the World Map, or <c>null</c>. It is never stored.</summary>
    [ObservableProperty]
    private FlightViewModel? flightPanel;

    /// <summary>The command is disabled while it runs, so there is one request at a time.</summary>
    [RelayCommand]
    private async Task GetFlight()
    {
        ClearNotice();
        if (session.State.SimBriefName is not { } name)
        {
            ShowNotice(NoSimBriefNameText);
            return;
        }

        var result = await getFlight(name);
        if (result.Flight is { } flight)
            ShowFlight(flight);
        else
            ShowNotice(result.Message!);
    }

    /// <summary>Also used by <c>tools/ui-hook</c>, which never calls SimBrief.</summary>
    public void ShowFlight(Flight flight)
    {
        // An answer during a scan is checked against the last board, and again when the new one comes.
        if (lastBoard is null)
            return;
        FlightPanel = new FlightViewModel(flight, lastBoard);
        LoadFlightImages();
    }

    /// <summary>Cards first, in one change, then the profiles; the first refusal stops.</summary>
    [RelayCommand]
    private async Task TurnOnFlight()
    {
        ClearNotice();
        if (FlightPanel is not { } panel)
            return;

        // Read before the first await: a new board replaces the check.
        var check = panel.Check;
        string? refused = null;
        if (check.CardsToTurnOn.Count > 0)
            refused = await session.SetCardsAsync([.. check.CardsToTurnOn.Select(id => new CardRef(id))], true);
        foreach (var path in check.ProfilesToTurnOn)
        {
            if (refused is not null)
                break;
            refused = await session.SetGsxProfileAsync(path, true);
        }

        Apply(session.Current);
        if (refused is not null)
            ShowNotice(refused);
    }

    /// <summary>Starts MSFS (#68), after a change under way has finished, so it never starts in the middle of one. The app stays open.</summary>
    [RelayCommand]
    private async Task StartSim()
    {
        ClearNotice();
        if (session.Paths is not { } paths)
            return;
        await session.ChangesDoneAsync();
        if (session.IsSimRunning)
        {
            ShowNotice(SimAlreadyRunsText);
            return;
        }

        try
        {
            services.OpenLink(paths.StartLink);
        }
        catch (Exception e)
        {
            ShowNotice($"MSFS could not be started: {e.Message}");
        }
    }

    [RelayCommand]
    private void CloseFlight() => FlightPanel = null;

    /// <summary>A row opens what a click on the airport's ring opens, else its card.</summary>
    [RelayCommand]
    private void OpenFlightRow(FlightRowViewModel? row)
    {
        if (row is null || lastBoard is null || CardDialog is not null || AirportDialog is not null)
            return;

        if (row.Airport is { } code && lastBoard.Rings.FirstOrDefault(r => r.Code == code) is { } ring)
            OpenRing(ring);
        else if (row.CardId is { } id && lastBoard.Find(id) is { } card)
            Open(CardRef.Of(card), lastBoard);
    }

    [RelayCommand]
    private void OpenFlightLink(string? link)
    {
        if (link is null)
            return;
        try
        {
            services.OpenLink(link);
        }
        catch (Exception)
        {
            // As in the card dialog: a link the browser cannot open must not close the app.
        }
    }

    private void LoadFlightImages()
    {
        foreach (var row in FlightPanel?.Rows ?? [])
        {
            if (row.ImagePath is { } path)
                _ = LoadFlightImageAsync(row, path);
        }
    }

    private async Task LoadFlightImageAsync(FlightRowViewModel row, string path)
    {
        ImageSource? result;
        try
        {
            result = await services.LoadImage(path).ConfigureAwait(false);
        }
        catch (Exception)
        {
            result = null;
        }

        post(() => row.Image = result);
    }
}
