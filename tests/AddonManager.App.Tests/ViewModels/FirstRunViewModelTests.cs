using AddonManager.App.Session;
using AddonManager.App.ViewModels;
using AddonManager.Core.Content;

namespace AddonManager.App.Tests.ViewModels;

public sealed class FirstRunViewModelTests
{
    private readonly FirstRunFakeSession session = new();
    private string? picked;

    private FirstRunViewModel Create(Action<Action>? post = null)
        => new(session, post ?? (a => a()), () => picked);

    [Fact]
    public async Task The_same_folder_in_two_sections_is_one_library()
    {
        var vm = Create();
        picked = @"D:\Addons\";
        await vm.AddSceneryCommand.ExecuteAsync(null);
        await vm.AddAircraftCommand.ExecuteAsync(null);
        picked = @"D:\Addons";
        await vm.AddSceneryCommand.ExecuteAsync(null);

        Assert.Single(vm.Scenery);
        await vm.StartCommand.ExecuteAsync(null);

        var library = Assert.Single(session.Completed!);
        Assert.Equal([Category.Scenery, Category.Aircraft], library.Sections);
    }

    [Fact]
    public async Task A_community_folder_is_refused_with_its_reason()
    {
        var vm = Create();
        picked = @"C:\Sim\Packages\Community\x";
        await vm.AddOtherCommand.ExecuteAsync(null);

        Assert.Empty(vm.Other);
        Assert.NotNull(vm.LibraryRefusal);
        Assert.Contains("Community", vm.LibraryRefusal);

        picked = @"D:\Addons";
        await vm.AddOtherCommand.ExecuteAsync(null);
        Assert.Null(vm.LibraryRefusal);
    }

    [Fact]
    public async Task Add_shows_the_sessions_refusal_for_an_unreadable_folder()
    {
        var vm = Create();
        picked = @"\\nas\gone";
        session.Refuse = f => $"The folder can't be read: {f}";

        await vm.AddSceneryCommand.ExecuteAsync(null);

        Assert.Empty(vm.Scenery);
        Assert.Equal(@"The folder can't be read: \\nas\gone", vm.LibraryRefusal);
    }

    [Fact]
    public async Task Start_is_disabled_while_an_add_check_is_pending()
    {
        var vm = Create();
        picked = @"D:\Addons";
        await vm.AddSceneryCommand.ExecuteAsync(null);
        Assert.True(vm.StartCommand.CanExecute(null));
        var release = new TaskCompletionSource();
        session.Refuse = _ => { release.Task.Wait(); return null; };
        picked = @"E:\Slow";

        var add = vm.AddAircraftCommand.ExecuteAsync(null);

        Assert.False(vm.StartCommand.CanExecute(null));
        release.SetResult();
        await add;
        Assert.True(vm.StartCommand.CanExecute(null));
        Assert.Single(vm.Aircraft);
    }

    [Fact]
    public async Task A_folder_already_in_the_section_is_not_checked_again()
    {
        var vm = Create();
        picked = @"D:\Addons";
        await vm.AddSceneryCommand.ExecuteAsync(null);
        var checks = 0;
        session.Refuse = _ => { checks++; return null; };

        picked = @"d:\addons\";
        await vm.AddSceneryCommand.ExecuteAsync(null);

        Assert.Equal(0, checks);
        Assert.Single(vm.Scenery);
    }

    [Fact]
    public async Task A_folder_can_be_removed_before_start()
    {
        var vm = Create();
        picked = @"D:\Addons";
        await vm.AddAircraftCommand.ExecuteAsync(null);

        vm.RemoveAircraftCommand.Execute(@"D:\Addons\");

        Assert.Empty(vm.Aircraft);
    }

    [Fact]
    public async Task Start_needs_a_library()
    {
        var vm = Create();
        Assert.False(vm.StartCommand.CanExecute(null));

        picked = @"D:\Addons";
        await vm.AddSceneryCommand.ExecuteAsync(null);
        Assert.True(vm.StartCommand.CanExecute(null));

        vm.RemoveSceneryCommand.Execute(@"D:\Addons");
        Assert.False(vm.StartCommand.CanExecute(null));
    }

    [Fact]
    public async Task Start_hands_the_combined_libraries_to_the_session()
    {
        var vm = Create();
        picked = @"D:\S";
        await vm.AddSceneryCommand.ExecuteAsync(null);
        picked = @"D:\A";
        await vm.AddAircraftCommand.ExecuteAsync(null);

        await vm.StartCommand.ExecuteAsync(null);

        Assert.Equal([@"D:\S", @"D:\A"], session.Completed!.Select(l => l.Path));
    }

    [Fact]
    public async Task Libraries_keep_the_order_their_folder_was_first_added()
    {
        var vm = Create();
        picked = @"D:\A";
        await vm.AddAircraftCommand.ExecuteAsync(null);
        picked = @"D:\S";
        await vm.AddSceneryCommand.ExecuteAsync(null);

        await vm.StartCommand.ExecuteAsync(null);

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

        await vm.AddSceneryCommand.ExecuteAsync(null);
        vm.PickPackagesRootCommand.Execute(null);

        Assert.Empty(vm.Scenery);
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
}
