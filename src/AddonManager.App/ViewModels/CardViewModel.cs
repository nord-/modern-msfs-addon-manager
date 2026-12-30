using System.Windows.Media;
using AddonManager.App.Session;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AddonManager.App.ViewModels;

/// <summary>A pill on a wall card; <c>Kind</c> picks its colour: Tag, Marketplace, MarketplaceReplaced or the name of a <see cref="GsxMark"/>.</summary>
public sealed record Pill(string Text, string Kind, string? ToolTip = null);

/// <summary>One card on the wall. Refreshed in place by <see cref="Update"/> so the wall keeps its scroll position.</summary>
public sealed partial class CardViewModel : ObservableObject
{
    [ObservableProperty]
    private string? code;

    [ObservableProperty]
    private string name = "";

    /// <summary>The name as the card shows it after its code: without the code when the name starts with it, so "EPWA Chopin Airport" reads "Chopin Airport".</summary>
    [ObservableProperty]
    private string title = "";

    [ObservableProperty]
    private string? subtitle;

    /// <summary>Who made the scenery or aircraft and its version, each alone when the other is missing; null when neither is known.</summary>
    [ObservableProperty]
    private CreditLine? credit;

    /// <summary>The card has a built-in part, on its own or beside the user's Packages.</summary>
    [ObservableProperty]
    private bool isMarketplace;

    [ObservableProperty]
    private GsxMark? gsxPill;

    /// <summary>The tags, then MARKETPLACE, then GSX, which is always last (#50).</summary>
    [ObservableProperty]
    private IReadOnlyList<Pill> pills = [];

    [ObservableProperty]
    private bool hasDuplicates;

    /// <summary>Which Packages replace the same airport while on, a line for each airport; null without a conflict.</summary>
    [ObservableProperty]
    private string? conflict;

    /// <summary>Every Package of the card is gone: the card shows "Not found" and Remove instead of a switch.</summary>
    [ObservableProperty]
    private bool isNotFound;

    [ObservableProperty]
    private bool hasSwitch;

    [ObservableProperty]
    private bool switchOn;

    [ObservableProperty]
    private string? imagePath;

    /// <summary>Shown when <see cref="ImagePath"/> cannot be loaded.</summary>
    public string? AutomaticImagePath { get; private set; }

    [ObservableProperty]
    private CardTab tab;

    [ObservableProperty]
    private Category section;

    /// <summary>The thumbnail; set by the loader once <see cref="ImagePath"/> has been read.</summary>
    [ObservableProperty]
    private ImageSource? image;

    public CardViewModel(Card card, string? subtitle, bool showGsx, Func<CardViewModel, Task>? toggle = null, Func<CardViewModel, Task>? remove = null)
    {
        ToggleCommand = new AsyncRelayCommand(() => toggle is null ? Task.CompletedTask : toggle(this));
        RemoveCommand = new AsyncRelayCommand(() => remove is null ? Task.CompletedTask : remove(this));
        Key = card.Id;
        Update(card, subtitle, showGsx);
    }

    /// <summary>Hands the card to its owner to switch; does nothing without an owner.</summary>
    public IAsyncRelayCommand ToggleCommand { get; }

    /// <summary>Hands a Not found card to its owner to remove; does nothing without an owner.</summary>
    public IAsyncRelayCommand RemoveCommand { get; }

    /// <summary>Raises <see cref="SwitchOn"/> even when the value is unchanged, so a switch the user flipped snaps back.</summary>
    public void RefreshSwitch() => OnPropertyChanged(nameof(SwitchOn));

    /// <summary>What identifies the card across boards: its id.</summary>
    public long Key { get; }

    /// <summary>Names the card for the session, refreshed by <see cref="Update"/>.</summary>
    public CardRef Ref { get; private set; } = null!;

    /// <summary>False for the card of a built-in aircraft, which cannot be dragged or take a drop.</summary>
    public bool IsStored { get; private set; }

    /// <summary>UI Automation falls back to this for the card's name: the code and the title, as the card shows them.</summary>
    public override string ToString() => Code is null ? Name : $"{Code} {Title}";

    public void Update(Card card, string? subtitle, bool showGsx)
    {
        Ref = CardRef.Of(card);
        IsStored = card.IsStored;
        Code = card.TitleCode;
        Name = card.Name;
        Title = TitleOf(Code, card.Name);
        Subtitle = subtitle;
        var cardCredit = CardCredit.Of(card);
        Credit = CreditLine.Of(cardCredit.Creator, cardCredit.Version);
        IsMarketplace = card.BuiltIns.Count > 0;
        GsxPill = showGsx && card.Gsx != GsxMark.None ? card.Gsx : null;
        List<Pill> next = [.. card.Tags.Select(t => new Pill(t, "Tag"))];
        if (IsMarketplace)
            next.Add(card.ReplacesBuiltIn
                ? new Pill("MARKETPLACE", "MarketplaceReplaced", "An add-on that is on replaces the airport that comes with the sim.")
                : new Pill("MARKETPLACE", "Marketplace"));
        if (GsxPill is { } gsx)
            next.Add(new Pill("GSX", gsx.ToString()));
        // Unchanged pills are left alone, so a new board does not rebuild them on every card.
        if (!next.SequenceEqual(Pills))
            Pills = next;
        HasSwitch = CardSwitch.HasSwitchable(card);
        SwitchOn = CardSwitch.IsOn(card);
        HasDuplicates = card.HasDuplicates;
        Conflict = card.Conflicts.Count == 0 ? null : string.Join("\n", card.Conflicts.Select(c =>
            $"{c.Code} is replaced by {string.Join(" and ", c.Packages)}. Turn all but one off."));
        IsNotFound = card.Packages.Count > 0 && card.Packages.All(p => p.Presence == Presence.NotFound);
        ImagePath = card.ImagePath;
        AutomaticImagePath = card.AutomaticImagePath;
        Tab = card.Tab;
        Section = card.Section;
    }

    /// <summary>The name without a leading code and the separators after it; the whole name when the code is only the start of a longer word or nothing would be left.</summary>
    public static string TitleOf(string? code, string name)
    {
        if (code is null || !name.StartsWith(code, StringComparison.OrdinalIgnoreCase)
            || (name.Length > code.Length && char.IsLetterOrDigit(name[code.Length])))
            return name;
        var rest = name[code.Length..].TrimStart(' ', '-', '–', '_', ':', ',');
        return rest.Length > 0 ? rest : name;
    }
}
