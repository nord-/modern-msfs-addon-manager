using System.Collections.ObjectModel;
using System.Windows.Media;
using AddonManager.App.Session;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Linking;
using AddonManager.Core.Packages;
using AddonManager.Infrastructure;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AddonManager.App.ViewModels;

/// <summary>The left menu. Not called <c>MenuItem</c>, which clashes with the WPF and WPF-UI control of that name.</summary>
public enum MenuSection { Scenery, Aircraft, Other, WorldMap, Settings }

/// <summary>
/// The window: which screen shows, the menu, the tabs, the wall and the banner. It only shows what the session publishes; every
/// update reads <c>session.Current</c> on the UI thread, so views raised out of order still end on the newest.
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    public const string RetryHintText = "Press F5 to try again.";

    private readonly IAppSession session;
    private readonly Action<Action> post;
    private readonly DialogServices services;
    private readonly Func<string, Task<SimBriefResult>> getFlight;
    private readonly Dictionary<MenuSection, CardTab> rememberedTabs = [];
    private Dictionary<Category, IReadOnlyList<string>>? filters;
    private Task savingFilters = Task.CompletedTask;
    private IReadOnlyList<Card> shownCards = [];
    private Board? lastBoard;
    private IReadOnlyList<string> sessionLines = [];
    private string? notice;
    private int queued;
    private bool applying;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowWall), nameof(ShowMap), nameof(ShowSettings), nameof(PageTitle))]
    private MenuSection selectedMenu = MenuSection.Scenery;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBuiltInFilter))]
    private TabViewModel? selectedTab;

    /// <summary>Whether the Airports tab also shows the built-in airports without an add-on or GSX profile (#76); saved, off at first.</summary>
    [ObservableProperty]
    private bool showBuiltIn;

    [ObservableProperty]
    private IReadOnlyList<string> bannerLines = [];

    /// <summary>Filters the cards of the current tab by code, tag, name and creator; kept when the tab or section changes.</summary>
    [ObservableProperty]
    private string searchText = "";

    /// <summary>The saved filters of the current section (#66); a card shows when it answers all of them and the search text.</summary>
    [ObservableProperty]
    private IReadOnlyList<string> shownFilters = [];

    /// <summary>The app is looking for changes: the refresh button is a spinner.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RescanCommand))]
    private bool isScanning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowWall), nameof(ShowMap), nameof(ShowScanning), nameof(ShowFirstRun), nameof(ShowError), nameof(ShowMenu), nameof(ShowSettings), nameof(ShowRetryHint), nameof(ShowDeleteFile))]
    [NotifyCanExecuteChangedFor(nameof(RescanCommand))]
    private SessionPhase phase = SessionPhase.Starting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowRetryHint))]
    [NotifyCanExecuteChangedFor(nameof(RescanCommand))]
    private bool canRetry;

    [ObservableProperty]
    private string? errorText;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowDeleteFile))]
    private string? damagedFile;

    /// <summary>The open card dialog, or <c>null</c>.</summary>
    [ObservableProperty]
    private CardDialogViewModel? cardDialog;

    public MainViewModel(IAppSession session, Action<Action> post, DialogServices services, Func<string, Task<SimBriefResult>> getFlight)
    {
        this.getFlight = getFlight;
        this.session = session;
        this.post = post;
        this.services = services;
        Map = new WorldMapViewModel(OpenRing);
        session.Changed += OnSessionChanged;
        Apply(session.Current);
    }

    public WorldMapViewModel Map { get; }

    public ObservableCollection<TabViewModel> Tabs { get; } = [];

    public ObservableCollection<CardViewModel> Cards { get; } = [];

    public string RetryHint => RetryHintText;

    public string PageTitle => SelectedMenu == MenuSection.WorldMap ? "World Map" : SelectedMenu.ToString();

    public bool ShowWall => Phase == SessionPhase.Ready && CategoryOf(SelectedMenu) is not null;

    public bool HasBuiltInFilter => SelectedTab?.Tab == CardTab.Airports;

    public bool ShowMap => Phase == SessionPhase.Ready && SelectedMenu == MenuSection.WorldMap;

    public bool ShowSettings => Phase == SessionPhase.Ready && SelectedMenu == MenuSection.Settings;

    public bool ShowScanning => Phase is SessionPhase.Starting or SessionPhase.Scanning;

    public bool ShowFirstRun => Phase is SessionPhase.FirstRun or SessionPhase.NeedsPackagesRoot;

    public bool ShowError => Phase == SessionPhase.Failed;

    /// <summary>The overlays cover the content area outside Ready, so the menu (and Settings) is only there in Ready.</summary>
    public bool ShowMenu => Phase == SessionPhase.Ready;

    public bool ShowRetryHint => Phase == SessionPhase.Failed && CanRetry;

    public bool ShowDeleteFile => Phase == SessionPhase.Failed && DamagedFile is not null;

    private bool CanRescan => !IsScanning && (Phase == SessionPhase.Ready || (Phase == SessionPhase.Failed && CanRetry));

    [RelayCommand]
    private void OpenCard(CardViewModel? card)
    {
        // A card opens only on the current board.
        if (card is null || lastBoard is null || card.Ref.In(lastBoard) is null)
            return;
        Open(card.Ref, lastBoard);
    }

    /// <summary>The path of a dialog row: opens the folder in Explorer (#72).</summary>
    [RelayCommand]
    private void OpenFolder(string path)
    {
        ClearNotice();
        if (!Directory.Exists(path))
        {
            ShowNotice($"{path} is gone. Press F5 to rescan.");
            return;
        }

        try
        {
            // The trailing separator names the folder, never a program beside it such as "name.exe".
            services.OpenLink(Path.TrimEndingDirectorySeparator(path) + Path.DirectorySeparatorChar);
        }
        catch (Exception)
        {
            ShowNotice($"{path} could not be opened.");
        }
    }

    private void Open(CardRef card, Board board)
    {
        CardDialog = new CardDialogViewModel(session, board, card, services, ShowNotice, ClearNotice);
        _ = CardDialog.RefreshOpenedAsync();
    }

    /// <summary>A click on the World Map: the ring's card, also one the wall does not show.</summary>
    private void OpenRing(AirportRing ring)
    {
        // One dialog at a time: the clicked ring keeps the keyboard focus behind the scrim.
        if (CardDialog is not null)
            return;

        if (ring.CardId is { } id && lastBoard?.Find(id) is { } card)
            Open(CardRef.Of(card), lastBoard);
    }

    /// <summary>✕ and a click outside: saves the name first, then closes. A refused save still closes and goes to the banner.</summary>
    [RelayCommand]
    private async Task CloseCard()
    {
        if (CardDialog is not { } dialog)
            return;
        var refused = await dialog.CommitNameAsync();
        dialog.Detach();
        // Esc or another card may have replaced the dialog while the name was saved.
        if (ReferenceEquals(CardDialog, dialog))
            CardDialog = null;
        if (refused is not null)
            ShowNotice(refused);
    }

    /// <summary>Esc: drops the name not yet saved and closes.</summary>
    [RelayCommand]
    private void DiscardCard()
    {
        if (CardDialog is not { } dialog)
            return;
        dialog.DiscardName();
        dialog.Detach();
        CardDialog = null;
    }

    /// <summary>The switch of a wall card: sends the click, shows a refusal as the notice, and always snaps the switch to the board.</summary>
    public async Task ToggleCardAsync(CardViewModel card)
    {
        ClearNotice();
        if (lastBoard is null || card.Ref.In(lastBoard) is null)
        {
            card.RefreshSwitch();
            return;
        }

        var refused = await session.SwitchCardAsync(card.Ref);
        // The board this change published may still be queued behind this continuation; snapping to the old one makes the switch flicker.
        Apply(session.Current);
        if (refused is not null)
            ShowNotice(refused);
        card.RefreshSwitch();
    }

    private bool CanEnableAll => shownCards.Any(c => CardSwitch.Changes(c, true));

    private bool CanDisableAll => shownCards.Any(c => CardSwitch.Changes(c, false));

    [RelayCommand(CanExecute = nameof(CanEnableAll))]
    private Task EnableAll() => SetShownAsync(true);

    [RelayCommand(CanExecute = nameof(CanDisableAll))]
    private Task DisableAll() => SetShownAsync(false);

    /// <summary>Turns the cards the wall shows now, after the filters, on or off in one change (#67), after a Yes.</summary>
    private async Task SetShownAsync(bool on)
    {
        ClearNotice();
        // Before the question, so nobody answers one that is then refused.
        if (session.IsSimRunning)
        {
            ShowNotice(SimRunningException.Text);
            return;
        }

        CardRef[] cards = [.. shownCards.Where(c => CardSwitch.Changes(c, on)).Select(CardRef.Of)];
        var verb = on ? "Enable" : "Disable";
        if (!await services.Confirm($"{verb} all", $"{verb} {cards.Length} {(cards.Length == 1 ? "add-on" : "add-ons")}?", true))
            return;

        var refused = await session.SetCardsAsync(cards, on);
        Apply(session.Current);
        if (refused is not null)
            ShowNotice(refused);
    }

    /// <summary>The Remove of a Not found wall card: removes its Packages one by one, stopping at the first refusal.</summary>
    public async Task RemoveCardAsync(CardViewModel card)
    {
        ClearNotice();
        if (lastBoard is null || card.Ref.In(lastBoard) is not { } found)
            return;

        foreach (var package in found.Packages)
        {
            var refused = await session.RemoveAsync(card.Ref, new PackageKey(package.Kind, package.Name));
            Apply(session.Current);
            if (refused is not null)
            {
                ShowNotice(refused);
                return;
            }
        }
    }

    /// <summary>
    /// Shows a refused user change as the last banner line, until the next user change starts or a new board is shown. Applies
    /// <c>session.Current</c> first, so it can rebuild the wall and update or close the open card dialog.
    /// </summary>
    public void ShowNotice(string message)
    {
        // The refused change may have published a board whose queued update would clear the notice; showing it now makes that update a no-op.
        Apply(session.Current);
        notice = message;
        UpdateBanner();
    }

    public void ClearNotice()
    {
        notice = null;
        UpdateBanner();
    }

    private void UpdateBanner() => BannerLines = notice is null ? sessionLines : [.. sessionLines, notice];

    /// <summary>A stored card can be dropped on any other card, also a built-in aircraft's; the wall shows only one section, so both are in it.</summary>
    public bool CanDropOnCard(CardViewModel dragged, CardViewModel target)
        => dragged.IsStored && dragged.Ref.Id != target.Ref.Id;

    /// <summary>Scenery, Aircraft and Other take a drop of a stored card from another section; Settings never does.</summary>
    public bool CanDropOnSection(CardViewModel dragged, MenuSection section)
        => dragged.IsStored && CategoryOf(section) is { } category && category != dragged.Section;

    /// <summary>Merges the dragged card into the target after a confirmation.</summary>
    public Task DropOnCardAsync(CardViewModel dragged, CardViewModel target)
        => DropAsync(
            CanDropOnCard(dragged, target),
            ("Merge", $"Merge {dragged.Name} into {target.Name}?"),
            () => session.MergeAsync(dragged.Ref, target.Ref));

    /// <summary>Moves the card to another section without asking (Rickard, 2026-11-15); the wall stays where it is.</summary>
    public Task DropOnSectionAsync(CardViewModel dragged, MenuSection section)
        => DropAsync(CanDropOnSection(dragged, section), null, () => session.MoveToSectionAsync(dragged.Ref, CategoryOf(section)!.Value));

    /// <summary>Clears the notice, then sends the change when the drop is valid and any confirmation says Yes; a refusal goes to the banner.</summary>
    private async Task DropAsync(bool valid, (string Caption, string Text)? confirm, Func<Task<string?>> change)
    {
        ClearNotice();
        if (!valid || (confirm is { } c && !await services.Confirm(c.Caption, c.Text, false)))
            return;
        if (await change() is { } refused)
            ShowNotice(refused);
    }

    /// <summary>Files dropped on the window: GSX profiles are added, anything else is refused in the banner (#49).</summary>
    public async Task DropFilesAsync(IReadOnlyList<string> files)
    {
        ClearNotice();
        if (await session.ImportGsxAsync(files) is { } message)
            ShowNotice(message);
    }

    /// <summary>Gives up a damaged user data file, after a Yes that names it.</summary>
    [RelayCommand]
    private async Task DeleteFile()
    {
        if (DamagedFile is { } file && await services.Confirm("Delete the app's database?",
                $"{file} will be deleted. Your Libraries and everything you changed on cards are lost. Your add-ons, picture files and the links in Community are not touched.",
                true))
        {
            await session.DeleteDamagedFileAsync();
        }
    }

    [RelayCommand(CanExecute = nameof(CanRescan))]
    private Task Rescan() => session.RescanAsync(full: true);

    /// <summary>Enter in the search box: the text becomes a filter of the section, and the box is emptied.</summary>
    [RelayCommand]
    private Task AddFilter()
    {
        var term = SearchText.Trim();
        var known = term.Length == 0 || ShownFilters.Contains(term, StringComparer.OrdinalIgnoreCase);
        var saved = known ? Task.CompletedTask : SetFiltersAsync([.. ShownFilters, term]);
        SearchText = "";
        return saved;
    }

    [RelayCommand]
    private Task RemoveFilter(string filter) => SetFiltersAsync([.. ShownFilters.Where(f => f != filter)]);

    /// <summary>The wall follows at once. A filter that could not be saved still applies until the app is closed.</summary>
    private Task SetFiltersAsync(IReadOnlyList<string> next)
    {
        if (filters is null || CategoryOf(SelectedMenu) is not { } section)
            return Task.CompletedTask;
        ClearNotice();
        filters[section] = next;
        RebuildCards();
        return savingFilters = SaveAfterAsync(savingFilters, () => session.SetFiltersAsync(section, next));
    }

    /// <summary>One save at a time, in the order they were asked for.</summary>
    private async Task SaveAfterAsync(Task previous, Func<Task<string?>> save)
    {
        await previous;
        if (await save() is { } refused)
            ShowNotice(refused);
    }

    /// <summary>The "Show built-in" switch. As with the filters, the wall follows at once, also when the choice could not be saved.</summary>
    [RelayCommand]
    private Task ToggleBuiltIn()
    {
        ClearNotice();
        var show = ShowBuiltIn = !ShowBuiltIn;
        ApplySelection();
        return savingFilters = SaveAfterAsync(savingFilters, () => session.ShowBuiltInAirportsAsync(show));
    }

    /// <summary>The cards of a tab, without the built-in airports while they are hidden. Built-in aircraft always show.</summary>
    private IEnumerable<Card> CardsOn(Category section, CardTab tab)
        => lastBoard?.On(section, tab).Where(c => ShowBuiltIn || c.IsStored || section != Category.Scenery) ?? [];

    partial void OnSearchTextChanged(string value) => RebuildCards();

    partial void OnSelectedMenuChanged(MenuSection value)
    {
        if (!applying)
            ApplySelection();
    }

    partial void OnSelectedTabChanged(TabViewModel? value)
    {
        if (applying || value is null)
            return;
        rememberedTabs[SelectedMenu] = value.Tab;
        foreach (var tab in Tabs)
            tab.IsSelected = ReferenceEquals(tab, value);
        RebuildCards();
    }

    /// <summary>May run on any thread and out of order: it only asks for one update, which reads <c>Current</c> later.</summary>
    private void OnSessionChanged(SessionView _)
    {
        if (Interlocked.Exchange(ref queued, 1) == 0)
            post(Update);
    }

    private void Update()
    {
        // Cleared before Current is read, so an event raised while this update runs posts another one.
        Interlocked.Exchange(ref queued, 0);
        Apply(session.Current);
    }

    private void Apply(SessionView view)
    {
        var board = view.Board;
        var boardChanged = board is not null && !ReferenceEquals(board, lastBoard);
        if (boardChanged)
        {
            lastBoard = board;
            if (filters is null)
            {
                filters = new(session.State.Filters);
                ShowBuiltIn = session.State.ShowBuiltInAirports;
            }

            notice = null;
            Map.Update(board!.Rings);
            FlightPanel?.Update(board);
            LoadFlightImages();
        }

        IsScanning = view.IsScanning;
        CanRetry = view.CanRetry;
        DamagedFile = view.DamagedFile;
        ErrorText = view.Phase == SessionPhase.Ready ? null : view.Error;
        sessionLines = BannerText.Lines(view.Progress, view.Error);
        UpdateBanner();
        Phase = view.Phase;
        if (CardDialog is { } dialog && (view.Phase != SessionPhase.Ready || (boardChanged && !dialog.Update(lastBoard!))))
        {
            // The wall is gone, or the card is: the unsaved name is dropped, so the unloading name box must not send it.
            dialog.Detach();
            CardDialog = null;
        }

        if (boardChanged)
            ApplySelection();
    }

    private static Category? CategoryOf(MenuSection menu) => menu switch
    {
        MenuSection.Scenery => Category.Scenery,
        MenuSection.Aircraft => Category.Aircraft,
        MenuSection.Other => Category.Other,
        _ => null,
    };

    private static string TabName(CardTab tab) => tab switch
    {
        CardTab.Landscapes => "Landscapes / Other",
        // Only Aircraft shows this tab; the name keeps it apart from the menu section Other (#78).
        CardTab.Other => "Instruments / Other",
        _ => tab.ToString(),
    };

    /// <summary>Rebuilds the tabs for the selected section (the remembered tab, else the first) and then the wall.</summary>
    private void ApplySelection()
    {
        var section = CategoryOf(SelectedMenu);
        // A section with one tab, Other, does not show it (rework spec 2.4).
        IReadOnlyList<CardTab> tabs = section is { } s && CardTabs.Of(s) is { Count: > 1 } several ? several : [];

        applying = true;
        try
        {
            if (!Tabs.Select(t => t.Tab).SequenceEqual(tabs))
            {
                Tabs.Clear();
                foreach (var tab in tabs)
                    Tabs.Add(new TabViewModel(tab));
            }

            foreach (var tab in Tabs)
                tab.Header = $"{TabName(tab.Tab)} ({CardsOn(section!.Value, tab.Tab).Count()})";

            TabViewModel? selected = null;
            if (tabs.Count > 0)
            {
                var wanted = rememberedTabs.TryGetValue(SelectedMenu, out var remembered) && tabs.Contains(remembered) ? remembered : tabs[0];
                rememberedTabs[SelectedMenu] = wanted;
                selected = Tabs.First(t => t.Tab == wanted);
            }

            foreach (var tab in Tabs)
                tab.IsSelected = ReferenceEquals(tab, selected);
            SelectedTab = selected;
        }
        finally
        {
            applying = false;
        }

        RebuildCards();
    }

    /// <summary>Brings <see cref="Cards"/> to the selected section and tab in place: kept cards are refreshed, new ones inserted, gone ones removed.</summary>
    private void RebuildCards()
    {
        var section = CategoryOf(SelectedMenu);
        ShownFilters = section is { } s ? filters?.GetValueOrDefault(s) ?? [] : [];
        if (lastBoard is null || section is null)
        {
            Cards.Clear();
            ShowCards([]);
            return;
        }

        // The menu section Other has one tab, which it never shows.
        var tab = SelectedTab?.Tab ?? CardTabs.Of(section.Value)[0];
        var all = CardsOn(section.Value, tab).ToList();
        // Subtitles come from the whole tab, so a search never changes them.
        string[] terms = [.. ShownFilters, SearchText.Trim()];
        var shown = all.Zip(CardTitles.Subtitles(all)).Where(c => terms.All(t => Matches(c.First, t))).ToList();
        var cards = shown.Select(c => c.First).ToList();
        ShowCards(cards);
        var subtitles = shown.Select(c => c.Second).ToList();
        var showGsx = tab == CardTab.Airports;
        var wanted = cards.Select(c => c.Id).ToHashSet();

        for (var i = Cards.Count - 1; i >= 0; i--)
        {
            if (!wanted.Contains(Cards[i].Key))
                Cards.RemoveAt(i);
        }

        var kept = Cards.ToDictionary(c => c.Key);
        for (var i = 0; i < cards.Count; i++)
        {
            var key = cards[i].Id;
            if (kept.TryGetValue(key, out var vm))
            {
                var oldPath = vm.ImagePath;
                vm.Update(cards[i], subtitles[i], showGsx);
                if (vm.ImagePath != oldPath)
                    vm.Image = null;
                var at = ReferenceEquals(Cards[i], vm) ? i : Cards.IndexOf(vm);
                if (at != i)
                    Cards.Move(at, i);
            }
            else
            {
                vm = new CardViewModel(cards[i], subtitles[i], showGsx, ToggleCardAsync, RemoveCardAsync);
                Cards.Insert(i, vm);
                kept[key] = vm;
            }

            // Every board asks again: a cache hit is cheap, and a file that is gone gives way to the automatic image.
            if (vm.ImagePath is { } path)
                _ = LoadImageAsync(vm, path);
        }
    }

    private void ShowCards(IReadOnlyList<Card> cards)
    {
        shownCards = cards;
        EnableAllCommand.NotifyCanExecuteChanged();
        DisableAllCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Whether a card answers the search: any of its codes or tags, its name, or the creator it shows. An empty search takes every card.</summary>
    private static bool Matches(Card card, string term)
    {
        bool Has(string? value) => value?.Contains(term, StringComparison.OrdinalIgnoreCase) == true;
        return term.Length == 0 || Has(card.Name) || Has(CardCredit.Of(card).Creator)
            || card.Codes.Any(c => Has(c.Value)) || card.TypeDesignators.Any(Has) || card.Tags.Any(Has);
    }

    private async Task LoadImageAsync(CardViewModel vm, string path)
    {
        var result = await services.LoadCardImageAsync(path, vm.AutomaticImagePath).ConfigureAwait(false);
        post(() =>
        {
            if (vm.ImagePath == path)
                vm.Image = result;
        });
    }
}
