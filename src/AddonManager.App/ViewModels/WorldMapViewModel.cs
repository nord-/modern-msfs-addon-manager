using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AddonManager.App.ViewModels;

/// <summary>
/// The World Map: the rings, the search and the click. The search is not a filter; it only lists matches and centres the map
/// (<see cref="CenterRequested"/>). <c>open</c> opens the dialog of a clicked ring.
/// </summary>
public sealed partial class WorldMapViewModel(Action<AirportRing> open) : ObservableObject
{
    [ObservableProperty]
    private IReadOnlyList<AirportRing> rings = [];

    [ObservableProperty]
    private string searchText = "";

    [ObservableProperty]
    private IReadOnlyList<AirportRing> matches = [];

    /// <summary>The highlighted row of the list.</summary>
    [ObservableProperty]
    private AirportRing? selectedMatch;

    [ObservableProperty]
    private bool matchesOpen;

    public event Action<AirportCode>? CenterRequested;

    /// <summary>Takes a new board's rings. The matches follow, but the map never moves.</summary>
    public void Update(IReadOnlyList<AirportRing> rings)
    {
        Rings = rings;
        FindMatches();
        MatchesOpen &= Matches.Count > 0;
    }

    /// <summary>A click in the page; a code that is not one of the current rings is ignored.</summary>
    public void Click(string code)
    {
        if (Rings.FirstOrDefault(r => r.Code.Value == code) is { } ring)
            open(ring);
    }

    public void Choose(AirportRing? ring)
    {
        if (ring is null)
            return;
        CenterRequested?.Invoke(ring.Code);
        MatchesOpen = false;
    }

    public void MoveSelection(int delta)
    {
        if (!MatchesOpen || Matches.Count == 0)
            return;
        var index = SelectedMatch is null ? -1 : Matches.ToList().IndexOf(SelectedMatch);
        SelectedMatch = Matches[Math.Clamp(index + delta, 0, Matches.Count - 1)];
    }

    /// <summary>Closes the list; <c>true</c> when it was open, so the view marks Esc handled.</summary>
    public bool CloseMatches()
    {
        var wasOpen = MatchesOpen;
        MatchesOpen = false;
        return wasOpen;
    }

    partial void OnSearchTextChanged(string value)
    {
        FindMatches();
        MatchesOpen = Matches.Count > 0;
        var text = value.Trim();
        if (Matches.Count == 1)
            Choose(Matches[0]);
        else if (Matches.FirstOrDefault(r => r.Code.Value.Equals(text, StringComparison.OrdinalIgnoreCase)) is { } exact)
            // The list stays open: the text may be on the way to a longer name ("BIAR", "Biarritz").
            CenterRequested?.Invoke(exact.Code);
    }

    private void FindMatches()
    {
        var text = SearchText.Trim();
        bool Has(string? value) => value?.Contains(text, StringComparison.OrdinalIgnoreCase) == true;
        Matches = text.Length == 0 ? [] : [.. Rings
            .Where(r => Has(r.Code.Value) || Has(r.Name))
            .OrderBy(r => r.Code.Value.StartsWith(text, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(r => r.Code.Value, StringComparer.Ordinal)];
        SelectedMatch = Matches.FirstOrDefault();
    }
}
