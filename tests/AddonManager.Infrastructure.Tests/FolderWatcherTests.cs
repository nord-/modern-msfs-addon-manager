namespace AddonManager.Infrastructure.Tests;

public sealed class FolderWatcherTests : IDisposable
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(200);

    private readonly TempFolder temp = new();
    private readonly List<FolderChanges> calls = [];
    private readonly FolderWatcher watcher;
    private readonly string lib;
    private readonly string gsx;

    public FolderWatcherTests()
    {
        lib = Directory.CreateDirectory(Path.Combine(temp.Root, "lib")).FullName;
        gsx = Directory.CreateDirectory(Path.Combine(temp.Root, "gsx")).FullName;
        watcher = new FolderWatcher(Quiet, c =>
        {
            lock (calls)
                calls.Add(c);
        });
    }

    public void Dispose()
    {
        watcher.Dispose();
        temp.Dispose();
    }

    private List<FolderChanges> Calls()
    {
        lock (calls)
            return [.. calls];
    }

    /// <summary>Waits for a call, then long enough for another one to have come.</summary>
    private async Task<List<FolderChanges>> SettledAsync()
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (Calls().Count == 0 && DateTime.UtcNow < deadline)
            await Task.Delay(10);
        await Task.Delay(Quiet * 3);
        return Calls();
    }

    private static Task SilenceAsync() => Task.Delay(Quiet * 4);

    private void Forget()
    {
        lock (calls)
            calls.Clear();
    }

    [Fact]
    public async Task A_burst_gives_one_call_with_its_paths()
    {
        // A busy build machine can leave more than the short quiet time of the other tests between two of the files.
        using var patient = new FolderWatcher(TimeSpan.FromSeconds(2), c =>
        {
            lock (calls)
                calls.Add(c);
        });
        patient.Watch([lib], null);

        for (var i = 0; i < 20; i++)
            File.WriteAllText(Path.Combine(lib, $"f{i}"), "x");

        var call = Assert.Single(await SettledAsync());
        Assert.Equal(20, call.Paths.Count);
        Assert.False(call.Gsx);
        Assert.False(call.Lost);
    }

    [Fact]
    public async Task A_rename_gives_the_old_and_the_new_path()
    {
        var old = Directory.CreateDirectory(Path.Combine(lib, "old")).FullName;
        watcher.Watch([lib], null);

        Directory.Move(old, Path.Combine(lib, "new"));

        Assert.Equal([Path.Combine(lib, "new"), old], Assert.Single(await SettledAsync()).Paths.Order());
    }

    [Fact]
    public async Task A_file_in_the_gsx_folder_gives_no_path()
    {
        watcher.Watch([lib], gsx);

        File.WriteAllText(Path.Combine(gsx, "EHAM.ini"), "x");

        var call = Assert.Single(await SettledAsync());
        Assert.True(call.Gsx);
        Assert.Empty(call.Paths);
    }

    [Fact]
    public async Task A_folder_no_longer_watched_gives_no_call()
    {
        watcher.Watch([lib], gsx);
        watcher.Watch([], null);

        File.WriteAllText(Path.Combine(lib, "f"), "x");
        File.WriteAllText(Path.Combine(gsx, "f.ini"), "x");
        await SilenceAsync();

        Assert.Empty(Calls());
    }

    [Fact]
    public async Task A_watched_folder_that_is_deleted_says_changes_were_lost_and_is_watched_again_when_it_is_back()
    {
        watcher.Watch([lib], null);

        Directory.Delete(lib, true);
        Assert.Contains(await SettledAsync(), c => c.Lost);

        Directory.CreateDirectory(lib);
        watcher.Watch([lib], null);
        await SilenceAsync();
        Forget();
        File.WriteAllText(Path.Combine(lib, "f"), "x");
        Assert.NotEmpty(await SettledAsync());
    }

    [Fact]
    public async Task A_new_folder_does_not_report_the_folder_it_is_in()
    {
        var sub = Directory.CreateDirectory(Path.Combine(lib, "sub")).FullName;
        watcher.Watch([lib], null);

        var added = Directory.CreateDirectory(Path.Combine(sub, "added")).FullName;

        Assert.Equal([added], Assert.Single(await SettledAsync()).Paths);
    }

    [Fact]
    public async Task A_folder_that_does_not_exist_is_left_out()
    {
        watcher.Watch([Path.Combine(temp.Root, "none"), lib], null);

        File.WriteAllText(Path.Combine(lib, "f"), "x");

        Assert.Single(await SettledAsync());
    }

    [Fact]
    public async Task No_call_comes_after_dispose()
    {
        watcher.Watch([lib], null);
        File.WriteAllText(Path.Combine(lib, "f"), "x");

        watcher.Dispose();
        await SilenceAsync();

        Assert.Empty(Calls());
    }
}
