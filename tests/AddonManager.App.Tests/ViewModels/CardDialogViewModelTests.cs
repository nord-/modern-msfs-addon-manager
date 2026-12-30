using System.Windows.Media;
using AddonManager.App.Session;
using AddonManager.App.ViewModels;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;
using static AddonManager.App.Tests.ViewModels.Boards;

namespace AddonManager.App.Tests.ViewModels;

public sealed class CardDialogViewModelTests
{
    private const string SimText = "MSFS is running. Close it to change add-ons.";
    private const string Locked = "userdata.db is locked";

    private static CardPackage With(string name, bool on = true, bool canSwitch = true, bool removable = false, string[]? copies = null)
        => Package(name) with { On = on, CanSwitch = canSwitch, Removable = removable, Copies = [.. (copies ?? []).Select(p => new PackageCopy(new PackageName(name), p, new LibraryRoot(@"C:\Lib"), new Manifest(null, null, null, null, [])))] };

    private static CardPackage Profile(string name) => Package(name) with { Kind = PackageKind.GsxProfile, Lock = LockReason.GsxProfile };

    private static Card CardOf(long id, string name, params CardPackage[] packages)
        => Card(id, name, codes: ["EHAM"]) with { Packages = packages };

    private static Board BoardOf(Card card) => Board(card);

    private static DialogServices Services(
        Func<string, string, bool>? confirm = null,
        Func<string?, Task<ImageSource?>>? load = null,
        Func<string?>? pick = null,
        Action<string>? open = null)
        => new((caption, text, _) => Task.FromResult(confirm?.Invoke(caption, text) ?? true), load ?? (_ => Task.FromResult<ImageSource?>(null)), pick ?? (() => null), open ?? (_ => { }));

    private static CardDialogViewModel Dialog(
        FakeSession session,
        Card card,
        DialogServices? services = null,
        Action<string>? notice = null,
        Action? changeStarting = null)
        => Dialog(session, BoardOf(card), card, services, notice, changeStarting);

    private static CardDialogViewModel Dialog(
        FakeSession session,
        Board board,
        Card card,
        DialogServices? services = null,
        Action<string>? notice = null,
        Action? changeStarting = null)
        => new(session, board, CardRef.Of(card), services ?? Services(), notice ?? (_ => { }), changeStarting ?? (() => { }));

    [Fact]
    public async Task Refresh_reads_everything_and_opening_only_what_changed_and_both_show_a_failure()
    {
        var session = new FakeSession { RefreshMessage = Locked };
        var notices = new List<string>();
        var vm = Dialog(session, CardOf(1, "A", With("a")), notice: notices.Add);

        await vm.RefreshOpenedAsync();
        await vm.RefreshCommand.ExecuteAsync(null);

        Assert.Equal([(new CardRef(1), false), (new CardRef(1), true)], session.Refreshed);
        Assert.Equal([Locked, Locked], notices);
    }

    [Fact]
    public async Task The_tag_box_suggests_other_cards_tags_but_adds_what_was_typed_until_one_is_chosen()
    {
        var session = new FakeSession();
        var card = CardOf(1, "A", With("a")) with { Tags = ["scenery"] };
        var vm = Dialog(session, Board(card, CardOf(2, "B", With("b")) with { Tags = ["Scenery", "northern-europe", "europe"] }), card);
        Assert.Equal(["scenery"], vm.Tags);

        vm.TagText = "euro";
        Assert.True(vm.TagSuggestionsOpen);
        Assert.Equal(["europe", "northern-europe"], vm.TagSuggestions);
        await vm.AddTagCommand.ExecuteAsync(null);
        Assert.Equal(("", false), (vm.TagText, vm.TagSuggestionsOpen));

        vm.TagText = "euro";
        vm.MoveTagSelection(1);
        await vm.AddTagCommand.ExecuteAsync(null);
        await vm.AddTagCommand.ExecuteAsync(null);
        await vm.RemoveTagCommand.ExecuteAsync("scenery");

        Assert.Equal([(new CardRef(1), "euro"), (new CardRef(1), "europe")], session.TagsAdded);
        Assert.Equal([(new CardRef(1), "scenery")], session.TagsRemoved);

        // The Add button takes the focus from the box first.
        vm.TagText = "north";
        vm.MoveTagSelection(1);
        vm.HideTagSuggestions();
        await vm.AddTagCommand.ExecuteAsync(null);
        Assert.Equal("northern-europe", session.TagsAdded[^1].Item2);

        session.AddTagMessage = Locked;
        vm.TagText = "kept";
        await vm.AddTagCommand.ExecuteAsync(null);
        Assert.Equal("kept", vm.TagText);
    }

    [Fact]
    public void With_gsx_turned_off_there_is_no_gsx_section()
    {
        var card = GsxCard(1, "Kiruna", "ESSA");

        Assert.True(Dialog(new FakeSession(), card).Gsx.IsVisible);
        Assert.False(Dialog(new FakeSession(), BoardOf(card) with { ShowsGsx = false }, card).Gsx.IsVisible);
    }

    [Fact]
    public void The_switch_shows_the_switchable_packages_only()
    {
        var vm = Dialog(new FakeSession(), CardOf(1, "Mixed", With("a"), With("locked", on: false, canSwitch: false), With("gone", on: false, canSwitch: false)));

        Assert.True(vm.SwitchOn);
        Assert.True(vm.HasSwitch);
    }

    [Theory]
    [InlineData(SimText)]
    [InlineData("Could not change a: locked")]
    public async Task A_refused_click_raises_SwitchOn_so_the_switch_flips_back(string message)
    {
        var session = new FakeSession { SwitchMessage = message };
        var vm = Dialog(session, CardOf(1, "A", With("a")));
        var raised = 0;
        vm.PropertyChanged += (_, e) => raised += e.PropertyName == nameof(CardDialogViewModel.SwitchOn) ? 1 : 0;

        await vm.ToggleCommand.ExecuteAsync(null);

        Assert.True(raised >= 1);
        Assert.True(vm.SwitchOn);
    }

    [Fact]
    public async Task A_successful_click_raises_SwitchOn_too()
    {
        var vm = Dialog(new FakeSession(), CardOf(1, "A", With("a")));
        var raised = 0;
        vm.PropertyChanged += (_, e) => raised += e.PropertyName == nameof(CardDialogViewModel.SwitchOn) ? 1 : 0;

        await vm.ToggleCommand.ExecuteAsync(null);

        Assert.True(raised >= 1);
    }

    [Theory]
    [InlineData("Orbx", "1.2", "Orbx · v1.2")]
    [InlineData(null, "v1.2", "v1.2")]
    [InlineData("Orbx", " ", "Orbx")]
    public void A_package_row_shows_creator_version_and_path(string? creator, string version, string detail)
    {
        var vm = Dialog(new FakeSession(), CardOf(1, "A", With("a") with { Creator = creator, Version = version }));

        var row = Assert.Single(vm.Rows);
        Assert.Equal(("a", detail, @"C:\Lib\a"), (row.Title, row.Detail, row.FolderPath));
        Assert.False(row.InUse);
        Assert.False(row.CanUse);
        Assert.False(vm.OnlyOneCanBeOn);
    }

    [Fact]
    public void A_not_found_row_says_so_and_shows_where_it_was()
    {
        var gone = With("a", on: false, canSwitch: false, removable: true) with { Presence = Presence.NotFound, Version = "1.2" };

        var row = Assert.Single(Dialog(new FakeSession(), CardOf(1, "A", gone)).Rows);

        Assert.Equal(("a · Not found", @"C:\Lib\a", true), (row.Title, row.Detail, row.CanRemove));
        Assert.Null(row.FolderPath);
    }

    [Fact]
    public void Built_in_rows_say_built_in()
    {
        BuiltInPart builtIn = new(new PackageName("microsoft-airport-essa"), "Kiruna", Code("ESNQ")) { Creator = "Microsoft", Version = "1.2.3" };
        var vm = Dialog(new FakeSession(), Card(1, "Kiruna", builtIns: [builtIn]));

        Assert.Equal(new BuiltInRow("Kiruna", "Microsoft · v1.2.3 · built in"), Assert.Single(vm.BuiltIns));
    }

    private static CardPackage TwoCopies(bool on) => With("a", on: on, copies: [@"C:\Old\a", @"C:\Lib\a"]);

    [Fact]
    public void Two_copies_give_two_rows_with_the_one_in_use_first()
    {
        var vm = Dialog(new FakeSession(), CardOf(1, "A", TwoCopies(on: true)));

        Assert.Equal([(@"C:\Lib\a", true), (@"C:\Old\a", false)], vm.Rows.Select(r => (r.FolderPath, r.InUse)));
        Assert.True(vm.OnlyOneCanBeOn);
    }

    [Fact]
    public void Use_this_copy_shows_only_while_the_package_is_on()
    {
        Assert.Equal([false, true], Dialog(new FakeSession(), CardOf(1, "A", TwoCopies(on: true))).Rows.Select(r => r.CanUse));
        Assert.Equal([false, false], Dialog(new FakeSession(), CardOf(1, "A", TwoCopies(on: false))).Rows.Select(r => r.CanUse));
    }

    [Fact]
    public async Task Use_this_copy_sends_the_copy_path()
    {
        var session = new FakeSession();
        var vm = Dialog(session, CardOf(1, "A", TwoCopies(on: true)));

        await vm.UseCopyCommand.ExecuteAsync(vm.Rows[1]);

        Assert.Equal([(new CardRef(1), new PackageName("a"), @"C:\Old\a")], session.CopiesUsed);
    }

    [Fact]
    public void Two_copies_of_one_package_do_not_offer_split()
    {
        var vm = Dialog(new FakeSession(), CardOf(1, "A", TwoCopies(on: true)));

        Assert.False(vm.CanSplit);
        Assert.False(vm.SplitCommand.CanExecute(vm.Rows[0]));
    }

    [Fact]
    public async Task A_refused_switch_goes_to_the_banner_and_snaps_back()
    {
        var session = new FakeSession { IsSimRunning = true, SwitchMessage = SimText };
        var notices = new List<string>();
        var vm = Dialog(session, CardOf(1, "A", With("a")), notice: notices.Add);
        var raised = 0;
        vm.PropertyChanged += (_, e) => raised += e.PropertyName == nameof(CardDialogViewModel.SwitchOn) ? 1 : 0;

        Assert.True(vm.ToggleCommand.CanExecute(null));
        await vm.ToggleCommand.ExecuteAsync(null);

        Assert.Equal([SimText], notices);
        Assert.True(raised >= 1);
        Assert.True(vm.SwitchOn);
    }

    [Fact]
    public void A_card_without_switchable_packages_has_no_switch()
        => Assert.False(Dialog(new FakeSession(), CardOf(1, "A", With("a", on: false, canSwitch: false))).HasSwitch);

    [Fact]
    public async Task A_name_refused_on_enter_goes_to_the_banner()
    {
        var session = new FakeSession { RenameMessage = Locked };
        var notices = new List<string>();
        var vm = Dialog(session, CardOf(1, "A", With("a")), notice: notices.Add);
        vm.NameText = "B";

        await vm.SaveNameAsync();

        Assert.Equal([Locked], notices);
    }

    [Fact]
    public void Update_returns_false_when_the_card_is_gone()
    {
        var vm = Dialog(new FakeSession(), CardOf(1, "A", With("a")));

        Assert.False(vm.Update(Board()));
    }

    [Fact]
    public void A_card_that_is_not_on_the_board_is_refused()
    {
        var card = CardOf(1, "A", With("a"));

        Assert.Throws<ArgumentException>(() => new CardDialogViewModel(new FakeSession(), Board(), CardRef.Of(card), Services(), _ => { }, () => { }));
    }

    [Fact]
    public async Task Remove_forgets_at_once_without_a_question()
    {
        var session = new FakeSession();
        var asked = 0;
        var vm = Dialog(session, CardOf(1, "A", With("gone", on: false, canSwitch: false, removable: true)), services: Services(confirm: (_, _) =>
        {
            asked++;
            return false;
        }));

        await vm.RemoveCommand.ExecuteAsync(vm.Rows[0]);

        Assert.Equal(0, asked);
        var removed = Assert.Single(session.Removed);
        Assert.Equal(PackageKey.Folder(new PackageName("gone")), removed.Package);
    }

    [Fact]
    public async Task Clicking_through_the_name_saves_nothing()
    {
        var session = new FakeSession();
        var vm = Dialog(session, CardOf(1, "Schiphol", With("a")));

        vm.NameFocused = true;
        Assert.Null(await vm.CommitNameAsync());
        await vm.NameLostFocusAsync();

        Assert.Empty(session.Renamed);
        Assert.Equal("Schiphol", vm.NameText);
    }

    [Fact]
    public async Task A_changed_name_is_trimmed_and_saved_and_empty_clears_it()
    {
        var session = new FakeSession();
        var vm = Dialog(session, CardOf(1, "Schiphol", With("a")));

        vm.NameText = "  Home ";
        Assert.Null(await vm.CommitNameAsync());
        vm.NameText = "";
        Assert.Null(await vm.CommitNameAsync());

        Assert.Equal([(new CardRef(1), "Home"), (new CardRef(1), (string?)null)], session.Renamed);
    }

    [Fact]
    public async Task A_new_board_keeps_the_text_of_a_focused_name_box_and_refreshes_an_unfocused_one()
    {
        var session = new FakeSession();
        var vm = Dialog(session, CardOf(1, "A", With("a")));

        vm.Update(BoardOf(CardOf(1, "A2", With("a"))));
        Assert.Equal("A2", vm.NameText);

        // A focused box keeps its text, also untouched, so clicking through it never pins the newer computed name.
        vm.NameFocused = true;
        vm.Update(BoardOf(CardOf(1, "A3", With("a"))));
        Assert.Equal("A2", vm.NameText);
        await vm.NameLostFocusAsync();
        Assert.Empty(session.Renamed);
        Assert.Equal("A3", vm.NameText);

        vm.NameFocused = true;
        vm.NameText = "typed";
        vm.Update(BoardOf(CardOf(1, "A4", With("a"))));
        Assert.Equal("typed", vm.NameText);
    }

    [Fact]
    public async Task A_name_refused_on_focus_loss_stays_and_is_sent_again_by_the_next_commit()
    {
        var session = new FakeSession { RenameMessage = Locked };
        var notices = new List<string>();
        var vm = Dialog(session, CardOf(1, "A", With("a")), notice: notices.Add);
        vm.NameFocused = true;
        vm.NameText = "Home";

        await vm.NameLostFocusAsync();

        Assert.False(vm.NameFocused);
        Assert.Equal([Locked], notices);
        Assert.Equal("Home", vm.NameText);
        vm.Update(BoardOf(CardOf(1, "A2", With("a"))));
        Assert.Equal("Home", vm.NameText);

        session.RenameMessage = null;
        Assert.Null(await vm.CommitNameAsync());
        Assert.Equal(2, session.Renamed.Count);
    }

    [Fact]
    public async Task Two_commits_at_once_send_one_rename()
    {
        var hold = new TaskCompletionSource<string?>();
        var session = new FakeSession { RenameHold = hold };
        var vm = Dialog(session, CardOf(1, "A", With("a")));
        vm.NameText = "Home";

        var first = vm.CommitNameAsync();
        var second = vm.CommitNameAsync();
        hold.SetResult(Locked);

        Assert.Equal(Locked, await first);
        Assert.Equal(Locked, await second);
        Assert.Single(session.Renamed);
    }

    [Fact]
    public async Task Text_typed_during_a_commit_is_sent_by_the_next_commit()
    {
        var hold = new TaskCompletionSource<string?>();
        var session = new FakeSession { RenameHold = hold };
        var vm = Dialog(session, CardOf(1, "A", With("a")));
        vm.NameText = "Home";

        var first = vm.CommitNameAsync();
        vm.NameText = "Home base";
        var second = vm.CommitNameAsync();
        hold.SetResult(null);
        await first;
        await second;

        Assert.Equal(["Home", "Home base"], session.Renamed.Select(r => r.Name));
    }

    [Fact]
    public async Task After_detach_a_commit_sends_nothing()
    {
        var session = new FakeSession();
        var vm = Dialog(session, CardOf(1, "A", With("a")));
        vm.NameText = "Home";

        vm.Detach();
        await vm.NameLostFocusAsync();

        Assert.Null(await vm.CommitNameAsync());
        Assert.Empty(session.Renamed);
    }

    [Fact]
    public async Task Every_session_command_clears_the_notice_first()
    {
        var session = new FakeSession();
        var clears = new List<int>();
        int Calls() => session.Switched.Count + session.Removed.Count + session.Renamed.Count + session.ImagesSet.Count + session.Splits.Count;
        var services = Services(pick: () => @"D:\Pictures\eham.png");
        var vm = Dialog(session, CardOf(1, "A", With("a"), With("gone", on: false, canSwitch: false, removable: true)), services: services,
            changeStarting: () => clears.Add(Calls()));

        await vm.ToggleCommand.ExecuteAsync(null);
        await vm.RemoveCommand.ExecuteAsync(vm.Rows[1]);
        vm.NameText = "Home";
        await vm.CommitNameAsync();
        await vm.SetImageCommand.ExecuteAsync(null);
        await vm.ChooseImageCommand.ExecuteAsync(null);
        await vm.SplitCommand.ExecuteAsync(vm.Rows[1]);

        Assert.Equal([0, 1, 2, 3, 4, 5], clears);

        // A commit with unchanged text sends nothing, so it keeps the notice.
        await vm.CommitNameAsync();
        Assert.Equal(6, clears.Count);
    }

    [Fact]
    public async Task Code_commands_clear_the_notice_first()
    {
        var session = new FakeSession();
        var clears = new List<int>();
        var vm = Dialog(session, CardOf(1, "A", With("a")), changeStarting: () => clears.Add(session.CodesAdded.Count + session.CodesRemoved.Count));
        session.Airports = Known(("YALR", "Alpha Rock"));

        vm.CodeText = "yalr";
        await vm.AddCodeCommand.ExecuteAsync(null);
        await vm.PickSuggestionCommand.ExecuteAsync(session.Airports.Values.First());
        await vm.RemoveCodeCommand.ExecuteAsync(Code("EHAM"));

        Assert.Equal([0, 1, 2], clears);
    }

    private static IReadOnlyDictionary<AirportCode, Airport> Known(params (string Code, string? Name)[] airports)
        => airports.ToDictionary(a => Code(a.Code), a => new Airport(Code(a.Code), a.Name, null, false));

    private static (FakeSession Session, CardDialogViewModel Vm) CodeDialog(params (string Code, string? Name)[] airports)
    {
        var session = new FakeSession { Airports = Known(airports) };
        return (session, Dialog(session, CardOf(1, "A", With("a"))));
    }

    [Fact]
    public void Typing_suggests_names_and_codes_and_selects_the_first()
    {
        var (_, vm) = CodeDialog(("EHAM", "Amsterdam Schiphol"), ("YALR", "Alpha Rock"), ("EHRD", "Rotterdam"));

        vm.CodeText = "ams";

        Assert.Equal(["EHAM"], vm.Suggestions.Select(a => a.Code.Value));
        Assert.Equal("EHAM", vm.SelectedSuggestion?.Code.Value);
        Assert.True(vm.SuggestionsOpen);

        vm.CodeText = "EH";
        Assert.Equal(["EHAM", "EHRD"], vm.Suggestions.Select(a => a.Code.Value));

        vm.CodeText = "zzz";
        Assert.Empty(vm.Suggestions);
        Assert.Null(vm.SelectedSuggestion);
        Assert.False(vm.SuggestionsOpen);
    }

    [Fact]
    public void Up_and_down_move_the_selection_within_the_list()
    {
        var (_, vm) = CodeDialog(("EHAM", null), ("EHRD", null), ("EHBK", null));
        vm.CodeText = "EH";

        vm.MoveSelection(-1);
        Assert.Equal("EHAM", vm.SelectedSuggestion?.Code.Value);
        vm.MoveSelection(1);
        vm.MoveSelection(1);
        vm.MoveSelection(1);
        Assert.Equal("EHRD", vm.SelectedSuggestion?.Code.Value);
    }

    [Fact]
    public async Task Enter_adds_the_selected_suggestion()
    {
        var (session, vm) = CodeDialog(("EHAM", null), ("EHRD", null));
        vm.CodeText = "EH";
        vm.MoveSelection(1);

        await vm.AddCodeCommand.ExecuteAsync(null);

        Assert.Equal("EHRD", session.CodesAdded.Single().Text);
        Assert.Equal("", vm.CodeText);
        Assert.False(vm.SuggestionsOpen);
        Assert.Null(vm.CodeMessage);
    }

    [Fact]
    public async Task Escape_closes_the_list_and_enter_then_adds_the_typed_text()
    {
        var (session, vm) = CodeDialog(("YALR1", "Alpha"));
        vm.CodeText = "YALR";
        Assert.True(vm.SuggestionsOpen);

        Assert.True(vm.CloseSuggestions());
        Assert.False(vm.CloseSuggestions());
        await vm.AddCodeCommand.ExecuteAsync(null);

        Assert.Equal("YALR", session.CodesAdded.Single().Text);
    }

    [Fact]
    public async Task An_invalid_code_shows_the_rule_and_keeps_the_text()
    {
        var (session, vm) = CodeDialog();
        session.AddCodeResult = (new CodeOutcome(CodeResult.Invalid), null);
        vm.CodeText = "A";

        await vm.AddCodeCommand.ExecuteAsync(null);

        Assert.Equal("Use 3–5 letters or digits.", vm.CodeMessage);
        Assert.Equal("A", vm.CodeText);
    }

    [Fact]
    public async Task A_taken_code_names_the_holder_and_keeps_the_text()
    {
        var (session, vm) = CodeDialog();
        session.AddCodeResult = (new CodeOutcome(CodeResult.Taken, 2, "EHAM Schiphol"), null);
        vm.CodeText = "eham";

        await vm.AddCodeCommand.ExecuteAsync(null);

        Assert.Equal("EHAM is already on EHAM Schiphol.", vm.CodeMessage);
        Assert.Equal("eham", vm.CodeText);
    }

    [Fact]
    public async Task Editing_the_code_text_clears_the_refusal()
    {
        var (session, vm) = CodeDialog();
        session.AddCodeResult = (new CodeOutcome(CodeResult.Invalid), null);
        vm.CodeText = "A";
        await vm.AddCodeCommand.ExecuteAsync(null);
        Assert.NotNull(vm.CodeMessage);

        vm.CodeText = "AB";

        Assert.Null(vm.CodeMessage);
    }

    [Fact]
    public async Task A_taken_code_whose_holder_is_not_shown_says_another_card()
    {
        var (session, vm) = CodeDialog();
        session.AddCodeResult = (new CodeOutcome(CodeResult.Taken, 2), null);
        vm.CodeText = "EHAM";

        await vm.AddCodeCommand.ExecuteAsync(null);

        Assert.Equal("EHAM is already on another card.", vm.CodeMessage);
    }

    [Fact]
    public async Task A_session_refusal_goes_to_the_banner()
    {
        var session = new FakeSession { Airports = Known() };
        var notices = new List<string>();
        var vm = Dialog(session, CardOf(1, "A", With("a")), notice: notices.Add);
        session.AddCodeResult = (null, "userdata.db is locked");
        vm.CodeText = "EHAM";

        await vm.AddCodeCommand.ExecuteAsync(null);

        Assert.Equal(["userdata.db is locked"], notices);
        Assert.Equal("EHAM", vm.CodeText);
        Assert.Null(vm.CodeMessage);
    }

    [Fact]
    public async Task Removing_a_chip_calls_the_session()
    {
        var (session, vm) = CodeDialog();

        await vm.RemoveCodeCommand.ExecuteAsync(Code("EHAM"));

        Assert.Equal(Code("EHAM"), session.CodesRemoved.Single().Code);
        Assert.Equal([Code("EHAM")], vm.CodeChips);
    }

    [Fact]
    public void Only_scenery_cards_show_the_code_field()
    {
        Assert.True(Dialog(new FakeSession(), Card(1, "S")).ShowCodes);
        Assert.False(Dialog(new FakeSession(), Card(1, "Plane", section: Category.Aircraft)).ShowCodes);
    }

    [Fact]
    public void Profiles_are_not_package_rows_and_split_needs_two_other_packages()
    {
        var one = Dialog(new FakeSession(), CardOf(1, "A", With("a"), Profile("EHAM-xyz")));
        Assert.Equal(["a"], one.Rows.Select(r => r.Key.Name.Value));
        Assert.False(one.CanSplit);
        Assert.False(one.SplitCommand.CanExecute(one.Rows[0]));

        var two = Dialog(new FakeSession(), CardOf(1, "A", With("a"), With("b"), Profile("EHAM-xyz")));
        Assert.Equal(["a", "b"], two.Rows.Select(r => r.Key.Name.Value));
        Assert.True(two.CanSplit);
        Assert.True(two.SplitCommand.CanExecute(two.Rows[0]));
    }

    [Fact]
    public async Task Split_calls_the_session_with_the_row()
    {
        var session = new FakeSession { SplitMessage = Locked };
        var notices = new List<string>();
        var vm = Dialog(session, CardOf(1, "A", With("a"), With("b")), notice: notices.Add);

        await vm.SplitCommand.ExecuteAsync(vm.Rows[1]);

        Assert.Equal([(new CardRef(1), PackageKey.Folder(new PackageName("b")))], session.Splits);
        Assert.Equal([Locked], notices);
    }

    [Fact]
    public async Task A_package_switch_sends_only_that_package()
    {
        var session = new FakeSession();
        var vm = Dialog(session, CardOf(1, "A", With("a"), With("b")));

        await vm.SwitchPackageCommand.ExecuteAsync(vm.Rows[1]);

        Assert.Equal([new PackageName("b")], session.PackagesSwitched);
        Assert.Empty(session.Switched);
    }

    [Fact]
    public async Task Image_choices_list_packages_with_thumbnails_and_automatic_clears()
    {
        var session = new FakeSession();
        var image = new DrawingImage();
        var loads = new List<string?>();
        var services = Services(load: path =>
        {
            loads.Add(path);
            return Task.FromResult<ImageSource?>(path == @"C:\Lib\a\thumb.jpg" ? image : null);
        });
        var vm = Dialog(session, CardOf(1, "A", With("a") with { ThumbnailPath = @"C:\Lib\a\thumb.jpg" }, With("b")), services: services);

        var choice = Assert.Single(vm.ImageChoices);
        Assert.Equal("a", choice.DisplayName);
        Assert.Equal(@"C:\Lib\a\thumb.jpg", choice.Path);
        Assert.Same(image, choice.Image);
        Assert.Contains(@"C:\Lib\a\thumb.jpg", loads);

        Assert.True(vm.SetImageCommand.CanExecute(choice.Path));
        await vm.SetImageCommand.ExecuteAsync(choice.Path);
        await vm.SetImageCommand.ExecuteAsync(null);

        Assert.Equal([(new CardRef(1), (string?)@"C:\Lib\a\thumb.jpg"), (new CardRef(1), null)], session.ImagesSet);
    }

    [Fact]
    public async Task Choose_file_sets_the_picked_path_and_cancel_does_nothing()
    {
        var session = new FakeSession();
        string? picked = null;
        var vm = Dialog(session, CardOf(1, "A", With("a")), services: Services(pick: () => picked));

        await vm.ChooseImageCommand.ExecuteAsync(null);
        Assert.Empty(session.ImagesSet);

        picked = @"D:\Pictures\eham.png";
        await vm.ChooseImageCommand.ExecuteAsync(null);
        Assert.Equal([(new CardRef(1), (string?)@"D:\Pictures\eham.png")], session.ImagesSet);
    }

    [Fact]
    public void A_new_board_whose_image_loads_as_null_clears_the_dialog_image()
    {
        var image = new DrawingImage();
        ImageSource? next = image;
        var card = Card(1, "A", tab: CardTab.Landscapes, image: @"C:\Pictures\a.png");
        var vm = Dialog(new FakeSession(), card, services: Services(load: path => Task.FromResult(path == @"C:\Pictures\a.png" ? next : null)));
        Assert.Same(image, vm.Image);
        Assert.Equal(CardTab.Landscapes, vm.Tab);

        next = null;
        vm.Update(BoardOf(card with { }));

        Assert.Null(vm.Image);
    }

    private static Card GsxCard(long id, string name, string code)
        => Card(id, name, codes: [code]) with
        {
            GsxAirports = [new GsxAirport(Code(code), GsxMark.None, [], GsxStatus.SearchLink(Code(code)))],
        };

    [Fact]
    public void The_search_button_opens_the_link()
    {
        var opened = new List<string>();
        var vm = Dialog(new FakeSession(), GsxCard(1, "Kiruna", "ESSA"), services: Services(open: opened.Add));

        vm.SearchCommand.Execute(null);

        Assert.Equal(["https://flightsim.to/miscellaneous/gsx-pro?q=essa"], opened);
    }

    [Fact]
    public void The_search_button_does_nothing_when_the_link_cannot_be_opened()
    {
        var vm = Dialog(new FakeSession(), GsxCard(1, "Kiruna", "ESSA"), services: Services(open: _ => throw new InvalidOperationException("No browser")));

        vm.SearchCommand.Execute(null);
    }

}
