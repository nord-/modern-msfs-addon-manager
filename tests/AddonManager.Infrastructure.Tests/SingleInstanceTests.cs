namespace AddonManager.Infrastructure.Tests;

public sealed class SingleInstanceTests
{
    private static readonly TimeSpan Bound = TimeSpan.FromSeconds(5);

    private static SingleInstance? Start(string name, Action? onActivation = null) => SingleInstance.AcquireOrSignal(name, onActivation ?? (() => { }));

    [Fact]
    public async Task The_first_start_wins_and_a_second_wakes_it()
    {
        var name = NewName();
        var activated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var first = Start(name, () => activated.TrySetResult());

        using var second = Start(name);

        Assert.NotNull(first);
        Assert.Null(second);
        await activated.Task.WaitAsync(Bound);
    }

    [Fact]
    public void Every_later_start_gets_null()
    {
        var name = NewName();
        using var first = Start(name);

        for (var i = 0; i < 5; i++)
            Assert.Null(Start(name));
    }

    [Fact]
    public void After_dispose_the_name_can_be_acquired_again()
    {
        var name = NewName();
        Start(name)!.Dispose();

        using var again = Start(name);

        Assert.NotNull(again);
    }

    [Fact]
    public void The_name_lives_in_the_local_namespace()
    {
        var name = NewName();
        using var first = Start(name);

        Assert.True(EventWaitHandle.TryOpenExisting(@"Local\" + name, out var local));
        local.Dispose();
        Assert.False(EventWaitHandle.TryOpenExisting(@"Global\" + name, out _));
    }

    private static string NewName() => $"{SingleInstance.AppName}.Test.{Guid.NewGuid():N}";
}
