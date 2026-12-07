using System.Windows.Media;
using AddonManager.App.Session;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AddonManager.App.ViewModels;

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

    /// <summary>Who made the scenery or aircraft; null when unknown.</summary>
    [ObservableProperty]
    private string? creator;

    /// <summary>The dimmed line: version, package count, type designators or codes, joined with a dot; null when none applies.</summary>
    [ObservableProperty]
    private string? details;

    /// <summary>Only built-in parts and GSX profiles: the scenery is not installed.</summary>
    [ObservableProperty]
    private bool isMarketplace;

    [ObservableProperty]
    private GsxMark? gsxPill;

    [ObservableProperty]
    private bool hasSwitch;

    [ObservableProperty]
    private bool switchOn;

    [ObservableProperty]
    private IReadOnlyList<string> warnings = [];

    /// <summary>What the card shows of its warnings: the one warning, or a count; the full list is the tooltip. Keeps the code and name in view.</summary>
    [ObservableProperty]
    private string warningsSummary = "";

    [ObservableProperty]
    private CardState light;

    [ObservableProperty]
    private string? imagePath;

    [ObservableProperty]
    private CardTab tab;

    [ObservableProperty]
    private Category section;

    /// <summary>The thumbnail; set by the loader once <see cref="ImagePath"/> has been read.</summary>
    [ObservableProperty]
    private ImageSource? image;

    public CardViewModel(Card card, string? subtitle, bool showGsx, Func<CardViewModel, Task>? toggle = null)
    {
        ToggleCommand = new AsyncRelayCommand(() => toggle is null ? Task.CompletedTask : toggle(this));
        Key = KeyOf(card);
        Update(card, subtitle, showGsx);
    }

    /// <summary>Hands the card to its owner to switch; does nothing without an owner.</summary>
    public IAsyncRelayCommand ToggleCommand { get; }

    /// <summary>Raises <see cref="SwitchOn"/> even when the value is unchanged, so a switch the user flipped snaps back.</summary>
    public void RefreshSwitch() => OnPropertyChanged(nameof(SwitchOn));

    /// <summary>What identifies the card across boards: its id, or its Package for a provisional card.</summary>
    public string Key { get; }

    /// <summary>Names the card for the session, refreshed by <see cref="Update"/>.</summary>
    public CardRef Ref { get; private set; } = null!;

    /// <summary>Only a stored card can be dragged or take a drop; a provisional card has no id to merge or move.</summary>
    public bool CanDrag => Ref.Id is not null;

    /// <summary>UI Automation falls back to this for the card's name: the code and the title, as the card shows them.</summary>
    public override string ToString() => Code is null ? Name : $"{Code} {Title}";

    public static string KeyOf(Card card)
        => card.Id is { } id ? $"#{id}" : $"P:{card.ProvisionalPackage?.Kind}:{card.ProvisionalPackage?.Name.Value.ToUpperInvariant()}";

    public void Update(Card card, string? subtitle, bool showGsx)
    {
        Ref = CardRef.Of(card);
        Code = card.Several ? "(several)" : card.Codes.Count == 1 ? card.Codes[0].Value : null;
        Name = card.Name;
        Title = TitleOf(Code, card.Name);
        Subtitle = subtitle;
        var credit = CardCredit.Of(card);
        Creator = credit.Creator;
        Details = DetailsOf(card, credit);
        IsMarketplace = card.BuiltIns.Count > 0 && card.Packages.All(p => p.Kind == PackageKind.GsxProfile);
        GsxPill = showGsx && card.Gsx != GsxMark.None ? card.Gsx : null;
        HasSwitch = CardSwitch.HasSwitchable(card);
        SwitchOn = CardSwitch.IsOn(card);
        Warnings = Same(Warnings, [.. card.Warnings.Select(CardText.Warning)]);
        WarningsSummary = Warnings.Count switch { 0 => "", 1 => Warnings[0], var n => $"{n} warnings" };
        Light = card.State;
        ImagePath = card.ImagePath;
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

    private static string? DetailsOf(Card card, CardCredit credit)
    {
        var parts = new List<string>();
        if (CardText.Version(credit.Version) is { } version)
            parts.Add(version);
        var packages = card.Packages.Count(p => p.Kind != PackageKind.GsxProfile);
        if (packages > 1)
            parts.Add(CardText.PackageCount(packages));
        if (card.Section == Category.Aircraft && card.TypeDesignators.Count > 0)
            parts.Add(string.Join(", ", card.TypeDesignators));
        if (card.Several)
            parts.Add(string.Join(", ", card.Codes.Select(c => c.Value)));
        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }

    /// <summary>Keeps the old list when the new one has the same items, so an unchanged card raises no change.</summary>
    private static IReadOnlyList<string> Same(IReadOnlyList<string> old, IReadOnlyList<string> next) => old.SequenceEqual(next) ? old : next;
}
