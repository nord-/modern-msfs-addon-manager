using AddonManager.App.Session;
using AddonManager.App.ViewModels;
using AddonManager.Core.Community;
using AddonManager.Core.Content;
using AddonManager.Core.FirstRun;
using AddonManager.Core.Packages;
using AddonManager.Sim2020;
using static AddonManager.App.Tests.ViewModels.Boards;

namespace AddonManager.App.Tests.ViewModels;

public sealed class SettingsViewModelTests
{
    private readonly FakeSession session = new();
    private string? picked;

    private SettingsViewModel Create(Action<Action>? post = null)
        => new(session, post ?? (a => a()), () => picked);

    private static SessionView Ready(IReadOnlyList<LibraryRoot> libraries, CoverageReport? coverage = null, Core.Cards.Board? board = null)
        => new(SessionPhase.Ready, board ?? Board(), null, null) { Libraries = libraries, Coverage = coverage };

    private void Show(SessionView view)
    {
        session.Current = view;
        session.Raise(view);
    }

    [Fact]
    public void Sections_list_the_folders_registered_for_each_section_from_the_view()
    {
        session.Paths = new SimPaths(null, @"D:\Packages", @"D:\Packages\Community", null);
        session.Current = Ready([new LibraryRoot(@"D:\Both", [Category.Scenery, Category.Aircraft]), new LibraryRoot(@"D:\Scenery", [Category.Scenery])]);

        var vm = Create();

        Assert.Equal([@"D:\Both", @"D:\Scenery"], vm.Scenery);
        Assert.Equal([@"D:\Both"], vm.Aircraft);
        Assert.Empty(vm.Other);
        Assert.Equal(@"D:\Packages", vm.PackagesRoot);
        Assert.Equal(@"C:\Data\userdata.db", vm.DatabaseFile);
    }

    [Theory]
    [InlineData(Category.Scenery)]
    [InlineData(Category.Aircraft)]
    [InlineData(Category.Other)]
    public async Task Add_passes_the_picked_folder_and_section_to_the_session(Category section)
    {
        var vm = Create();
        picked = @"D:\Addons";

        var command = section switch { Category.Scenery => vm.AddSceneryCommand, Category.Aircraft => vm.AddAircraftCommand, _ => vm.AddOtherCommand };
        await command.ExecuteAsync(null);

        Assert.Equal([(@"D:\Addons", section)], session.LibrariesAdded);
    }

    [Fact]
    public async Task A_refusal_or_failed_save_is_shown_as_the_message_and_the_next_success_clears_it()
    {
        var vm = Create();
        picked = @"D:\Addons";
        session.AddMessage = "The folder can't be read: D:\\Addons";

        await vm.AddSceneryCommand.ExecuteAsync(null);
        Assert.Equal(session.AddMessage, vm.Message);

        session.RemoveLibraryMessage = "userdata.db is locked";
        await vm.RemoveAircraftCommand.ExecuteAsync(@"D:\Addons");
        Assert.Equal("userdata.db is locked", vm.Message);

        session.AddMessage = null;
        await vm.AddOtherCommand.ExecuteAsync(null);
        Assert.Null(vm.Message);
    }

    [Fact]
    public async Task A_cancelled_pick_calls_nothing()
    {
        var vm = Create();
        picked = null;

        await vm.AddSceneryCommand.ExecuteAsync(null);

        Assert.Empty(session.LibrariesAdded);
        Assert.Null(vm.Message);
    }

    [Fact]
    public async Task Adding_a_folder_already_in_the_section_shows_no_message()
    {
        session.Current = Ready([new LibraryRoot(@"D:\Addons", [Category.Scenery])]);
        var vm = Create();
        picked = @"d:\addons\";

        await vm.AddSceneryCommand.ExecuteAsync(null);

        Assert.Null(vm.Message);
        Assert.Equal([(@"d:\addons\", Category.Scenery)], session.LibrariesAdded);
    }

    [Fact]
    public async Task Remove_passes_the_folder_and_section()
    {
        var vm = Create();

        await vm.RemoveSceneryCommand.ExecuteAsync(@"D:\S");
        await vm.RemoveAircraftCommand.ExecuteAsync(@"D:\A");
        await vm.RemoveOtherCommand.ExecuteAsync(@"D:\O");

        Assert.Equal([(@"D:\S", Category.Scenery), (@"D:\A", Category.Aircraft), (@"D:\O", Category.Other)], session.LibrariesRemoved);
    }

    [Fact]
    public void The_coverage_text_follows_the_view()
    {
        var vm = Create();
        Assert.Null(vm.Coverage);

        Show(Ready([], new CoverageReport(1, 2,
            [new CommunityEntryInfo("n", EntryKind.Junction, @"C:\Neofly", true, true)],
            [new CommunityEntryInfo("orbx", EntryKind.Junction, @"D:\x", false, false)])));

        Assert.Equal("1 of 2 links covered", vm.Coverage);
        Assert.Equal([@"n (C:\Neofly)"], vm.NotCovered);
        Assert.True(vm.HasNotCovered);
        Assert.Equal(["orbx"], vm.NotCounted);
        Assert.True(vm.HasNotCounted);
    }

    [Fact]
    public void Refreshes_when_only_the_libraries_changed()
    {
        var board = Board();
        var vm = Create();
        Show(Ready([new LibraryRoot(@"D:\A", [Category.Scenery])], board: board));
        Assert.Equal([@"D:\A"], vm.Scenery);

        Show(Ready([new LibraryRoot(@"D:\A", [Category.Scenery]), new LibraryRoot(@"D:\B", [Category.Scenery])], board: board));

        Assert.Equal([@"D:\A", @"D:\B"], vm.Scenery);
    }

    [Fact]
    public void Changes_are_posted_and_coalesced_and_the_state_is_never_read()
    {
        var queue = new Queue<Action>();
        var vm = Create(queue.Enqueue);

        Show(Ready([new LibraryRoot(@"D:\A", [Category.Scenery])]));
        Show(Ready([new LibraryRoot(@"D:\B", [Category.Scenery])]));

        Assert.Empty(vm.Scenery);
        Assert.Single(queue);

        queue.Dequeue()();

        Assert.Equal([@"D:\B"], vm.Scenery);
    }
}
