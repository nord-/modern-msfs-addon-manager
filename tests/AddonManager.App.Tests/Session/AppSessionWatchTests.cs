using AddonManager.App.Session;
using AddonManager.Core.Cards;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;

namespace AddonManager.App.Tests.Session;

/// <summary>The app follows changes in the Libraries and the GSX folder by itself (#80).</summary>
public sealed class AppSessionWatchTests : SessionHarness
{
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(200);

    private string lib = "";

    private async Task<AppSession> WatchingAsync(bool useGate = false, params string[] packages)
    {
        lib = machine.AddLibrary();
        foreach (var package in packages)
            machine.AddPackage(package);
        return await StartedAsync(NewSession(useGate: useGate, watch: Delay), lib);
    }

    private static Card? Find(AppSession session, string package) => session.Current.Board!.CardOf(Pkg(package));

    private static string? VersionOf(AppSession session, string package)
        => Find(session, package)?.Packages.Single().Version;

    private void Manifest(string package, string json)
        => File.WriteAllText(Path.Combine(lib, package, "manifest.json"), json);

    private void Version(string package, string version)
        => Manifest(package, $$"""{"title":"{{package}}","content_type":"SCENERY","package_version":"{{version}}"}""");

    /// <summary>Long enough for a watched change to have been scanned.</summary>
    private static Task SettleAsync() => Task.Delay(Delay * 4);

    [Fact]
    public async Task A_new_package_shows_by_itself()
    {
        var session = await WatchingAsync(packages: "a");

        machine.AddPackage("fresh");

        await Until(() => Find(session, "fresh") is not null);
    }

    [Fact]
    public async Task A_changed_package_is_read_and_no_other()
    {
        var session = await WatchingAsync(useGate: true, "a", "b");
        await SettleAsync();
        var entered = gated!.Entered;

        Version("a", "2.0.0");

        await Until(() => VersionOf(session, "a") == "2.0.0");
        await SettleAsync();
        Assert.Equal(entered + 1, gated.Entered);
    }

    [Fact]
    public async Task A_new_folder_that_is_no_package_reads_only_what_changed()
    {
        var session = await WatchingAsync(useGate: true, "a", "b");
        await SettleAsync();
        var reads = gated!.Reads;

        Directory.CreateDirectory(Path.Combine(lib, "New folder"));
        File.WriteAllText(Path.Combine(lib, "a", "extra.bin"), "x");

        await Until(() => gated.Reads > reads);
        await SettleAsync();
        Assert.Equal(reads + 1, gated.Reads);
    }

    [Fact]
    public async Task A_deleted_package_becomes_not_found_by_itself()
    {
        var session = await WatchingAsync(packages: ["a", "b"]);

        DeletePackage("a");

        await Until(() => Find(session, "a")?.Packages.Single().Presence == Presence.NotFound);
    }

    [Fact]
    public async Task A_gsx_profile_added_from_outside_shows_by_itself()
    {
        lib = machine.AddLibrary();
        machine.AddPackage("a");
        var reader = new AppSessionTests.AirportReader(machine.Paths.OfficialPath, ("a", "EHAM", "Schiphol"));
        var session = await StartedAsync(NewSession(reader: reader, watch: Delay), lib);

        machine.WriteGsx("EHAM-outside.ini");

        await Until(() => session.Current.Board!.Cards.SelectMany(c => c.Packages).Any(p => p.Kind == PackageKind.GsxProfile));
    }

    [Fact]
    public async Task Nothing_is_watched_in_a_removed_library()
    {
        var session = await WatchingAsync(packages: "a");
        Assert.Null(await Bounded(session.RemoveLibraryAsync(lib)));
        await SettleAsync();
        var seen = Views().Count;

        machine.AddPackage("fresh");
        await SettleAsync();

        Assert.Equal(seen, Views().Count);
    }

    [Fact]
    public async Task A_change_during_a_scan_is_read_after_it()
    {
        var session = await WatchingAsync(useGate: true, "a");
        gated!.Close();
        var scan = session.RescanAsync(false);
        await Until(() => gated.Waiting > 0);

        machine.AddPackage("fresh");
        await SettleAsync();
        gated.Open();
        await Bounded(scan);

        await Until(() => Find(session, "fresh") is not null);
    }

    [Fact]
    public async Task A_package_added_during_the_startup_scan_shows()
    {
        (await WatchingAsync(packages: "a")).Dispose();
        var second = NewSession(useGate: true, watch: Delay);
        gated!.Close();
        var start = second.StartAsync();
        await Until(() => gated.Waiting > 0);

        machine.AddPackage("fresh");
        await SettleAsync();
        gated.Open();
        await Bounded(start);

        await Until(() => Find(second, "fresh") is not null);
    }

    [Fact]
    public async Task A_package_copied_in_two_steps_ends_up_right()
    {
        var session = await WatchingAsync(packages: "a");
        var folder = Directory.CreateDirectory(Path.Combine(lib, "slow")).FullName;
        Manifest("slow", """{"title":"slow","content_type":"SCENERY"}""");
        await Until(() => Find(session, "slow") is not null);

        Version("slow", "3.0.0");

        await Until(() => VersionOf(session, "slow") == "3.0.0");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Closing_while_a_change_waits_or_is_read_is_quiet(bool reading)
    {
        var session = await WatchingAsync(useGate: true, "a");
        gated!.Close();

        Version("a", "2.0.0");
        if (reading)
            await Until(() => gated.Waiting > 0);
        session.Dispose();
        var seen = Views().Count;
        gated.Open();
        await SettleAsync();

        Assert.Equal(seen, Views().Count);
    }
}
