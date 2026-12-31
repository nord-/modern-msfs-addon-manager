using AddonManager.App.Session;
using AddonManager.App.ViewModels;
using AddonManager.Core.Community;
using AddonManager.Core.Packages;
using AddonManager.Sim2020;
using static AddonManager.App.Tests.ViewModels.Boards;

namespace AddonManager.App.Tests.ViewModels;

public sealed class SettingsViewModelTests
{
    private readonly FakeSession session = new();
    private readonly List<string> prompts = [];
    private bool answer = true;
    private string? picked;

    private SettingsViewModel Create(Action<Action>? post = null)
        => new(session, post ?? (a => a()), () => picked, (_, text, _) =>
        {
            prompts.Add(text);
            return Task.FromResult(answer);
        });

    private static SessionView Ready(IReadOnlyList<LibraryRoot> libraries, Core.Cards.Board? board = null)
        => new(SessionPhase.Ready, board ?? Board(), null, null) { Libraries = libraries };

    private void Show(SessionView view)
    {
        session.Current = view;
        session.Raise(view);
    }

    [Fact]
    public void Libraries_list_the_views_folders_in_order()
    {
        session.Paths = new SimPaths(null, @"D:\Packages", @"D:\Packages\Community", null);
        session.Current = Ready([new LibraryRoot(@"D:\Both"), new LibraryRoot(@"D:\Scenery")]);

        var vm = Create();

        Assert.Equal([@"D:\Both", @"D:\Scenery"], vm.Libraries);
    }

    private static Core.Cards.Board Tagged() => Board(
        Card(1, "Arlanda") with { Tags = ["sweden", "Big"] }, Card(2, "Bromma") with { Tags = ["Sweden"] }, Card(3, "Jet", Core.Content.Category.Aircraft));

    [Fact]
    public void The_tags_of_every_card_are_listed_once_by_name_and_follow_the_board()
    {
        var vm = Create();
        Show(Ready([], Tagged()));
        Assert.Equal(["Big", "sweden"], vm.Tags);
        var rows = vm.Tags;

        Show(Ready([], Tagged()));
        Assert.Same(rows, vm.Tags);

        Show(Ready([], Board()));
        Assert.Empty(vm.Tags);
    }

    [Fact]
    public async Task A_tag_of_a_card_that_is_not_shown_is_listed_and_counted()
    {
        var vm = Create();
        Show(Ready([], Tagged() with { HiddenTags = [["night"], ["Sweden"]] }));
        Assert.Equal(["Big", "night", "sweden"], vm.Tags);

        await vm.RemoveTagCommand.ExecuteAsync("sweden");

        Assert.Equal("Remove the tag sweden from 3 add-ons?", prompts[^1]);
    }

    [Fact]
    public async Task A_tag_is_removed_everywhere_only_after_a_yes()
    {
        var vm = Create();
        Show(Ready([], Tagged()));
        answer = false;
        await vm.RemoveTagCommand.ExecuteAsync("sweden");
        Assert.Empty(session.TagsRemovedEverywhere);

        answer = true;
        session.RemoveTagMessage = "userdata.db is locked";
        await vm.RemoveTagCommand.ExecuteAsync("sweden");

        Assert.Equal(["sweden"], session.TagsRemovedEverywhere);
        Assert.Equal("Remove the tag sweden from 2 add-ons?", prompts[^1]);
        Assert.Equal("userdata.db is locked", vm.Message);
    }

    [Fact]
    public async Task Add_passes_the_picked_folder_to_the_session()
    {
        var vm = Create();
        picked = @"D:\Addons";

        await vm.AddCommand.ExecuteAsync(null);

        Assert.Equal([@"D:\Addons"], session.LibrariesAdded);
    }

    [Fact]
    public async Task A_refusal_or_failed_save_is_shown_as_the_message_and_the_next_success_clears_it()
    {
        var vm = Create();
        picked = @"D:\Addons";
        session.AddMessage = "The folder can't be read: D:\\Addons";

        await vm.AddCommand.ExecuteAsync(null);
        Assert.Equal(session.AddMessage, vm.Message);

        session.RemoveLibraryMessage = "userdata.db is locked";
        await vm.RemoveCommand.ExecuteAsync(@"D:\Addons");
        Assert.Equal("userdata.db is locked", vm.Message);

        session.AddMessage = null;
        await vm.AddCommand.ExecuteAsync(null);
        Assert.Null(vm.Message);
    }

    [Fact]
    public async Task A_cancelled_pick_calls_nothing()
    {
        var vm = Create();
        picked = null;

        await vm.AddCommand.ExecuteAsync(null);

        Assert.Empty(session.LibrariesAdded);
        Assert.Null(vm.Message);
    }

    [Fact]
    public async Task Adding_a_folder_already_listed_shows_no_message()
    {
        session.Current = Ready([new LibraryRoot(@"D:\Addons")]);
        var vm = Create();
        picked = @"d:\addons\";

        await vm.AddCommand.ExecuteAsync(null);

        Assert.Null(vm.Message);
        Assert.Equal([@"d:\addons\"], session.LibrariesAdded);
    }

    [Fact]
    public async Task Remove_passes_the_folder_to_the_session()
    {
        var vm = Create();

        await vm.RemoveCommand.ExecuteAsync(@"D:\S");

        Assert.Equal([@"D:\S"], session.LibrariesRemoved);
    }

    [Fact]
    public void Refreshes_when_only_the_libraries_changed()
    {
        var board = Board();
        var vm = Create();
        Show(Ready([new LibraryRoot(@"D:\A")], board: board));
        Assert.Equal([@"D:\A"], vm.Libraries);

        Show(Ready([new LibraryRoot(@"D:\A"), new LibraryRoot(@"D:\B")], board: board));

        Assert.Equal([@"D:\A", @"D:\B"], vm.Libraries);
    }

    [Fact]
    public void Changes_are_posted_and_coalesced_and_the_state_is_never_read()
    {
        var queue = new Queue<Action>();
        var vm = Create(queue.Enqueue);

        Show(Ready([new LibraryRoot(@"D:\A")]));
        Show(Ready([new LibraryRoot(@"D:\B")]));

        Assert.Empty(vm.Libraries);
        Assert.Single(queue);

        queue.Dequeue()();

        Assert.Equal([@"D:\B"], vm.Libraries);
    }

    [Fact]
    public async Task Add_of_a_linked_folder_passes_that_folder_to_the_session()
    {
        var vm = Create();

        await vm.AddLinkedCommand.ExecuteAsync(@"D:\Neo");

        Assert.Equal([@"D:\Neo"], session.LibrariesAdded);
    }

    [Fact]
    public void Linked_folders_are_recomputed_when_the_libraries_change()
    {
        session.Current = Ready([new LibraryRoot(@"D:\A")]);
        var vm = Create();
        Assert.Empty(vm.LinkedFolders);
        session.Linked = [new LinkedFolder(@"D:\Neo", 4)];

        Show(Ready([new LibraryRoot(@"D:\B")]));

        Assert.Equal([@"D:\Neo · 4 add-ons"], vm.LinkedFolders.Select(r => r.Text));
        Assert.Equal([@"D:\B"], session.LinkedAskedWith[^1]);
    }

    [Fact]
    public void Linked_folders_are_read_once_the_packages_root_is_known()
    {
        var libraries = new LibraryRoot[] { new(@"D:\A") };
        session.Current = Ready(libraries);
        var vm = Create();
        session.Linked = [new LinkedFolder(@"D:\Neo", 1)];
        session.Paths = new SimPaths(null, @"D:\Packages", @"D:\Packages\Community", null);

        Show(Ready(libraries));

        Assert.Single(vm.LinkedFolders);
    }

    [Fact]
    public async Task The_gsx_switch_asks_for_the_opposite_and_a_refused_click_snaps_back()
    {
        session.Current = Ready([]);
        var vm = Create();
        Assert.True(vm.ShowGsx);
        session.ShowGsxMessage = "userdata.db is locked";
        var raised = 0;
        vm.PropertyChanged += (_, e) => raised += e.PropertyName == nameof(vm.ShowGsx) ? 1 : 0;

        await vm.ToggleGsxCommand.ExecuteAsync(null);

        Assert.Equal([false], session.GsxShown);
        Assert.Equal(("userdata.db is locked", true, 1), (vm.Message, vm.ShowGsx, raised));

        Show(Ready([], Board() with { ShowsGsx = false }));
        Assert.False(vm.ShowGsx);
    }

    [Fact]
    public void About_shows_the_version_and_the_database_file()
    {
        var vm = Create();

        Assert.NotEmpty(vm.Version);
        Assert.DoesNotContain("+", vm.Version);
        Assert.Equal(@"C:\Data\userdata.db", vm.DatabaseFile);
    }

    [Fact]
    public async Task Saving_the_name_shows_it_or_the_refusal()
    {
        session.Current = Ready([]);
        var vm = Create();

        await vm.SaveSimBriefNameCommand.ExecuteAsync(" x ");
        Assert.Equal([" x "], session.SimBriefNames);
        Assert.Null(vm.Message);

        session.SimBriefNameMessage = "userdata.db is locked";
        await vm.SaveSimBriefNameCommand.ExecuteAsync("y");
        Assert.Equal("userdata.db is locked", vm.Message);
    }

    [Theory]
    [InlineData(null, "  ")]
    [InlineData("some-pilot", " some-pilot ")]
    public async Task Saving_an_unchanged_name_does_nothing(string? stored, string typed)
    {
        session.State.SimBriefName = stored;
        session.Current = Ready([]);
        var vm = Create();
        Assert.Equal(stored, vm.SimBriefName);

        await vm.SaveSimBriefNameCommand.ExecuteAsync(typed);

        Assert.Empty(session.SimBriefNames);
    }

    [Fact]
    public async Task Text_typed_while_a_name_is_saved_is_kept()
    {
        session.Current = Ready([]);
        var vm = Create();
        vm.SimBriefName = "some";
        await vm.SaveSimBriefNameCommand.ExecuteAsync("some");

        vm.SimBriefName = "some-pilot";
        session.State.SimBriefName = "some";
        Show(Ready([]));

        Assert.Equal("some-pilot", vm.SimBriefName);
    }

    [Fact]
    public async Task A_saved_name_is_shown_as_stored()
    {
        session.Current = Ready([]);
        var vm = Create();
        vm.SimBriefName = " x ";
        session.State.SimBriefName = "x";

        Show(Ready([]));

        Assert.Equal("x", vm.SimBriefName);
        await Task.CompletedTask;
    }

    [Fact]
    public void Libraries_and_gsx_are_locked_while_a_scan_runs()
    {
        session.Current = Ready([]) with { IsScanning = true };
        var vm = Create();

        Assert.True(vm.IsScanning);
        Assert.False(vm.AddCommand.CanExecute(null));
        Assert.False(vm.AddLinkedCommand.CanExecute(@"D:\Linked"));
        Assert.False(vm.RemoveCommand.CanExecute(@"D:\Scenery"));
        Assert.False(vm.ToggleGsxCommand.CanExecute(null));
        Assert.True(vm.RemoveTagCommand.CanExecute("sweden"));
        Assert.True(vm.SaveSimBriefNameCommand.CanExecute("some-pilot"));

        Show(Ready([]));

        Assert.True(vm.AddCommand.CanExecute(null));
        Assert.True(vm.AddLinkedCommand.CanExecute(@"D:\Linked"));
        Assert.True(vm.RemoveCommand.CanExecute(@"D:\Scenery"));
        Assert.True(vm.ToggleGsxCommand.CanExecute(null));
    }
}
