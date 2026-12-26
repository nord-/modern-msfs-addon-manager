using AddonManager.App.Session;
using AddonManager.App.ViewModels;
using AddonManager.Core.Community;

namespace AddonManager.App.Tests.ViewModels;

public sealed class FirstRunViewModelTests
{
    private readonly FirstRunFakeSession session = new();
    private string? picked;

    private FirstRunViewModel Create(Action<Action>? post = null)
        => new(session, post ?? (a => a()), () => picked);

    [Fact]
    public async Task The_same_folder_added_twice_is_one_library()
    {
        var vm = Create();
        picked = @"D:\Addons\";
        await vm.AddCommand.ExecuteAsync(null);
        picked = @"D:\Addons";
        await vm.AddCommand.ExecuteAsync(null);

        Assert.Single(vm.Libraries);
        await vm.DoneCommand.ExecuteAsync(null);

        Assert.Single(session.Completed!);
    }

    [Fact]
    public async Task Add_shows_the_sessions_refusal_for_an_unreadable_folder()
    {
        var vm = Create();
        picked = @"\\nas\gone";
        session.Refuse = f => $"The folder can't be read: {f}";

        await vm.AddCommand.ExecuteAsync(null);

        Assert.Empty(vm.Libraries);
        Assert.Equal(@"The folder can't be read: \\nas\gone", vm.LibraryRefusal);
    }

    [Fact]
    public async Task Done_is_disabled_while_an_add_check_is_pending()
    {
        var vm = Create();
        picked = @"D:\Addons";
        await vm.AddCommand.ExecuteAsync(null);
        Assert.True(vm.DoneCommand.CanExecute(null));
        var release = new TaskCompletionSource();
        session.Refuse = _ => { release.Task.Wait(); return null; };
        picked = @"E:\Slow";

        var add = vm.AddCommand.ExecuteAsync(null);

        Assert.False(vm.DoneCommand.CanExecute(null));
        release.SetResult();
        await add;
        Assert.True(vm.DoneCommand.CanExecute(null));
        Assert.Equal([@"D:\Addons", @"E:\Slow"], vm.Libraries);
    }

    [Fact]
    public async Task A_folder_already_listed_is_not_checked_again()
    {
        var vm = Create();
        picked = @"D:\Addons";
        await vm.AddCommand.ExecuteAsync(null);
        var checks = 0;
        session.Refuse = _ => { checks++; return null; };

        picked = @"d:\addons\";
        await vm.AddCommand.ExecuteAsync(null);

        Assert.Equal(0, checks);
        Assert.Single(vm.Libraries);
    }

    [Fact]
    public async Task A_folder_can_be_removed_before_done()
    {
        var vm = Create();
        picked = @"D:\Addons";
        await vm.AddCommand.ExecuteAsync(null);

        vm.RemoveCommand.Execute(@"D:\Addons\");

        Assert.Empty(vm.Libraries);
    }

    [Fact]
    public async Task Done_needs_a_library()
    {
        var vm = Create();
        Assert.False(vm.DoneCommand.CanExecute(null));

        picked = @"D:\Addons";
        await vm.AddCommand.ExecuteAsync(null);
        Assert.True(vm.DoneCommand.CanExecute(null));

        vm.RemoveCommand.Execute(@"D:\Addons");
        Assert.False(vm.DoneCommand.CanExecute(null));
    }

    [Fact]
    public async Task Done_hands_the_combined_libraries_to_the_session()
    {
        var vm = Create();
        picked = @"D:\S";
        await vm.AddCommand.ExecuteAsync(null);
        picked = @"D:\A";
        await vm.AddCommand.ExecuteAsync(null);

        await vm.DoneCommand.ExecuteAsync(null);

        Assert.Equal([@"D:\S", @"D:\A"], session.Completed!.Select(l => l.Path));
    }

    [Fact]
    public async Task Libraries_keep_the_order_their_folder_was_first_added()
    {
        var vm = Create();
        picked = @"D:\A";
        await vm.AddCommand.ExecuteAsync(null);
        picked = @"D:\S";
        await vm.AddCommand.ExecuteAsync(null);

        await vm.DoneCommand.ExecuteAsync(null);

        Assert.Equal([@"D:\A", @"D:\S"], session.Completed!.Select(l => l.Path));
    }

    [Fact]
    public void A_picked_root_without_community_shows_the_refusal()
    {
        session.Current = new(SessionPhase.NeedsPackagesRoot, null, null, null);
        session.RootRefusal = "No Community folder here.";
        var vm = Create();
        picked = @"D:\Nope";

        vm.PickPackagesRootCommand.Execute(null);

        Assert.True(vm.NeedsPackagesRoot);
        Assert.Equal("No Community folder here.", vm.RootRefusal);
        Assert.Equal([@"D:\Nope"], session.RootsTried);
    }

    [Fact]
    public async Task Cancelling_the_folder_picker_changes_nothing()
    {
        var vm = Create();
        picked = null;

        await vm.AddCommand.ExecuteAsync(null);
        vm.PickPackagesRootCommand.Execute(null);

        Assert.Empty(vm.Libraries);
        Assert.Null(vm.LibraryRefusal);
        Assert.Null(vm.RootRefusal);
        Assert.Empty(session.RootsTried);
    }

    [Fact]
    public void Changes_are_applied_through_post()
    {
        session.Current = new(SessionPhase.NeedsPackagesRoot, null, null, null);
        var queue = new Queue<Action>();
        var vm = Create(queue.Enqueue);

        session.Publish(new SessionView(SessionPhase.FirstRun, null, null, "boom"));
        session.Publish(new SessionView(SessionPhase.FirstRun, null, null, "boom"));

        Assert.True(vm.NeedsPackagesRoot);
        Assert.Null(vm.StartError);
        Assert.Single(queue);

        queue.Dequeue()();

        Assert.False(vm.NeedsPackagesRoot);
        Assert.Equal("boom", vm.StartError);

        session.Publish(new SessionView(SessionPhase.FirstRun, null, null, null));
        Assert.Single(queue);
    }

    [Fact]
    public void A_start_error_is_shown_on_the_first_run_screen()
    {
        var vm = Create();

        session.Publish(new SessionView(SessionPhase.FirstRun, null, null, "Could not save."));

        Assert.Equal("Could not save.", vm.StartError);
    }

    [Fact]
    public void Linked_folders_come_from_the_session_with_the_row_text()
    {
        session.Linked = [new LinkedFolder(@"D:\Neo", 4), new LinkedFolder(@"D:\One", 1)];

        var vm = Create();

        Assert.Equal([@"D:\Neo · 4 add-ons", @"D:\One · 1 add-on"], vm.LinkedFolders.Select(r => r.Text));
        Assert.Equal([@"D:\Neo", @"D:\One"], vm.LinkedFolders.Select(r => r.Folder));
    }

    [Fact]
    public async Task Add_of_a_linked_folder_lists_it_and_recomputes_the_rows()
    {
        var vm = Create();

        await vm.AddLinkedCommand.ExecuteAsync(@"D:\Neo");

        Assert.Equal([@"D:\Neo"], vm.Libraries);
        Assert.Equal([@"D:\Neo"], session.LinkedAskedWith[^1]);
    }

    [Fact]
    public async Task Remove_takes_the_folder_off_the_list_and_recomputes_the_rows()
    {
        var vm = Create();
        await vm.AddLinkedCommand.ExecuteAsync(@"D:\Neo");
        session.Linked = [new LinkedFolder(@"D:\Neo", 2)];

        vm.RemoveCommand.Execute(@"D:\Neo");

        Assert.Empty(session.LinkedAskedWith[^1]);
        Assert.Single(vm.LinkedFolders);
    }

    [Fact]
    public void Linked_folders_are_read_again_when_the_first_run_screen_is_published()
    {
        session.Current = new(SessionPhase.NeedsPackagesRoot, null, null, null);
        var vm = Create();
        session.Linked = [new LinkedFolder(@"D:\Neo", 2)];

        session.Publish(new SessionView(SessionPhase.FirstRun, null, null, null));

        Assert.Single(vm.LinkedFolders);
    }
}
