using AddonManager.Core.Cards;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AddonManager.App.ViewModels;

/// <summary>The dialog's Tags column (#50): the card's tags with a remove button each, and a box that suggests the tags other cards have.</summary>
public sealed partial class CardDialogViewModel
{
    private const int MaxTagSuggestions = 10;

    private IReadOnlyList<string> otherTags = [];

    /// <summary>The tag box; two-way, on every keystroke. Each change recomputes <see cref="TagSuggestions"/>.</summary>
    [ObservableProperty]
    private string tagText = "";

    [ObservableProperty]
    private IReadOnlyList<string> tagSuggestions = [];

    /// <summary>The highlighted suggestion. None at first, unlike the ICAO codes: a new tag may be the start of one that exists.</summary>
    [ObservableProperty]
    private string? selectedTagSuggestion;

    [ObservableProperty]
    private bool tagSuggestionsOpen;

    public IReadOnlyList<string> Tags => card.Tags;

    /// <summary>Adds the highlighted suggestion, else the typed text.</summary>
    public IAsyncRelayCommand AddTagCommand { get; }

    /// <summary>Adds a clicked suggestion.</summary>
    public IAsyncRelayCommand<string> PickTagCommand { get; }

    public IAsyncRelayCommand<string> RemoveTagCommand { get; }

    /// <summary>Moves the highlight by <paramref name="delta"/> within the open list, never past either end.</summary>
    public void MoveTagSelection(int delta)
    {
        if (!TagSuggestionsOpen)
            return;
        var index = SelectedTagSuggestion is null ? -1 : TagSuggestions.ToList().IndexOf(SelectedTagSuggestion);
        SelectedTagSuggestion = TagSuggestions[Math.Clamp(index + delta, 0, TagSuggestions.Count - 1)];
    }

    /// <summary>The box lost focus: closes the list but keeps the highlight, so that the Add button still adds it.</summary>
    public void HideTagSuggestions() => TagSuggestionsOpen = false;

    /// <summary>Closes the list and drops the highlight; <c>true</c> when it was open, so the view marks Esc handled.</summary>
    public bool CloseTagSuggestions()
    {
        var wasOpen = TagSuggestionsOpen;
        TagSuggestionsOpen = false;
        SelectedTagSuggestion = null;
        return wasOpen;
    }

    partial void OnTagTextChanged(string value)
    {
        var term = value.Trim();
        TagSuggestions = term.Length == 0 ? [] : [.. otherTags
            .Where(t => t.Contains(term, StringComparison.OrdinalIgnoreCase))
            .OrderBy(t => t.StartsWith(term, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .Take(MaxTagSuggestions)];
        SelectedTagSuggestion = null;
        TagSuggestionsOpen = TagSuggestions.Count > 0;
    }

    private void RefreshTags(Board board)
    {
        otherTags = [.. board.Cards.SelectMany(c => c.Tags).Distinct(StringComparer.OrdinalIgnoreCase)
            .Except(card.Tags, StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];
        OnPropertyChanged(nameof(Tags));
    }

    private async Task AddTagAsync(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
            return;
        string? refused = null;
        await SendAsync(async () => refused = await session.AddTagAsync(cardRef, tag));
        // A refused text is kept, to try again.
        if (refused is null)
            TagText = "";
    }
}
