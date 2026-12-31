using AddonManager.App.Session;
using AddonManager.Core.Cards;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;

namespace AddonManager.App.Tests.Session;

/// <summary>Reading one card again without a scan (#47).</summary>
public sealed class AppSessionRefreshTests : SessionHarness
{
    private readonly ToggleSim sim = new();

    private async Task<AppSession> StartedWithAsync(params string[] packages)
    {
        var lib = machine.AddLibrary();
        foreach (var package in packages)
            machine.AddPackage(package);
        var reader = new AppSessionTests.AirportReader(machine.Paths.OfficialPath, ("eham-x", "EHAM", "Schiphol"));
        var session = await StartedAsync(NewSession(reader: reader, sim: sim), lib);
        // Reading is allowed while MSFS runs.
        sim.Running = true;
        return session;
    }

    private Task RefreshAsync(AppSession session, string package, bool full)
        => Bounded(session.RefreshCardAsync(CardRef.Of(CardOf(session.Current, package)), full));

    private void NewVersion(string package, string version)
        => File.WriteAllText(Path.Combine(machine.Root, "Lib", package, "manifest.json"),
            $$"""{"title":"{{package}} updated","content_type":"SCENERY","package_version":"{{version}}"}""");

    private static string? VersionOf(AppSession session, string package) => CardOf(session.Current, package).Packages[0].Version;

    [Fact]
    public async Task Opening_a_card_reads_what_changed_on_it_and_nothing_else_without_a_scan()
    {
        var session = await StartedWithAsync("eham-x", "other");
        NewVersion("eham-x", "2.0.0");
        NewVersion("other", "2.0.0");
        machine.AddPackage("brand-new");
        var before = Views().Count;

        await RefreshAsync(session, "eham-x", full: false);

        Assert.Equal(("2.0.0", "1.0.0"), (VersionOf(session, "eham-x"), VersionOf(session, "other")));
        Assert.Null(session.Current.Board!.CardOf(Pkg("brand-new")));
        Assert.All(Views().Skip(before), v => Assert.Equal(SessionPhase.Ready, v.Phase));
        Assert.Equal("2.0.0", Reload().Packages[new PackageName("eham-x")].Memo!.Version);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_card_read_again_without_changes_leaves_the_board(bool full)
    {
        var session = await StartedWithAsync("eham-x");
        var board = session.Current.Board;

        await RefreshAsync(session, "eham-x", full);

        Assert.Same(board, session.Current.Board);
        Assert.False(session.Current.IsScanning);
    }

    [Fact]
    public async Task A_deleted_folder_becomes_not_found_and_is_found_again_when_it_is_back()
    {
        var session = await StartedWithAsync("eham-x");
        DeletePackage("eham-x");

        await RefreshAsync(session, "eham-x", full: false);
        Assert.Equal(Presence.NotFound, CardOf(session.Current, "eham-x").Packages[0].Presence);

        machine.AddPackage("eham-x");
        await RefreshAsync(session, "eham-x", full: false);
        Assert.Equal(Presence.Found, CardOf(session.Current, "eham-x").Packages[0].Presence);
    }

    [Fact]
    public async Task A_library_that_is_back_is_found_again()
    {
        var session = await StartedWithAsync("eham-x");
        var lib = Path.Combine(machine.Root, "Lib");
        var gone = Path.Combine(machine.Root, "Gone");
        sim.Running = false;
        Directory.Move(lib, gone);
        await Bounded(session.RescanAsync(false));
        Assert.Equal(Presence.NotFound, CardOf(session.Current, "eham-x").Packages[0].Presence);
        Directory.Move(gone, lib);

        await RefreshAsync(session, "eham-x", full: false);

        Assert.Equal(Presence.Found, CardOf(session.Current, "eham-x").Packages[0].Presence);
    }

    [Fact]
    public async Task A_link_repaired_by_a_refresh_shows_on_the_card()
    {
        var (lib, lib2) = MovedAddOn("eham-x");
        sim.Running = true;
        var session = await StartedAsync(NewSession(sim: sim), lib, lib2);
        Assert.False(CardOf(session.Current, "eham-x").Packages[0].On);
        sim.Running = false;

        await RefreshAsync(session, "eham-x", full: false);

        AssertLinkedTo("eham-x", "Lib2");
        Assert.True(CardOf(session.Current, "eham-x").Packages[0].On);
    }

    [Fact]
    public async Task A_scan_asked_for_while_a_card_is_read_still_happens()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("eham-x");
        var reader = new GatedReader(machine.Paths.OfficialPath);
        var session = await StartedAsync(NewSession(reader: reader), lib);
        reader.Close();
        var refresh = session.RefreshCardAsync(CardRef.Of(CardOf(session.Current, "eham-x")), full: false);
        Assert.True(SpinWait.SpinUntil(() => reader.Waiting == 1, TimeSpan.FromSeconds(10)));
        machine.AddPackage("fresh");

        var scan = session.RescanAsync(false);
        await Task.Delay(100);
        reader.Open();
        await Bounded(Task.WhenAll(scan, refresh));

        Assert.NotNull(session.Current.Board!.CardOf(Pkg("fresh")));
    }

    [Fact]
    public async Task A_new_gsx_profile_shows_on_the_card()
    {
        var session = await StartedWithAsync("eham-x");
        Assert.Equal(GsxMark.Missing, CardOf(session.Current, "eham-x").Gsx);
        machine.WriteGsx("eham-new.ini");

        await RefreshAsync(session, "eham-x", full: false);

        Assert.Equal(GsxMark.Installed, CardOf(session.Current, "eham-x").Gsx);
    }

    [Fact]
    public async Task A_library_that_does_not_answer_changes_nothing()
    {
        var session = await StartedWithAsync("eham-x");
        Directory.Move(Path.Combine(machine.Root, "Lib"), Path.Combine(machine.Root, "Gone"));

        await RefreshAsync(session, "eham-x", full: true);

        Assert.Equal(Presence.Found, CardOf(session.Current, "eham-x").Packages[0].Presence);
    }

    [Fact]
    public async Task A_change_made_while_the_card_is_read_is_kept_and_the_card_is_read_again()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("eham-x");
        var reader = new GatedReader(machine.Paths.OfficialPath);
        var session = await StartedAsync(NewSession(reader: reader), lib);
        NewVersion("eham-x", "2.0.0");
        reader.Close();

        var refresh = session.RefreshCardAsync(CardRef.Of(CardOf(session.Current, "eham-x")), full: false);
        Assert.True(SpinWait.SpinUntil(() => reader.Waiting == 1, TimeSpan.FromSeconds(10)));
        Assert.Null(await Bounded(session.RenameAsync(CardRef.Of(CardOf(session.Current, "eham-x")), "Home")));
        reader.Open();
        await Bounded(refresh);

        Assert.Equal("Home", CardOf(session.Current, "eham-x").Name);
        Assert.Equal("2.0.0", VersionOf(session, "eham-x"));
    }

    [Fact]
    public async Task A_card_opened_during_a_scan_is_read_after_it()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("eham-x");
        var reader = new GatedReader(machine.Paths.OfficialPath);
        var session = await StartedAsync(NewSession(reader: reader), lib);
        var before = reader.Entered;
        await Bounded(session.RescanAsync(false));
        var perScan = reader.Entered - before;
        before = reader.Entered;
        reader.Close();
        var scan = session.RescanAsync(false);
        Assert.True(SpinWait.SpinUntil(() => reader.Waiting == 1, TimeSpan.FromSeconds(10)));

        var refresh = session.RefreshCardAsync(CardRef.Of(CardOf(session.Current, "eham-x")), full: false);
        await Task.Delay(100);
        Assert.False(refresh.IsCompleted);
        reader.Open();
        await Bounded(Task.WhenAll(scan, refresh));

        Assert.Equal(perScan + 1, reader.Entered - before);
    }
}
