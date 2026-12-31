using System.Windows.Media;
using AddonManager.App.Session;
using AddonManager.App.ViewModels;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Linking;
using AddonManager.Core.Packages;
using AddonManager.Sim2020;
using static AddonManager.App.Tests.ViewModels.Boards;

namespace AddonManager.App.Tests.ViewModels;

public sealed class MainViewModelTests
{
    private readonly FakeSession session = new();
    private readonly List<string?> loads = [];
    private readonly List<(string Caption, string Text)> prompts = [];
    private readonly List<bool> defaults = [];
    private bool answer = true;
    private Action<string> openLink = _ => { };
    private Func<string?, Task<ImageSource?>> loader;

    public MainViewModelTests() => loader = _ => Task.FromResult<ImageSource?>(null);

    private MainViewModel Create(Action<Action>? post = null)
        => new(session, post ?? (a => a()), new DialogServices((caption, text, defaultNo) =>
        {
            prompts.Add((caption, text));
            defaults.Add(defaultNo);
            return Task.FromResult(answer);
        }, path =>
        {
            loads.Add(path);
            return loader(path);
        }, () => null, link => openLink(link)), _ => Task.FromResult(new Infrastructure.SimBriefResult(null, null)));

    private static string[] Names(MainViewModel vm) => [.. vm.Cards.Select(c => c.Name)];

    private void Show(SessionView view)
    {
        session.Current = view;
        session.Raise(view);
    }

    [Fact]
    public void Scenery_and_aircraft_have_tabs()
    {
        var vm = Create();
        Show(Ready(Board(
            Card(1, "A", codes: ["ESSA"]), Card(2, "B", codes: ["ESSB"]), Card(3, "C", tab: CardTab.Landscapes),
            Card(4, "Jet", Category.Aircraft, CardTab.Aircraft), Card(5, "GPS", Category.Aircraft, CardTab.Other))));

        Assert.Equal(["Airports (2)", "Landscapes / Other (1)"], vm.Tabs.Select(t => t.Header));
        Assert.Equal(["Airports (2)", "Landscapes / Other (1)"], vm.Tabs.Select(t => t.ToString()));
        Assert.Equal(CardTab.Airports, vm.SelectedTab?.Tab);
        Assert.True(vm.SelectedTab!.IsSelected);

        vm.SelectedMenu = MenuSection.Aircraft;

        Assert.Equal(["Aircraft (1)", "Instruments / Other (1)"], vm.Tabs.Select(t => t.Header));
        Assert.Equal(CardTab.Aircraft, vm.SelectedTab?.Tab);
        Assert.Equal(["Jet"], Names(vm));

        vm.SelectedTab = vm.Tabs[1];
        Assert.Equal(["GPS"], Names(vm));

        // Each section remembers its tab.
        vm.SelectedMenu = MenuSection.Scenery;
        Assert.Equal(CardTab.Airports, vm.SelectedTab?.Tab);
        vm.SelectedMenu = MenuSection.Aircraft;
        Assert.Equal(["GPS"], Names(vm));
    }

    [Fact]
    public void The_wall_shows_the_selected_tab_in_board_order()
    {
        var vm = Create();
        Show(Ready(Board(Card(1, "Zulu", codes: ["ESSA"]), Card(2, "Alpha", codes: ["ESSB"]), Card(3, "Land", tab: CardTab.Landscapes))));

        Assert.Equal(["Zulu", "Alpha"], Names(vm));

        vm.SelectedTab = vm.Tabs[1];

        Assert.Equal(["Land"], Names(vm));
        Assert.Null(vm.Cards[0].GsxPill);
    }

    [Fact]
    public void Clashing_titles_get_subtitles()
    {
        var vm = Create();
        Show(Ready(Board(
            Card(1, "Arlanda", codes: ["ESSA"], packages: ["pkg-one"]), Card(2, "Arlanda", codes: ["ESSA"], packages: ["pkg-two"]),
            Card(3, "Bromma", codes: ["ESSB"]))));

        Assert.Equal(["pkg-one", "pkg-two", null], vm.Cards.Select(c => c.Subtitle));
    }

    [Fact]
    public void The_other_section_has_no_tabs()
    {
        var vm = Create();
        Show(Ready(Board(Card(1, "Tool", Category.Other, CardTab.Other), Card(2, "Jet", Category.Aircraft, CardTab.Aircraft))));

        vm.SelectedMenu = MenuSection.Other;

        Assert.Empty(vm.Tabs);
        Assert.Null(vm.SelectedTab);
        Assert.Equal(["Tool"], Names(vm));
    }

    [Fact]
    public void Scanning_hides_the_wall_until_ready()
    {
        var vm = Create();
        Show(new SessionView(SessionPhase.Scanning, null, new ScanProgress(1, 4, null), null));

        Assert.True(vm.ShowScanning);
        Assert.False(vm.ShowWall);
        Assert.Equal(["Scanning… 1 of 4"], vm.BannerLines);

        Show(Ready(Board(Card(1, "A", codes: ["ESSA"]))));

        Assert.False(vm.ShowScanning);
        Assert.True(vm.ShowWall);
        Assert.Equal(["A"], Names(vm));
    }

    [Fact]
    public void A_failure_shows_the_error_screen()
    {
        var vm = Create();
        Show(new SessionView(SessionPhase.Failed, null, null, "Community is gone"));

        Assert.True(vm.ShowError);
        Assert.Equal("Community is gone", vm.ErrorText);
        Assert.False(vm.ShowWall);
        Assert.False(vm.ShowFirstRun);
    }

    [Fact]
    public void The_first_run_screens_cover_a_first_run_error()
    {
        var vm = Create();

        Show(new SessionView(SessionPhase.NeedsPackagesRoot, null, null, null));
        Assert.True(vm.ShowFirstRun);

        Show(new SessionView(SessionPhase.FirstRun, null, null, "No Library"));
        Assert.True(vm.ShowFirstRun);
        Assert.False(vm.ShowError);
        Assert.Equal("No Library", vm.ErrorText);
    }

    [Fact]
    public void F5_asks_for_a_full_scan_only_when_ready()
    {
        var vm = Create();
        Show(new SessionView(SessionPhase.Scanning, null, null, null));
        Assert.False(vm.RescanCommand.CanExecute(null));

        Show(Ready(Board()));
        Assert.True(vm.RescanCommand.CanExecute(null));

        vm.RescanCommand.Execute(null);

        Assert.Equal([true], session.Rescans);
    }

    [Fact]
    public void F5_retries_after_a_run_failure()
    {
        var vm = Create();

        Show(new SessionView(SessionPhase.Failed, null, null, "Boom"));
        Assert.False(vm.RescanCommand.CanExecute(null));
        Assert.False(vm.ShowRetryHint);

        Show(new SessionView(SessionPhase.Failed, null, null, "Boom", CanRetry: true));
        Assert.True(vm.RescanCommand.CanExecute(null));
        Assert.True(vm.ShowRetryHint);
    }

    [Fact]
    public void The_retry_hint_names_f5()
    {
        var vm = Create();

        Show(new SessionView(SessionPhase.Failed, null, null, "Boom", CanRetry: true));

        Assert.Equal("Press F5 to try again.", vm.RetryHint);
    }

    [Fact]
    public void A_new_board_keeps_the_selected_section_and_tab()
    {
        var vm = Create();
        Show(Ready(Board(Card(1, "Jet", tab: CardTab.Landscapes))));
        vm.SelectedTab = vm.Tabs[1];

        Show(Ready(Board(Card(1, "Jet", tab: CardTab.Landscapes), Card(2, "Jet2", tab: CardTab.Landscapes))));

        Assert.Equal(MenuSection.Scenery, vm.SelectedMenu);
        Assert.Equal(CardTab.Landscapes, vm.SelectedTab?.Tab);
        Assert.Equal(["Jet", "Jet2"], Names(vm));
    }

    [Fact]
    public void An_older_view_raised_late_does_not_win()
    {
        var vm = Create();
        var older = Ready(Board(Card(1, "Old", codes: ["ESSA"])));
        var newer = Ready(Board(Card(2, "New", codes: ["ESSB"])));

        session.Current = newer;
        session.Raise(newer);
        session.Raise(older);

        Assert.Equal(["New"], Names(vm));
    }

    [Fact]
    public void A_progress_only_view_does_not_rebuild_the_wall()
    {
        var vm = Create();
        var board = Board(Card(1, "A", codes: ["ESSA"], image: "a.png"));
        Show(Ready(board));
        var before = vm.Cards.ToArray();
        var loadsBefore = loads.Count;

        Show(Ready(board, new ScanProgress(5, 10, null)));

        Assert.Equal(before, vm.Cards);
        Assert.Same(before[0], vm.Cards[0]);
        Assert.Equal(loadsBefore, loads.Count);
        Assert.Equal(["Scanning… 5 of 10"], vm.BannerLines);
    }

    [Fact]
    public void A_new_board_keeps_unchanged_cards()
    {
        var vm = Create();
        var a = Card(1, "A", codes: ["ESSA"]);
        var b = Card(2, "B", codes: ["ESSB"]);
        var c = Card(3, "C", codes: ["ESSC"]);
        Show(Ready(Board(a, b, c)));
        var before = vm.Cards.ToArray();

        Show(Ready(Board(a, b with { Name = "B2" }, c)));

        Assert.Same(before[0], vm.Cards[0]);
        Assert.Same(before[1], vm.Cards[1]);
        Assert.Same(before[2], vm.Cards[2]);
        Assert.Equal("B2", vm.Cards[1].Name);
    }

    [Fact]
    public void Cards_are_inserted_moved_and_removed_in_place()
    {
        var vm = Create();
        var a = Card(1, "A", codes: ["ESSA"]);
        var b = Card(2, "B", codes: ["ESSB"]);
        var c = Card(3, "C", codes: ["ESSC"]);
        Show(Ready(Board(a, b, c)));
        var before = vm.Cards.ToArray();

        var d = Card(4, "D", codes: ["ESSD"]);
        Show(Ready(Board(c, d, a)));

        Assert.Equal(["C", "D", "A"], Names(vm));
        Assert.Same(before[2], vm.Cards[0]);
        Assert.Same(before[0], vm.Cards[2]);
    }

    [Fact]
    public void Updates_are_coalesced()
    {
        var queue = new Queue<Action>();
        var vm = Create(queue.Enqueue);
        session.Current = Ready(Board(Card(1, "A", codes: ["ESSA"])));
        session.Reads = 0;

        for (var i = 0; i < 1000; i++)
            session.Raise(session.Current);

        Assert.Single(queue);
        session.Reads = 0;
        queue.Dequeue()();

        Assert.Equal(1, session.Reads);
        Assert.Equal(["A"], Names(vm));
    }

    [Fact]
    public void An_event_during_an_update_is_not_lost()
    {
        var queue = new Queue<Action>();
        var vm = Create(queue.Enqueue);
        var v1 = Ready(Board(Card(1, "One", codes: ["ESSA"])));
        var v2 = Ready(Board(Card(2, "Two", codes: ["ESSB"])));
        session.Current = v1;
        session.Raise(v1);
        var armed = true;
        session.OnRead = () =>
        {
            if (!armed)
                return;
            armed = false;
            session.Current = v2;
            session.Raise(v2);
        };

        var updates = 0;
        while (queue.Count > 0)
        {
            queue.Dequeue()();
            updates++;
        }

        Assert.Equal(2, updates);
        Assert.Equal(["Two"], Names(vm));
    }

    [Fact]
    public void A_missing_thumbnail_is_tried_again_on_the_next_board()
    {
        var vm = Create();
        var a = Card(1, "A", codes: ["ESSA"], image: "a.png");
        var board = Board(a);
        Show(Ready(board));
        var kept = vm.Cards[0];
        Assert.Null(kept.Image);

        var image = new DrawingImage();
        loader = _ => Task.FromResult<ImageSource?>(image);
        Show(Ready(board with { }));

        Assert.Same(kept, vm.Cards[0]);
        Assert.Same(image, kept.Image);
        Assert.Equal(["a.png", "a.png"], loads);
    }

    [Fact]
    public void A_card_whose_image_loads_as_null_on_a_new_board_loses_its_image()
    {
        var image = new DrawingImage();
        loader = _ => Task.FromResult<ImageSource?>(image);
        var vm = Create();
        var board = Board(Card(1, "A", codes: ["ESSA"], image: "a.png"));
        Show(Ready(board));
        Assert.Same(image, vm.Cards[0].Image);

        loader = _ => Task.FromResult<ImageSource?>(null);
        Show(Ready(board with { }));

        Assert.Null(vm.Cards[0].Image);
    }

    [Fact]
    public void A_loaded_thumbnail_is_asked_for_again_on_every_board()
    {
        var image = new DrawingImage();
        loader = _ => Task.FromResult<ImageSource?>(image);
        var vm = Create();
        var a = Card(1, "A", codes: ["ESSA"], image: "a.png");
        Show(Ready(Board(a)));

        Show(Ready(Board(a)));

        Assert.Equal(["a.png", "a.png"], loads);
        Assert.Same(image, vm.Cards[0].Image);
    }

    [Fact]
    public async Task A_thumbnail_for_an_old_path_is_dropped()
    {
        var pending = new Dictionary<string, TaskCompletionSource<ImageSource?>>();
        loader = path => (pending[path!] = new()).Task;
        var vm = Create();
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"], image: "old.png"))));
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"], image: "new.png"))));
        var image = new DrawingImage();

        // The loader's continuation does not run on the test thread, so wait for the result to land.
        pending["new.png"].SetResult(image);
        Assert.True(SpinWait.SpinUntil(() => vm.Cards[0].Image is not null, TimeSpan.FromSeconds(5)));
        pending["old.png"].SetResult(new DrawingImage());
        await Task.Delay(100);

        Assert.Same(image, vm.Cards[0].Image);
    }

    [Fact]
    public void The_menu_is_hidden_outside_ready()
    {
        var vm = Create();
        Assert.False(vm.ShowMenu);

        foreach (var phase in new[] { SessionPhase.Starting, SessionPhase.NeedsPackagesRoot, SessionPhase.FirstRun, SessionPhase.Scanning, SessionPhase.Failed })
        {
            Show(new SessionView(phase, null, null, null));
            Assert.False(vm.ShowMenu);
        }

        Show(Ready(Board()));
        Assert.True(vm.ShowMenu);
    }

    [Fact]
    public void Each_section_remembers_its_tab()
    {
        var vm = Create();
        Show(Ready(Board()));

        vm.SelectedTab = vm.Tabs[1];
        vm.SelectedMenu = MenuSection.Aircraft;
        vm.SelectedMenu = MenuSection.Scenery;

        Assert.Equal(CardTab.Landscapes, vm.SelectedTab?.Tab);
    }

    [Fact]
    public void Settings_replaces_the_wall()
    {
        var vm = Create();
        Show(Ready(Board()));

        vm.SelectedMenu = MenuSection.Settings;

        Assert.True(vm.ShowSettings);
        Assert.False(vm.ShowWall);
        Assert.Empty(vm.Tabs);
    }

    [Fact]
    public void F5_and_the_button_are_off_while_a_scan_runs()
    {
        var vm = Create();
        var board = Board(Card(1, "A"));
        Show(Ready(board) with { IsScanning = true });

        Assert.True(vm.IsScanning);
        Assert.False(vm.RescanCommand.CanExecute(null));
        Assert.True(vm.ShowWall);
        Assert.Empty(vm.BannerLines);

        Show(Ready(board));

        Assert.False(vm.IsScanning);
        Assert.True(vm.RescanCommand.CanExecute(null));
    }

    [Fact]
    public void A_scan_keeps_the_card_dialog_the_search_and_the_tab()
    {
        var vm = Create();
        var board = Board(Card(1, "Jet", tab: CardTab.Landscapes), Card(2, "Field"));
        Show(Ready(board));
        vm.SelectedTab = vm.Tabs[1];
        vm.SearchText = "Je";
        var dialog = Open(vm);
        dialog.NameFocused = true;
        dialog.NameText = "typed";

        Show(Ready(board) with { IsScanning = true });
        Show(Ready(Board(Card(1, "Jet", tab: CardTab.Landscapes), Card(2, "Field"))));

        Assert.Same(dialog, vm.CardDialog);
        Assert.Equal("typed", dialog.NameText);
        Assert.Equal("Je", vm.SearchText);
        Assert.Equal(CardTab.Landscapes, vm.SelectedTab?.Tab);
    }

    [Fact]
    public async Task A_screen_without_the_wall_closes_the_card_dialog()
    {
        var vm = Create();
        var board = Board(Card(1, "A", codes: ["ESSA"]));
        Show(Ready(board));
        var dialog = Open(vm);
        dialog.NameFocused = true;
        dialog.NameText = "typed";

        Show(new SessionView(SessionPhase.Scanning, board, null, null));
        // The unloading name box loses focus after the dialog closed.
        await dialog.NameLostFocusAsync();

        Assert.Null(vm.CardDialog);
        Assert.Empty(session.Renamed);
    }

    [Fact]
    public async Task Dropped_files_go_to_the_session_and_a_refusal_to_the_banner()
    {
        var vm = Create();
        session.ImportMessage = "Not GSX";

        await vm.DropFilesAsync([@"C:\a.ini", @"C:\b.py"]);

        Assert.Equal([@"C:\a.ini", @"C:\b.py"], Assert.Single(session.Imported));
        Assert.Equal(["Not GSX"], vm.BannerLines);
    }

    [Fact]
    public void Clicking_a_card_opens_its_dialog()
    {
        var vm = Create();
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"]), Card(2, "B", codes: ["ESSB"]))));

        vm.OpenCardCommand.Execute(vm.Cards[1]);

        Assert.Equal("B", vm.CardDialog?.NameText);
        Assert.Equal([(new CardRef(2), false)], session.Refreshed);

        vm.CloseCardCommand.Execute(null);

        Assert.Null(vm.CardDialog);
    }

    [Fact]
    public void A_new_board_updates_the_open_dialog_and_closes_it_when_the_card_is_gone()
    {
        var vm = Create();
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"]), Card(2, "B", codes: ["ESSB"]))));
        vm.OpenCardCommand.Execute(vm.Cards[0]);
        var dialog = vm.CardDialog;

        Show(Ready(Board(Card(1, "A2", codes: ["ESSA"]), Card(2, "B", codes: ["ESSB"]))));

        Assert.Same(dialog, vm.CardDialog);
        Assert.Equal("A2", vm.CardDialog!.NameText);

        Show(Ready(Board(Card(2, "B", codes: ["ESSB"]))));

        Assert.Null(vm.CardDialog);
    }

    private const string Locked = "userdata.db is locked";

    private CardDialogViewModel Open(MainViewModel vm, int index = 0)
    {
        vm.OpenCardCommand.Execute(vm.Cards[index]);
        return vm.CardDialog!;
    }

    [Fact]
    public async Task A_card_gone_from_the_board_closes_the_dialog_and_drops_the_text()
    {
        var vm = Create();
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"]), Card(2, "B", codes: ["ESSB"]))));
        var dialog = Open(vm);
        dialog.NameFocused = true;
        dialog.NameText = "typed";

        Show(Ready(Board(Card(2, "B", codes: ["ESSB"]))));
        // The unloading name box loses focus after the dialog closed.
        await dialog.NameLostFocusAsync();

        Assert.Null(vm.CardDialog);
        Assert.Empty(session.Renamed);
    }

    [Fact]
    public async Task Escape_discards_the_name_and_closes()
    {
        var vm = Create();
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"]))));
        var dialog = Open(vm);
        dialog.NameText = "typed";

        vm.DiscardCardCommand.Execute(null);
        await dialog.NameLostFocusAsync();

        Assert.Null(vm.CardDialog);
        Assert.Empty(session.Renamed);
        Assert.Equal("A", dialog.NameText);
    }

    [Fact]
    public async Task Close_saves_the_name_first()
    {
        var hold = new TaskCompletionSource<string?>();
        session.RenameHold = hold;
        var vm = Create();
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"]))));
        var dialog = Open(vm);
        dialog.NameText = "Home";

        var close = vm.CloseCardCommand.ExecuteAsync(null);
        Assert.Same(dialog, vm.CardDialog);
        hold.SetResult(null);
        await close;

        Assert.Equal([(new CardRef(1), (string?)"Home")], session.Renamed);
        Assert.Null(vm.CardDialog);
        Assert.Null(await dialog.CommitNameAsync());
        Assert.Single(session.Renamed);
    }

    [Fact]
    public async Task A_refused_name_save_on_close_still_closes_and_goes_to_the_banner()
    {
        session.RenameMessage = Locked;
        var vm = Create();
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"]))));
        Open(vm).NameText = "Home";

        await vm.CloseCardCommand.ExecuteAsync(null);

        Assert.Null(vm.CardDialog);
        Assert.Equal(Locked, vm.BannerLines[^1]);
    }

    [Fact]
    public async Task A_close_whose_commit_finishes_after_another_card_opened_leaves_that_card_open()
    {
        var hold = new TaskCompletionSource<string?>();
        session.RenameHold = hold;
        var vm = Create();
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"]), Card(2, "B", codes: ["ESSB"]))));
        Open(vm).NameText = "Home";

        var close = vm.CloseCardCommand.ExecuteAsync(null);
        var other = Open(vm, 1);
        hold.SetResult(null);
        await close;

        Assert.Same(other, vm.CardDialog);
    }

    [Fact]
    public void The_notice_is_kept_by_progress_and_cleared_by_a_new_board()
    {
        var vm = Create();
        var board = Board(Card(1, "A", codes: ["ESSA"]));
        Show(Ready(board));

        vm.ShowNotice(Locked);
        Assert.Equal([Locked], vm.BannerLines);

        Show(Ready(board, new ScanProgress(5, 10, null)));
        Assert.Equal(["Scanning… 5 of 10", Locked], vm.BannerLines);

        Show(Ready(board with { }));
        Assert.Empty(vm.BannerLines);

        vm.ShowNotice(Locked);
        vm.ClearNotice();
        Assert.Empty(vm.BannerLines);
    }

    [Fact]
    public async Task A_refused_switch_keeps_its_notice_when_the_board_it_published_arrives_after_it()
    {
        var queue = new Queue<Action>();
        var vm = Create(queue.Enqueue);
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"]))));
        queue.Dequeue()();
        session.SwitchMessage = Locked;
        // Like the real session: the refused change still publishes a new board, whose update the dispatcher may run after the notice.
        session.OnSwitch = _ => session.Current = Ready(session.Current.Board! with { });

        await vm.Cards[0].ToggleCommand.ExecuteAsync(null);
        session.Raise(session.Current);
        queue.Dequeue()();

        Assert.Equal([Locked], vm.BannerLines);
    }

    [Fact]
    public async Task A_switch_that_turned_on_never_snaps_back_to_off_when_its_board_arrives_after_it()
    {
        var queue = new Queue<Action>();
        var vm = Create(queue.Enqueue);
        var off = Card(1, "A", codes: ["ESSA"]) with { Packages = [Package("A") with { On = false }] };
        Show(Ready(Board(off)));
        queue.Dequeue()();
        var card = vm.Cards[0];
        var seen = new List<bool>();
        card.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CardViewModel.SwitchOn))
                seen.Add(card.SwitchOn);
        };
        // The change publishes the board with the card on; the dispatcher may run its update after the click's continuation.
        session.OnSwitch = _ => session.Current = Ready(Board(off with { Packages = [Package("A")] }));

        await card.ToggleCommand.ExecuteAsync(null);
        session.Raise(session.Current);
        queue.Dequeue()();

        Assert.DoesNotContain(false, seen);
        Assert.True(card.SwitchOn);
    }

    [Fact]
    public async Task A_dialog_switch_that_turned_on_never_snaps_back_to_off_when_its_board_arrives_after_it()
    {
        var queue = new Queue<Action>();
        var vm = Create(queue.Enqueue);
        var off = Card(1, "A", codes: ["ESSA"]) with { Packages = [Package("A") with { On = false }] };
        Show(Ready(Board(off)));
        queue.Dequeue()();
        var dialog = Open(vm);
        var seen = new List<bool>();
        dialog.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CardDialogViewModel.SwitchOn))
                seen.Add(dialog.SwitchOn);
        };
        session.OnSwitch = _ => session.Current = Ready(Board(off with { Packages = [Package("A")] }));

        await dialog.ToggleCommand.ExecuteAsync(null);

        Assert.DoesNotContain(false, seen);
        Assert.True(dialog.SwitchOn);
    }

    [Fact]
    public async Task A_dialog_command_clears_the_notice()
    {
        var vm = Create();
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"]))));
        var dialog = Open(vm);
        vm.ShowNotice(Locked);
        IReadOnlyList<string>? seen = null;
        session.OnSwitch = _ => seen = vm.BannerLines;

        await dialog.ToggleCommand.ExecuteAsync(null);

        Assert.Equal([], seen);
    }

    [Fact]
    public async Task A_refusal_of_the_focus_loss_commit_reaches_the_banner_on_close()
    {
        var hold = new TaskCompletionSource<string?>();
        session.RenameHold = hold;
        var vm = Create();
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"]))));
        var dialog = Open(vm);
        dialog.NameFocused = true;
        dialog.NameText = "Home";

        var focusLoss = dialog.NameLostFocusAsync();
        var close = vm.CloseCardCommand.ExecuteAsync(null);
        hold.SetResult(Locked);
        await focusLoss;
        await close;

        Assert.Null(vm.CardDialog);
        Assert.Equal(Locked, vm.BannerLines[^1]);
        Assert.Single(session.Renamed);
    }

    private const string Gone = "The card is no longer there.";

    private static CardViewModel Named(MainViewModel vm, string name) => vm.Cards.Single(c => c.Name == name);

    private MainViewModel Wall()
    {
        var vm = Create();
        Show(Ready(Board(
            Card(1, "A", codes: ["ESSA"]), Card(2, "B", codes: ["ESSB"]), Card(3, "Land", tab: CardTab.Landscapes))));
        return vm;
    }

    [Fact]
    public void Only_a_different_card_accepts_a_card_drop()
    {
        var vm = Wall();
        var (a, b) = (Named(vm, "A"), Named(vm, "B"));

        Assert.True(vm.CanDropOnCard(a, b));
        Assert.False(vm.CanDropOnCard(a, a));
    }

    [Fact]
    public void Only_another_content_section_accepts_a_drop()
    {
        var vm = Wall();
        var a = Named(vm, "A");

        Assert.False(vm.CanDropOnSection(a, MenuSection.Scenery));
        Assert.True(vm.CanDropOnSection(a, MenuSection.Aircraft));
        Assert.True(vm.CanDropOnSection(a, MenuSection.Other));
        Assert.False(vm.CanDropOnSection(a, MenuSection.Settings));
    }

    [Fact]
    public async Task A_card_drop_asks_before_merging_and_no_merges_nothing()
    {
        var vm = Wall();
        var (a, b) = (Named(vm, "A"), Named(vm, "B"));

        answer = false;
        await vm.DropOnCardAsync(b, a);
        Assert.Equal([("Merge", "Merge B into A?")], prompts);
        Assert.Empty(session.Merges);

        answer = true;
        await vm.DropOnCardAsync(b, a);
        Assert.Equal([(b.Ref, a.Ref)], session.Merges);

        await vm.DropOnCardAsync(a, a);
        Assert.Equal(2, prompts.Count);
        Assert.Single(session.Merges);
    }

    [Fact]
    public async Task Moving_a_card_to_another_section_never_asks()
    {
        var vm = Wall();
        var a = Named(vm, "A");
        vm.SelectedTab = vm.Tabs[1];
        var land = Named(vm, "Land");

        answer = false;
        await vm.DropOnSectionAsync(a, MenuSection.Other);
        await vm.DropOnSectionAsync(land, MenuSection.Aircraft);

        Assert.Empty(prompts);
        Assert.Equal([(a.Ref, Category.Other), (land.Ref, Category.Aircraft)], session.SectionMoves);
    }

    [Fact]
    public async Task A_drop_keeps_the_menu_and_tab()
    {
        var vm = Wall();
        var (a, b) = (Named(vm, "A"), Named(vm, "B"));
        var airports = vm.SelectedTab;

        await vm.DropOnSectionAsync(b, MenuSection.Aircraft);

        Assert.Single(session.SectionMoves);
        Assert.Equal(MenuSection.Scenery, vm.SelectedMenu);
        Assert.Same(airports, vm.SelectedTab);
    }

    [Fact]
    public async Task A_refused_drop_shows_its_message_as_a_banner_line()
    {
        session.MergeMessage = Gone;
        session.MoveToSectionMessage = Gone;
        var vm = Wall();
        var (a, b) = (Named(vm, "A"), Named(vm, "B"));

        await vm.DropOnCardAsync(b, a);
        Assert.Equal([Gone], vm.BannerLines);

        await vm.DropOnSectionAsync(a, MenuSection.Aircraft);
        Assert.Equal([Gone], vm.BannerLines);
    }

    [Fact]
    public async Task The_next_drop_clears_the_previous_notice()
    {
        var vm = Wall();
        var a = Named(vm, "A");

        vm.ShowNotice(Locked);
        await vm.DropOnSectionAsync(a, MenuSection.Aircraft);
        Assert.Empty(vm.BannerLines);

        vm.ShowNotice(Locked);
        await vm.DropOnCardAsync(a, a);
        Assert.Empty(vm.BannerLines);
    }

    private static Card WithSwitch(Card card, bool on, bool canSwitch = true)
        => card with { Packages = [.. card.Packages.Select(p => p with { On = on, CanSwitch = canSwitch })] };

    [Fact]
    public void Settings_has_a_title()
    {
        var vm = Create();
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"]))));

        vm.SelectedMenu = MenuSection.Settings;

        Assert.Equal("Settings", vm.PageTitle);
    }

    [Fact]
    public void A_ring_with_a_card_opens_the_card_dialog()
    {
        var vm = Create();
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"])) with { Rings = [Ring("ESSA", cardId: 1)] }));

        vm.Map.Click("ESSA");

        Assert.NotNull(vm.CardDialog);
    }

    private static Card BuiltInAircraft(long id, string name)
        => Card(id, name, Category.Aircraft, CardTab.Aircraft, packages: [], state: CardState.Locked,
            builtIns: [new BuiltInPart(new PackageName(name), name, null)]);

    [Fact]
    public void A_built_in_aircraft_opens_the_card_dialog_and_cannot_be_dragged()
    {
        var vm = Create();
        Show(Ready(Board(Card(1, "Jet", Category.Aircraft, CardTab.Aircraft), BuiltInAircraft(-1, "Cessna"), BuiltInAircraft(-2, "Cub"))));
        vm.SelectedMenu = MenuSection.Aircraft;
        var (jet, cessna, cub) = (vm.Cards[0], vm.Cards[1], vm.Cards[2]);

        Assert.True(cessna.IsMarketplace);
        Assert.False(cessna.HasSwitch);
        Assert.False(cessna.IsNotFound);
        // A stored card can be put on a built-in aircraft; the built-in card itself cannot be dragged.
        Assert.True(vm.CanDropOnCard(jet, cessna));
        Assert.False(vm.CanDropOnCard(cessna, jet));
        Assert.False(vm.CanDropOnCard(cessna, cub));
        Assert.False(vm.CanDropOnSection(cessna, MenuSection.Other));

        vm.OpenCardCommand.Execute(cessna);

        var dialog = Assert.IsType<CardDialogViewModel>(vm.CardDialog);
        Assert.Equal("Cessna", dialog.NameText);
        Assert.Single(dialog.BuiltIns);
        Assert.False(dialog.HasSwitch || dialog.CanUnlink || dialog.ShowCodes || dialog.Gsx.IsVisible);
    }

    private static Card BuiltInAirport(long id, string code)
        => Card(id, code, codes: [code], packages: [], state: CardState.Locked, builtIns: [new BuiltInPart(new PackageName(code), code, Code(code))]);

    [Fact]
    public async Task Built_in_airports_show_only_with_the_switch_and_open_from_the_map_without_it()
    {
        var vm = Create();
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"]), BuiltInAirport(-1, "EGLL")) with { Rings = [Ring("EGLL", cardId: -1)] }));

        Assert.Equal((false, true, "Airports (1)"), (vm.ShowBuiltIn, vm.HasBuiltInFilter, vm.Tabs[0].Header));
        Assert.Equal([1L], vm.Cards.Select(c => c.Key));
        vm.Map.Click("EGLL");
        Assert.False(vm.CardDialog!.ShowCodes);
        vm.DiscardCardCommand.Execute(null);

        await vm.ToggleBuiltInCommand.ExecuteAsync(null);
        Assert.Equal((true, "Airports (2)", 2), (vm.ShowBuiltIn, vm.Tabs[0].Header, vm.Cards.Count));

        await vm.ToggleBuiltInCommand.ExecuteAsync(null);
        Assert.Equal([1L], vm.Cards.Select(c => c.Key));
        Assert.Equal([true, false], session.BuiltInShown);

        vm.SelectedMenu = MenuSection.Aircraft;
        Assert.False(vm.HasBuiltInFilter);
    }

    [Fact]
    public void The_built_in_switch_starts_as_it_was_saved()
    {
        session.State.ShowBuiltInAirports = true;
        var vm = Create();

        Show(Ready(Board(BuiltInAirport(-1, "EGLL"))));

        Assert.True(vm.ShowBuiltIn);
        Assert.Single(vm.Cards);
        Assert.Empty(session.BuiltInShown);
    }

    [Fact]
    public void A_folder_opens_with_a_trailing_separator()
    {
        var opened = new List<string>();
        openLink = opened.Add;
        var folder = Path.TrimEndingDirectorySeparator(Path.GetTempPath());

        var vm = Create();
        vm.OpenFolderCommand.Execute(folder);

        Assert.Equal([folder + Path.DirectorySeparatorChar], opened);
        Assert.Empty(vm.BannerLines);
    }

    [Fact]
    public void A_folder_that_is_gone_or_will_not_open_goes_to_the_banner()
    {
        openLink = _ => throw new InvalidOperationException();
        var vm = Create();

        vm.OpenFolderCommand.Execute(@"C:\no\such\folder");
        Assert.Equal([@"C:\no\such\folder is gone. Press F5 to rescan."], vm.BannerLines);

        vm.OpenFolderCommand.Execute(Path.GetTempPath());
        Assert.Equal([$"{Path.GetTempPath()} could not be opened."], vm.BannerLines);
    }

    [Fact]
    public void A_new_board_reaches_the_map()
    {
        var vm = Create();
        var board = Board() with { Rings = [Ring("LFCS")] };

        Show(Ready(board));

        Assert.Same(board.Rings, vm.Map.Rings);
    }

    [Fact]
    public void A_ring_opens_nothing_while_a_dialog_is_open()
    {
        // The clicked ring keeps the keyboard focus behind the scrim, so Enter and Tab still reach the map.
        var vm = Create();
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"]), Card(2, "B", codes: ["LFCS"])) with { Rings = [Ring("ESSA", cardId: 1), Ring("LFCS", cardId: 2)] }));

        vm.Map.Click("ESSA");
        var open = vm.CardDialog;
        vm.Map.Click("ESSA");
        vm.Map.Click("LFCS");

        Assert.Same(open, vm.CardDialog);
    }

    [Fact]
    public void World_map_has_its_own_page()
    {
        var vm = Create();
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"]))));

        vm.SelectedMenu = MenuSection.WorldMap;

        Assert.True(vm.ShowMap);
        Assert.False(vm.ShowWall);
        Assert.False(vm.ShowSettings);
        Assert.Equal("World Map", vm.PageTitle);
        Assert.Empty(vm.Tabs);
        Assert.False(vm.CanDropOnSection(new CardViewModel(session.Current.Board!.Cards[0], null, false, _ => Task.CompletedTask, _ => Task.CompletedTask), MenuSection.WorldMap));
    }

    [Fact]
    public async Task A_wall_switch_click_clears_the_notice_and_sends_the_card()
    {
        var vm = Create();
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"]))));
        var card = Named(vm, "A");
        vm.ShowNotice("x");
        IReadOnlyList<string>? seen = null;
        session.OnSwitch = _ => seen = vm.BannerLines;

        await vm.ToggleCardAsync(card);

        Assert.Empty(seen!);
        Assert.Equal([card.Ref], session.Switched);
    }

    [Fact]
    public async Task A_refused_wall_click_shows_a_notice_and_snaps_back()
    {
        var vm = Create();
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"]))));
        var card = Named(vm, "A");
        session.SwitchMessage = SimRunningException.Text;
        var raised = new List<string?>();
        card.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        await card.ToggleCommand.ExecuteAsync(null);

        Assert.Equal(SimRunningException.Text, vm.BannerLines[^1]);
        Assert.Contains("SwitchOn", raised);
    }

    [Fact]
    public async Task A_new_board_after_a_refused_click_clears_the_notice()
    {
        var vm = Create();
        Show(Ready(Board(WithSwitch(Card(1, "A", codes: ["ESSA"]), false))));
        session.SwitchMessage = SimRunningException.Text;
        await vm.ToggleCardAsync(Named(vm, "A"));

        Show(Ready(Board(WithSwitch(Card(1, "A", codes: ["ESSA"]), true))));

        Assert.Empty(vm.BannerLines);
        Assert.True(Named(vm, "A").SwitchOn);
    }

    [Fact]
    public async Task A_click_on_a_card_that_left_the_board_sends_nothing()
    {
        var vm = Create();
        Show(Ready(Board(Card(1, "A", codes: ["ESSA"]), Card(2, "B", codes: ["ESSB"]))));
        var card = Named(vm, "A");
        Show(Ready(Board(Card(2, "B", codes: ["ESSB"]))));
        var raised = new List<string?>();
        card.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        await vm.ToggleCardAsync(card);

        Assert.Empty(session.Switched);
        Assert.Empty(vm.BannerLines);
        Assert.Contains("SwitchOn", raised);
    }

    private static Card By(long id, string name, string creator, string[] codes)
    {
        var card = Card(id, name, codes: codes);
        return card with { Packages = [card.Packages[0] with { Creator = creator }] };
    }

    [Theory]
    [InlineData(" essa ", "Arlanda")]
    [InlineData("ESSB", "Arlanda")]
    [InlineData("romm", "Bromma")]
    [InlineData("orbx", "Bromma")]
    [InlineData("europ", "Bromma")]
    [InlineData("  ", "Arlanda,Bromma")]
    [InlineData("nothing", "")]
    public void Search_filters_by_code_name_creator_and_tag(string text, string expected)
    {
        var vm = Create();
        Show(Ready(Board(
            By(1, "Arlanda", "Aerosoft", ["ESSA", "ESSB"]), By(2, "Bromma", "Orbx", ["ESSX"]) with { Tags = ["europe"] })));

        vm.SearchText = text;

        Assert.Equal(expected.Split(',', StringSplitOptions.RemoveEmptyEntries), Names(vm));
    }

    [Fact]
    public void Search_stays_applied_on_a_new_board_and_a_new_tab()
    {
        var vm = Create();
        Show(Ready(Board(Card(1, "Arlanda", codes: ["ESSA"]))));
        vm.SearchText = "arl";

        Show(Ready(Board(
            Card(1, "Arlanda", codes: ["ESSA"]), Card(2, "Bromma", codes: ["ESSB"]),
            Card(3, "Arlanda strip", tab: CardTab.Landscapes), Card(4, "Lake", tab: CardTab.Landscapes))));

        Assert.Equal(["Arlanda"], Names(vm));
        Assert.Equal(["Airports (2)", "Landscapes / Other (2)"], vm.Tabs.Select(t => t.Header));
        vm.SelectedTab = vm.Tabs[1];
        Assert.Equal(["Arlanda strip"], Names(vm));
    }

    [Fact]
    public void Search_does_not_change_subtitles()
    {
        var vm = Create();
        Show(Ready(Board(
            By(1, "Arlanda", "Aerosoft", ["ESSA"]) with { Packages = [Package("pkg-one") with { Creator = "Aerosoft" }] },
            Card(2, "Arlanda", codes: ["ESSA"], packages: ["pkg-two"]))));

        vm.SearchText = "aerosoft";

        Assert.Equal(["pkg-one"], vm.Cards.Select(c => c.Subtitle));
    }

    private static Card GoneCard(params string[] packages) => Card(1, "Gone", codes: ["ESSA"]) with
    {
        Packages = [.. packages.Select(n => Package(n) with { Presence = Presence.NotFound, CanSwitch = false, Removable = true })],
    };

    [Fact]
    public async Task Remove_on_a_not_found_card_removes_every_package()
    {
        var vm = Create();
        Show(Ready(Board(GoneCard("a", "b"))));

        await vm.Cards[0].RemoveCommand.ExecuteAsync(null);

        Assert.Equal(["a", "b"], session.Removed.Select(r => r.Package.Name.Value));
    }

    [Fact]
    public async Task Remove_on_a_card_stops_at_a_refusal_and_shows_it()
    {
        var vm = Create();
        Show(Ready(Board(GoneCard("a", "b"))));
        session.RemoveMessage = "no";

        await vm.Cards[0].RemoveCommand.ExecuteAsync(null);

        Assert.Single(session.Removed);
        Assert.Equal("no", vm.BannerLines[^1]);
    }

    private static SessionView FailedWith(string? damagedFile) => new(SessionPhase.Failed, null, null, "Broken.", DamagedFile: damagedFile);

    [Fact]
    public void The_delete_button_shows_only_for_a_damaged_file()
    {
        var vm = Create();

        Show(FailedWith(null));
        Assert.False(vm.ShowDeleteFile);

        Show(FailedWith(@"C:\Data\userdata.db"));
        Assert.True(vm.ShowDeleteFile);

        Show(Ready(Board()));
        Assert.False(vm.ShowDeleteFile);
    }

    [Fact]
    public async Task Delete_asks_first_and_a_no_deletes_nothing()
    {
        var vm = Create();
        Show(FailedWith(@"C:\Data\userdata.db"));
        answer = false;

        await vm.DeleteFileCommand.ExecuteAsync(null);

        var text = Assert.Single(prompts).Text;
        Assert.Contains(@"C:\Data\userdata.db", text);
        Assert.Contains("picture files", text);
        Assert.True(Assert.Single(defaults));
        Assert.Equal(0, session.Deletes);

        answer = true;
        await vm.DeleteFileCommand.ExecuteAsync(null);

        Assert.Equal(1, session.Deletes);
    }
}
