using AddonManager.App.Session;
using AddonManager.App.ViewModels;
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
        Assert.Equal(@"D:\Packages", vm.PackagesRoot);
        Assert.Equal(@"C:\Data\userdata.db", vm.DatabaseFile);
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
}
