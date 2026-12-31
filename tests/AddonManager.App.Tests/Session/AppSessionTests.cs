using AddonManager.App.Session;
using AddonManager.App.ViewModels;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Linking;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using AddonManager.Infrastructure;
using AddonManager.Sim2020;
using AddonManager.Sim2020.Content;
using Microsoft.Data.Sqlite;

namespace AddonManager.App.Tests.Session;

public sealed class AppSessionTests : SessionHarness
{
    [Fact]
    public async Task Disposing_during_a_scan_is_quiet()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("pkg");
        var session = NewSession(useGate: true);
        await Bounded(session.StartAsync());
        gated!.Close();

        var first = session.CompleteFirstRunAsync(Libraries(lib));
        await Until(() => gated.Waiting > 0);
        session.Dispose();
        var seen = Views().Count;
        gated.Open();

        await Bounded(first);
        await Task.Delay(200);
        Assert.Equal(seen, Views().Count);
    }

    [Fact]
    public async Task An_unexpected_startup_error_fails_with_its_message()
    {
        var session = NewSession(locate: () => throw new IOException("the disk is gone"));

        await Bounded(session.StartAsync());

        Assert.Equal(SessionPhase.Failed, session.Current.Phase);
        Assert.Equal("Startup failed: the disk is gone", session.Current.Error);
        Assert.False(session.Current.CanRetry);
        await Bounded(session.RescanAsync(false));
        Assert.Equal(SessionPhase.Failed, session.Current.Phase);
    }

    [Fact]
    public async Task A_failed_first_scan_recovers_on_the_next_run()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("pkg");
        var session = NewSession(flakyStore: true);
        await Bounded(session.StartAsync());
        store!.FailBeginCall = 2;

        await Bounded(session.CompleteFirstRunAsync(Libraries(lib)));

        Assert.Equal(SessionPhase.Failed, session.Current.Phase);
        Assert.True(session.Current.CanRetry);
        var before = Views().Count;

        await Bounded(session.RescanAsync(true));

        Assert.True(session.Current is { Phase: SessionPhase.Ready, Board: not null });
        Assert.Contains(Views().Skip(before), v => v.Phase == SessionPhase.Scanning);
    }

    [Fact]
    public async Task A_run_that_fails_before_discovery_recovers_on_f5()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("pkg");
        var session = NewSession();
        await Bounded(session.StartAsync());
        // Community vanishes between startup and the first run, so the run throws before its discovery is reported.
        Directory.Delete(machine.Community, recursive: true);

        await Bounded(session.CompleteFirstRunAsync(Libraries(lib)));

        Assert.Equal(SessionPhase.Failed, session.Current.Phase);
        Assert.True(session.Current.CanRetry);

        Directory.CreateDirectory(machine.Community);
        await Bounded(session.RescanAsync(true));

        Assert.True(session.Current is { Phase: SessionPhase.Ready, Board: not null });
    }

    [Fact]
    public async Task First_run_waits_for_libraries()
    {
        machine.AddLibrary();
        machine.AddPackage("pkg");
        machine.Link("pkg");
        var listing = machine.ListCommunity();
        var session = NewSession();

        await Bounded(session.StartAsync());

        Assert.Equal(SessionPhase.FirstRun, session.Current.Phase);
        Assert.Null(session.Current.Board);
        Assert.Equal(listing, machine.ListCommunity());
    }

    [Fact]
    public async Task No_install_on_first_run_asks_for_the_packages_root()
    {
        var session = NewSession(locate: () => null);

        await Bounded(session.StartAsync());

        Assert.Equal(SessionPhase.NeedsPackagesRoot, session.Current.Phase);
        Assert.Null(session.Paths);
    }

    [Fact]
    public async Task A_picked_root_without_community_is_refused()
    {
        var session = NewSession(locate: () => null);
        await Bounded(session.StartAsync());
        var empty = Directory.CreateDirectory(Path.Combine(machine.Root, "Empty")).FullName;

        var ok = session.TryUsePackagesRoot(empty, out var refusal);

        Assert.False(ok);
        Assert.Equal("This folder has no Community folder. Pick the folder that holds Community and Official.", refusal);
        Assert.Equal(SessionPhase.NeedsPackagesRoot, session.Current.Phase);
    }

    [Fact]
    public async Task A_picked_root_is_saved_with_the_libraries()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("pkg");
        machine.Link("pkg");
        var session = NewSession(locate: () => null);
        await Bounded(session.StartAsync());

        Assert.True(session.TryUsePackagesRoot(machine.PackagesRoot, out var refusal));
        Assert.Null(refusal);
        Assert.Equal(SessionPhase.FirstRun, session.Current.Phase);
        Assert.NotNull(session.Paths);

        await Bounded(session.CompleteFirstRunAsync(Libraries(lib)));

        var saved = Reload();
        Assert.Equal(machine.PackagesRoot, saved.PackagesRoot);
        Assert.Equal(lib, Assert.Single(saved.Libraries).Path);
    }

    [Fact]
    public async Task No_install_after_first_run_fails_with_a_message()
    {
        machine.SeedLibrary(machine.AddLibrary());
        var session = NewSession(locate: () => null);

        await Bounded(session.StartAsync());

        Assert.Equal(SessionPhase.Failed, session.Current.Phase);
        Assert.Equal("The MSFS 2020 install was not found: there is no UserCfg.opt with InstalledPackagesPath.", session.Current.Error);
    }

    [Fact]
    public async Task A_database_that_cannot_be_opened_fails_with_its_message()
    {
        File.WriteAllText(machine.DatabaseFile, "not a database");
        var session = NewSession();

        await Bounded(session.StartAsync());

        Assert.Equal(SessionPhase.Failed, session.Current.Phase);
        Assert.Contains(machine.DatabaseFile, session.Current.Error);
        Assert.False(session.Current.CanRetry);
    }

    [Fact]
    public async Task A_locked_database_at_start_of_first_run_keeps_the_first_run_screen()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("pkg");
        var session = NewSession();
        await Bounded(session.StartAsync());

        using (var locker = HoldWriteLock())
        {
            await Bounded(session.CompleteFirstRunAsync(Libraries(lib)));

            Assert.Equal(SessionPhase.FirstRun, session.Current.Phase);
            Assert.NotNull(session.Current.Error);
            Assert.Empty(session.State.Libraries);
        }

        await Bounded(session.CompleteFirstRunAsync(Libraries(lib)));

        Assert.Contains(Views(), v => v.Phase == SessionPhase.Scanning);
        Assert.Equal(SessionPhase.Ready, session.Current.Phase);
    }

    [Fact]
    public async Task First_run_shows_the_wall_only_after_the_scan()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("pkg");
        var session = await StartedAsync(lib);

        var withBoard = Views().Where(v => v.Board is not null).ToList();
        Assert.Single(withBoard);
        Assert.Equal(SessionPhase.Ready, withBoard[0].Phase);
        Assert.Null(withBoard[0].Progress);
        Assert.NotNull(CardOf(session.Current, "pkg"));
    }

    [Fact]
    public async Task The_next_start_shows_the_wall_before_its_scan()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("pkg");
        machine.AddPackage("gone");
        (await StartedAsync(lib)).Dispose();
        DeletePackage("gone");
        machine.AddPackage("new");

        var second = NewSession(useGate: true);
        gated!.Close();
        var start = second.StartAsync();

        await Until(() => gated.Waiting > 0);
        Assert.Equal(SessionPhase.Ready, second.Current.Phase);
        Assert.True(second.Current.IsScanning);
        Assert.NotNull(CardOf(second.Current, "pkg"));
        Assert.Equal(Presence.Found, CardOf(second.Current, "gone").Packages.Single().Presence);
        Assert.Null(second.Current.Board!.CardOf(Pkg("new")));

        gated.Open();
        await Bounded(start);
        Assert.False(second.Current.IsScanning);
        Assert.NotNull(CardOf(second.Current, "new"));
        Assert.Equal(Presence.NotFound, CardOf(second.Current, "gone").Packages.Single().Presence);
    }

    [Fact]
    public async Task A_start_with_an_empty_cache_shows_scanning()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("pkg");
        (await StartedAsync(lib)).Dispose();
        using (var db = new SqliteConnection($"Data Source={machine.DatabaseFile};Pooling=False"))
        {
            db.Open();
            using var delete = db.CreateCommand();
            delete.CommandText = "DELETE FROM scan_package";
            delete.ExecuteNonQuery();
        }

        var second = NewSession(useGate: true);
        gated!.Close();
        var start = second.StartAsync();

        await Until(() => gated.Waiting > 0);
        Assert.Equal(SessionPhase.Scanning, second.Current.Phase);
        Assert.Null(second.Current.Board);
        gated.Open();
        await Bounded(start);
        Assert.Equal(SessionPhase.Ready, second.Current.Phase);
    }

    /// <summary>The cache, locked by another program for its first <paramref name="times"/> loads.</summary>
    private sealed class LockedCache(IScanCache inner, int times) : IScanCache
    {
        private int left = times;

        public IReadOnlyList<PackageContent> LoadAll()
            => left-- > 0 ? throw new UserDataException("'userdata.db' is locked by another program.", "userdata.db") : inner.LoadAll();

        public void Upsert(IReadOnlyList<PackageContent> contents) => inner.Upsert(contents);

        public void Remove(IReadOnlyCollection<string> paths) => inner.Remove(paths);
    }

    [Fact]
    public async Task A_locked_file_when_the_cache_is_read_can_be_retried()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("pkg");
        (await StartedAsync(lib)).Dispose();
        var session = NewSession(wrapCache: c => new LockedCache(c, 2));

        await Bounded(session.StartAsync());

        Assert.Equal(SessionPhase.Failed, session.Current.Phase);
        Assert.True(session.Current.CanRetry);
        await Bounded(session.RescanAsync(false));
        Assert.Equal(SessionPhase.Ready, session.Current.Phase);
    }

    [Fact]
    public async Task F5_keeps_the_wall_and_says_it_is_scanning()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("pkg");
        var session = await StartedAsync(NewSession(useGate: true), lib);
        var board = session.Current.Board;
        gated!.Close();

        var run = session.RescanAsync(true);
        await Until(() => gated.Waiting > 0);

        Assert.Equal(SessionPhase.Ready, session.Current.Phase);
        Assert.True(session.Current.IsScanning);
        Assert.Same(board, session.Current.Board);
        gated.Open();
        await Bounded(run);
        Assert.False(session.Current.IsScanning);
        Assert.NotSame(board, session.Current.Board);
    }

    [Fact]
    public async Task A_request_during_a_run_joins_it()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("pkg");
        var session = await StartedAsync(NewSession(useGate: true), lib);
        var entered = gated!.Entered;
        await Bounded(session.RescanAsync(false));
        var perRun = gated.Entered - entered;
        entered = gated.Entered;
        var start = Views().Count;
        gated.Close();

        var first = session.RescanAsync(false);
        await Until(() => gated.Waiting > 0);
        var second = session.RescanAsync(false);
        await Task.Delay(100);
        gated.Open();
        await Bounded(Task.WhenAll(first, second));

        Assert.Equal(perRun, gated.Entered - entered);
        Assert.Single(Views().Skip(start), v => !v.IsScanning);
        Assert.Equal(SessionPhase.Ready, session.Current.Phase);
    }

    [Fact]
    public async Task A_failed_rescan_keeps_the_last_board()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("pkg");
        var reader = new BreakableReader(machine.Paths.OfficialPath);
        var session = await StartedAsync(NewSession(reader: reader), lib);
        var board = session.Current.Board;
        reader.Broken = true;

        await Bounded(session.RescanAsync(true));

        Assert.Equal(SessionPhase.Ready, session.Current.Phase);
        Assert.Same(board, session.Current.Board);
        Assert.False(session.Current.IsScanning);
        Assert.Equal($"The scan failed: {BreakableReader.Message}", session.Current.Error);
    }

    [Fact]
    public async Task A_card_change_after_a_failed_rescan_builds_on_the_last_completed_board()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("pkg");
        var reader = new BreakableReader(machine.Paths.OfficialPath);
        var session = await StartedAsync(NewSession(reader: reader), lib);
        machine.AddPackage("fresh");
        reader.Broken = true;
        await Bounded(session.RescanAsync(true));
        Assert.Equal(SessionPhase.Ready, session.Current.Phase);

        Assert.Null(await Bounded(session.SwitchCardAsync(CardRef.Of(CardOf(session.Current, "pkg")))));

        var board = session.Current.Board!;
        Assert.Equal(CardState.On, CardOf(session.Current, "pkg").State);
        Assert.Null(board.CardOf(PackageKey.Folder(new PackageName("fresh"))));
    }

    [Fact]
    public async Task A_card_change_during_a_scan_is_kept()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        var session = NewSession(useGate: true);
        await StartedAsync(session, lib);
        var card = CardRef.Of(CardOf(session.Current, "a"));
        gated!.Close();
        var rescan = session.RescanAsync(false);
        await Until(() => gated.Waiting > 0);
        Assert.True(session.Current.IsScanning);

        Assert.Null(await Bounded(session.SwitchCardAsync(card)));
        Assert.Null(await Bounded(session.RenameAsync(card, "New name")));

        Assert.True(session.Current.IsScanning);
        gated.Open();
        await Bounded(rescan);
        Assert.Equal(CardState.On, CardOf(session.Current, "a").State);
        Assert.Equal("New name", CardOf(session.Current, "a").Name);
        Assert.Equal("New name", Assert.Single(Reload().Cards).Name);
    }

    [Fact]
    public async Task Progress_is_only_published_without_a_wall()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("pkg");
        var session = await StartedAsync(lib);
        Assert.Contains(Views(), v => v.Progress is not null);
        var seen = Views().Count;

        await Bounded(session.RescanAsync(true));

        Assert.DoesNotContain(Views().Skip(seen), v => v.Progress is not null || v.Phase != SessionPhase.Ready);
    }

    [Fact]
    public async Task Switching_a_card_analyses_nothing()
    {
        var session = await AirportsStartedAsync();
        var airports = session.Airports;

        Assert.Null(await Bounded(session.SwitchCardAsync(CardRef.Of(CardOf(session.Current, "eham-x")))));

        Assert.Same(airports, session.Airports);
    }

    [Fact]
    public async Task A_scan_that_finds_nothing_new_analyses_nothing()
    {
        var session = await AirportsStartedAsync();
        var airports = session.Airports;

        await Bounded(session.RescanAsync(true));

        Assert.Same(airports, session.Airports);
    }

    [Fact]
    public async Task A_deleted_package_keeps_its_airport_until_it_is_removed()
    {
        var session = await AirportsStartedAsync();
        DeletePackage("ehrd-x");

        await Bounded(session.RescanAsync(false));

        Assert.Contains(Code("EHRD"), session.Airports.Keys);
        Assert.Null(await Bounded(session.RemoveAsync(CardRef.Of(CardOf(session.Current, "ehrd-x")), Pkg("ehrd-x"))));
        Assert.DoesNotContain(Code("EHRD"), session.Airports.Keys);
    }

    /// <summary>The real reader, except that the Package named by <see cref="BrokenPackage"/> throws.</summary>
    private sealed class OneBrokenReader(string? officialPath) : IPackageContentReader
    {
        private readonly PackageContentReader inner = new(new AirportNames(officialPath));

        public string? BrokenPackage { get; set; }

        public ChangeMarker? ReadMarker(string packagePath)
            => Path.GetFileName(packagePath) == BrokenPackage ? throw new InvalidOperationException("broke") : inner.ReadMarker(packagePath);

        public PackageContent? Read(ScanTarget target, ChangeMarker marker) => inner.Read(target, marker);
    }

    [Fact]
    public async Task What_a_failed_scan_read_is_shown_by_the_next_one()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        machine.AddPackage("b");
        var reader = new OneBrokenReader(machine.Paths.OfficialPath);
        var session = await StartedAsync(NewSession(reader: reader), lib);
        File.WriteAllText(Path.Combine(lib, "a", "manifest.json"), """{"title":"a","content_type":"SCENERY","package_version":"2.0.0"}""");
        reader.BrokenPackage = "b";
        await Bounded(session.RescanAsync(false));
        Assert.Contains("broke", session.Current.Error);
        reader.BrokenPackage = null;

        await Bounded(session.RescanAsync(false));

        Assert.Equal("2.0.0", CardOf(session.Current, "a").Packages.Single().Version);
    }

    /// <summary>The real reader, except that every marker read throws while <see cref="Broken"/> is set.</summary>
    private sealed class BreakableReader(string? officialPath) : IPackageContentReader
    {
        public const string Message = "the reader broke";

        private readonly PackageContentReader inner = new(new AirportNames(officialPath));

        public volatile bool Broken;

        public ChangeMarker? ReadMarker(string packagePath) => Broken ? throw new InvalidOperationException(Message) : inner.ReadMarker(packagePath);

        public PackageContent? Read(ScanTarget target, ChangeMarker marker) => inner.Read(target, marker);
    }

    [Fact]
    public async Task A_located_install_without_community_asks_for_the_packages_root()
    {
        var broken = new SimPaths(null, machine.PackagesRoot, Path.Combine(machine.PackagesRoot, "Missing"), null);
        var first = NewSession(locate: () => broken);
        await Bounded(first.StartAsync());
        Assert.Equal(SessionPhase.NeedsPackagesRoot, first.Current.Phase);

        machine.SeedLibrary(machine.AddLibrary());
        var later = NewSession(locate: () => broken);
        await Bounded(later.StartAsync());

        Assert.Equal(SessionPhase.Failed, later.Current.Phase);
        Assert.Contains(broken.CommunityPath, later.Current.Error);
        Assert.Equal($"The MSFS 2020 install points to {broken.PackagesPath}, but {broken.CommunityPath} does not exist.", later.Current.Error);
    }

    [Fact]
    public async Task A_failed_save_is_retried_by_the_next_step()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("pkg");
        var session = NewSession(flakyStore: true);
        await Bounded(session.StartAsync());
        await Bounded(session.CompleteFirstRunAsync(Libraries(lib)));
        machine.AddPackage("fresh");
        store!.ArmSaveFailure(new UserDataException("disk full", machine.DatabaseFile));

        await Bounded(session.RescanAsync(false));

        Assert.NotNull(session.Current.Error);

        await Bounded(session.RescanAsync(false));

        // The card the failed save made is saved by the next step.
        Assert.Null(session.Current.Error);
        Assert.NotNull(Reload().FindCard(CardOf(session.Current, "fresh").Id));
    }

    [Fact]
    public async Task A_link_removed_outside_the_app_turns_the_card_off()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("pkg");
        machine.Link("pkg");
        var session = await StartedAsync(lib);
        Assert.Equal(CardState.On, CardOf(session.Current, "pkg").State);

        machine.Unlink("pkg");
        await Bounded(session.RescanAsync(false));

        Assert.Equal(CardState.Off, CardOf(session.Current, "pkg").State);
        Assert.Null(LinkTarget("pkg"));
        Assert.Null(session.Current.Error);
    }

    [Fact]
    public async Task A_package_in_an_unreachable_library_is_not_found()
    {
        var one = machine.AddLibrary("LibOne");
        var two = machine.AddLibrary("LibTwo");
        machine.AddPackage("one", "LibOne");
        machine.AddPackage("two", "LibTwo");
        var session = await StartedAsync(one, two);

        Directory.Move(two, two + "-away");
        await Bounded(session.RescanAsync(false));

        Assert.Equal(SessionPhase.Ready, session.Current.Phase);
        Assert.Equal(Presence.NotFound, CardOf(session.Current, "two").Packages.Single().Presence);
        Assert.Equal(Presence.Found, CardOf(session.Current, "one").Packages.Single().Presence);
    }

    [Fact]
    public async Task A_locked_database_keeps_the_wall_and_reports_the_file()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("pkg");
        var session = await StartedAsync(lib);
        var board = session.Current.Board;
        machine.Link("pkg");

        using (var locker = HoldWriteLock())
        {
            await Bounded(session.RescanAsync(false));

            Assert.Contains(machine.DatabaseFile, session.Current.Error);
            Assert.Equal(SessionPhase.Ready, session.Current.Phase);
            Assert.Same(board, session.Current.Board);
        }

        await Bounded(session.RescanAsync(false));

        Assert.Null(session.Current.Error);
        Assert.Equal(CardState.On, CardOf(session.Current, "pkg").State);
    }

    [Fact]
    public async Task Nothing_outside_the_database_changes()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        machine.AddPackage("b");
        machine.Link("a");
        machine.Link("b");
        machine.WriteGsx("eham.ini");
        var gsx = machine.ListGsx();
        var session = await StartedAsync(lib);
        for (var i = 0; i < 3; i++)
            await Bounded(session.RescanAsync(i == 2));

        var before = machine.ListCommunity();
        machine.Unlink("b");
        var expected = machine.ListCommunity();
        await Bounded(session.RescanAsync(false));

        Assert.Equal(before.Count - 1, expected.Count);
        Assert.Equal(expected, machine.ListCommunity());
        Assert.Equal(gsx, machine.ListGsx());
    }

    [Fact]
    public async Task A_scan_repoints_a_link_to_a_moved_package()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("foo");
        machine.AddPackage("foo", "Old");
        machine.Link("foo", "Old");
        DeletePackage("foo", "Old");

        var session = await StartedAsync(lib);

        AssertLinkedTo("foo", "Lib");
        Assert.Equal(CardState.On, CardOf(session.Current, "foo").State);
        Assert.Null(session.Current.Error);
    }

    [Fact]
    public async Task A_link_to_a_package_moved_while_the_app_runs_is_repointed_at_the_next_scan()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        machine.AddPackage("a");
        var session = await StartedAsync(lib, lib2);
        Assert.Equal(CardState.Off, CardOf(session.Current, "a").State);

        // Another tool links the add-on, and it is moved before the app sees the link.
        machine.Link("a");
        machine.MovePackage("a", "Lib", "Lib2");
        await Bounded(session.RescanAsync(false));

        AssertLinkedTo("a", "Lib2");
        Assert.Equal(CardState.On, CardOf(session.Current, "a").State);
    }

    [Fact]
    public async Task First_run_repairs_a_link_to_a_moved_add_on()
    {
        var (lib, lib2) = MovedAddOn();

        var session = await StartedAsync(lib, lib2);

        AssertLinkedTo("a", "Lib2");
        Assert.Null(session.Current.Error);
    }

    [Fact]
    public async Task A_scan_while_the_sim_runs_repairs_nothing_and_shows_no_line()
    {
        var (lib, lib2) = MovedAddOn();
        var sim = new ToggleSim { Running = true };
        var session = await StartedAsync(NewSession(sim: sim), lib, lib2);

        AssertLinkedTo("a", "Lib");
        Assert.Null(session.Current.Error);
        Assert.Empty(BannerText.Lines(null, session.Current.Error));

        sim.Running = false;
        await Bounded(session.RescanAsync(false));

        AssertLinkedTo("a", "Lib2");
        Assert.Null(session.Current.Error);
        Assert.Equal(CardState.On, CardOf(session.Current, "a").State);
    }

    [Fact]
    public async Task A_failed_repair_shows_the_error_line()
    {
        var (lib, lib2) = MovedAddOn();

        var session = await StartedAsync(NewSession(linkFs: new FailingLinks(lib2)), lib, lib2);

        Assert.Equal($"1 link could not be repaired: {FailingLinks.Message}", session.Current.Error);
        Assert.Equal(SessionPhase.Ready, session.Current.Phase);
    }

    [Fact]
    public async Task Several_failed_repairs_are_counted()
    {
        var (lib, lib2) = MovedAddOn("a");
        machine.AddPackage("b");
        machine.Link("b");
        machine.MovePackage("b", "Lib", "Lib2");

        var session = await StartedAsync(NewSession(linkFs: new FailingLinks(lib2)), lib, lib2);

        Assert.Equal($"2 links could not be repaired: {FailingLinks.Message}", session.Current.Error);
    }

    [Fact]
    public async Task A_link_repaired_at_the_discovery_shows_on_the_board_after_the_scan()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        machine.AddPackage("a");
        machine.Link("a");
        (await StartedAsync(lib, lib2)).Dispose();
        machine.MovePackage("a", "Lib", "Lib2");

        var second = NewSession(useGate: true);
        gated!.Close();
        var start = second.StartAsync();
        await Until(() => gated.Waiting > 0);

        AssertLinkedTo("a", "Lib2");
        Assert.True(second.Current.IsScanning);
        gated.Open();
        await Bounded(start);
        Assert.Equal(CardState.On, CardOf(second.Current, "a").State);
    }

    [Fact]
    public async Task While_the_sim_runs_a_removed_link_turns_the_card_off()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        machine.Link("a");
        var sim = new ToggleSim();
        var session = await StartedAsync(NewSession(sim: sim), lib);
        sim.Running = true;
        machine.Unlink("a");

        await Bounded(session.RescanAsync(false));

        Assert.Equal(CardState.Off, CardOf(session.Current, "a").State);
        Assert.Null(LinkTarget("a"));
    }

    [Fact]
    public async Task A_repair_during_the_first_scan_leaves_the_phase_at_scanning()
    {
        var (lib, lib2) = MovedAddOn();
        var session = NewSession(useGate: true);
        await Bounded(session.StartAsync());
        gated!.Close();

        var first = session.CompleteFirstRunAsync(Libraries(lib, lib2));
        await Until(() => gated.Waiting > 0);

        AssertLinkedTo("a", "Lib2");
        Assert.Equal(SessionPhase.Scanning, session.Current.Phase);
        Assert.DoesNotContain(Views(), v => v.Board is not null);
        gated.Open();
        await Bounded(first);
        Assert.Equal(SessionPhase.Ready, session.Current.Phase);
        Assert.NotNull(session.Current.Board);
    }



    [Fact]
    public async Task Switching_a_card_links_it_and_the_wall_shows_it_at_once()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        var session = await StartedAsync(lib);
        var card = CardOf(session.Current, "a");
        Assert.Equal(CardState.Off, card.State);

        var message = await Bounded(session.SwitchCardAsync(CardRef.Of(card)));

        Assert.Null(message);
        AssertLinkedTo("a", "Lib");
        Assert.Equal(CardState.On, CardOf(session.Current, "a").State);
    }

    [Fact]
    public async Task An_own_change_is_not_undone_by_the_next_discovery()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        var session = await StartedAsync(lib);
        await Bounded(session.SwitchCardAsync(CardRef.Of(CardOf(session.Current, "a"))));

        await Bounded(session.RescanAsync(true));

        Assert.Equal(CardState.On, CardOf(session.Current, "a").State);
        AssertLinkedTo("a", "Lib");
    }

    [Fact]
    public async Task A_switch_while_the_sim_runs_returns_the_sim_text_and_changes_nothing()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        var sim = new ToggleSim();
        var session = await StartedAsync(NewSession(sim: sim), lib);
        var card = CardRef.Of(CardOf(session.Current, "a"));
        sim.Running = true;

        var message = await Bounded(session.SwitchCardAsync(card));

        Assert.Equal(SimRunningException.Text, message);
        Assert.Empty(machine.ListCommunity());
        Assert.Equal(CardState.Off, CardOf(session.Current, "a").State);
    }

    [Fact]
    public async Task A_copy_gone_before_the_click_shows_the_board_reason()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        var session = await StartedAsync(lib);
        var card = CardOf(session.Current, "a");
        var before = machine.ListCommunity();
        DeletePackage("a");

        var message = await Bounded(session.SwitchCardAsync(CardRef.Of(card)));

        Assert.Equal(FolderGone, message);
        Assert.Equal(before, machine.ListCommunity());
        await Bounded(session.RescanAsync(false));
        var row = session.Current.Board!.Find(card.Id)!.Packages.Single();
        Assert.Equal(Presence.NotFound, row.Presence);
    }

    [Fact]
    public async Task A_failed_link_change_returns_its_message()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        var session = await StartedAsync(NewSession(linkFs: new FailingLinks(lib)), lib);

        var message = await Bounded(session.SwitchCardAsync(CardRef.Of(CardOf(session.Current, "a"))));

        Assert.Equal($"Could not change a: {FailingLinks.Message}", message);
        Assert.Empty(machine.ListCommunity());
    }

    [Fact]
    public async Task Several_failed_link_changes_return_the_count_and_the_first_message()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        machine.AddPackage("b");
        var session = await StartedAsync(NewSession(linkFs: new FailingLinks(lib)), lib);
        // The user grouped both Packages on one card.
        session.State.SetCard(Pkg("b"), CardOf(session.Current, "a").Id);
        session.State.RemoveEmptyCards();
        await Bounded(session.RescanAsync(false));
        var card = CardOf(session.Current, "a");
        Assert.Equal(2, card.Packages.Count);

        var message = await Bounded(session.SwitchCardAsync(CardRef.Of(card)));

        Assert.Equal($"2 packages could not be changed: {FailingLinks.Message}", message);
    }

    [Fact]
    public async Task A_link_removed_while_the_sim_ran_can_be_switched_back_on_after()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        machine.Link("a");
        var sim = new ToggleSim();
        var session = await StartedAsync(NewSession(sim: sim), lib);
        sim.Running = true;
        machine.Unlink("a");
        await Bounded(session.RescanAsync(false));
        Assert.Equal(CardState.Off, CardOf(session.Current, "a").State);
        sim.Running = false;

        var message = await Bounded(session.SwitchCardAsync(CardRef.Of(CardOf(session.Current, "a"))));
        await Bounded(session.RescanAsync(false));

        Assert.Null(message);
        AssertLinkedTo("a", "Lib");
        Assert.Equal(CardState.On, CardOf(session.Current, "a").State);
    }

    [Fact]
    public async Task A_package_is_on_when_another_tool_links_it()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("foo");
        machine.Link("foo", linkName: "foo-linker");

        var session = await StartedAsync(lib);

        var card = CardOf(session.Current, "foo");
        Assert.Equal(CardState.On, card.State);
        Assert.True(CardSwitch.IsOn(card));

        Assert.Null(await Bounded(session.SwitchCardAsync(CardRef.Of(card))));

        Assert.Empty(machine.ListCommunity());
        Assert.Equal(CardState.Off, CardOf(session.Current, "foo").State);
    }

    [Fact]
    public async Task Switching_on_over_a_taken_name_shows_the_error_and_stays_off()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("foo");
        var taken = Directory.CreateDirectory(Path.Combine(machine.Community, "foo")).FullName;
        var session = await StartedAsync(lib);
        Assert.Equal(CardState.Off, CardOf(session.Current, "foo").State);

        var message = await Bounded(session.SwitchCardAsync(CardRef.Of(CardOf(session.Current, "foo"))));

        Assert.Equal($"Could not change foo: '{taken}' already exists.", message);
        Assert.Equal(CardState.Off, CardOf(session.Current, "foo").State);
        Assert.Null(LinkTarget("foo"));
    }

    [Fact]
    public async Task Removing_a_not_found_package_deletes_its_broken_link()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("foo");
        machine.Link("foo");
        var session = await StartedAsync(lib);
        var card = CardOf(session.Current, "foo");
        DeletePackage("foo");
        await Bounded(session.RescanAsync(false));
        Assert.Equal(Presence.NotFound, CardOf(session.Current, "foo").Packages.Single().Presence);

        var message = await Bounded(session.RemoveAsync(CardRef.Of(card), Pkg("foo")));

        Assert.Null(message);
        Assert.Empty(machine.ListCommunity());
        Assert.Null(session.Current.Board!.CardOf(Pkg("foo")));
    }

    [Fact]
    public async Task A_start_with_no_libraries_is_first_run()
    {
        machine.AddLibrary();
        machine.AddPackage("foo");
        machine.Link("foo");
        var session = NewSession();

        await Bounded(session.StartAsync());

        Assert.Equal(SessionPhase.FirstRun, session.Current.Phase);
        Assert.Empty(session.State.Libraries);
    }

    [Fact]
    public async Task Remove_forgets_a_not_found_package_and_its_card()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        var session = await StartedAsync(lib);
        var card = CardOf(session.Current, "a");
        DeletePackage("a");
        await Bounded(session.RescanAsync(false));

        var message = await Bounded(session.RemoveAsync(CardRef.Of(card), Pkg("a")));

        Assert.Null(message);
        Assert.Null(session.Current.Board!.CardOf(Pkg("a")));
        Assert.Empty(Reload().Cards);
        Assert.Empty(Reload().Packages);
    }

    [Fact]
    public async Task Remove_while_the_sim_runs_returns_the_sim_text()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        var sim = new ToggleSim();
        var session = await StartedAsync(NewSession(sim: sim), lib);
        var card = CardOf(session.Current, "a");
        DeletePackage("a");
        await Bounded(session.RescanAsync(false));
        sim.Running = true;

        var message = await Bounded(session.RemoveAsync(CardRef.Of(card), Pkg("a")));

        Assert.Equal(SimRunningException.Text, message);
        Assert.NotNull(session.Current.Board!.CardOf(Pkg("a")));
    }

    /// <summary>The real reader, except that the named Packages read as Scenery with a BGL file holding one airport record each.</summary>
    internal sealed class AirportReader(string? officialPath, params (string Package, string Code, string Name)[] airports) : IPackageContentReader
    {
        private readonly PackageContentReader inner = new(new AirportNames(officialPath));

        public ChangeMarker? ReadMarker(string packagePath) => inner.ReadMarker(packagePath);

        public PackageContent? Read(ScanTarget target, ChangeMarker marker)
        {
            var content = inner.Read(target, marker);
            return content is null || Find(target.Name.Value) is not { } airport
                ? content
                : content with { HasBgl = true, Airports = [new AirportRecord(Code(airport.Code), airport.Name, new GeoPoint(52, 4))] };
        }

        private (string Package, string Code, string Name)? Find(string package)
            => airports.Where(a => string.Equals(a.Package, package, StringComparison.OrdinalIgnoreCase)).Cast<(string, string, string)?>().FirstOrDefault();
    }

    private static AirportCode Code(string value) => AirportCode.TryParse(value, out var code) ? code : throw new ArgumentException(value);

    /// <summary>A started session over two Scenery cards on Airports: <c>eham-x</c> (EHAM Amsterdam Schiphol) and <c>ehrd-x</c> (EHRD Rotterdam).</summary>
    private async Task<AppSession> AirportsStartedAsync()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("eham-x");
        machine.AddPackage("ehrd-x");
        var reader = new AirportReader(machine.Paths.OfficialPath, ("eham-x", "EHAM", "Amsterdam Schiphol"), ("ehrd-x", "EHRD", "Rotterdam"));
        return await StartedAsync(NewSession(reader: reader), lib);
    }

    /// <summary>Every edit as one call on a stored card, by name for the theories below; each is one the card can take when nothing refuses it.</summary>
    private static readonly Dictionary<string, Func<AppSession, CardRef, Task<string?>>> EditCalls = new()
    {
        ["Rename"] = (session, card) => session.RenameAsync(card, "Home"),
        ["SetImage"] = (session, card) => session.SetImageAsync(card, typeof(AppSession).Assembly.Location), // any file that exists
        ["AddCode"] = async (session, card) => (await session.AddCodeAsync(card, "EHGG")).Message,
        ["RemoveCode"] = (session, card) => session.RemoveCodeAsync(card, Code("EHAM")),
        ["Split"] = (session, card) => session.SplitAsync(card, Pkg("ehrd-x")),
        ["Merge"] = (session, card) => session.MergeAsync(card, CardRef.Of(CardOf(session.Current, "ehle-x"))),
        ["MoveToSection"] = (session, card) => session.MoveToSectionAsync(card, Category.Other),
    };

    public static TheoryData<string> Edits => [.. EditCalls.Keys];

    /// <summary>
    /// A started session (with the flaky store) whose stored card holds <c>eham-x</c> and <c>ehrd-x</c> (EHAM and EHRD, merged), so every
    /// call in <see cref="EditCalls"/> can be made on it, next to the Scenery card of <c>ehle-x</c> (EHLE) to merge it into.
    /// </summary>
    private async Task<(AppSession Session, CardRef Card)> EditableAsync()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("eham-x");
        machine.AddPackage("ehrd-x");
        machine.AddPackage("ehle-x");
        var reader = new AirportReader(
            machine.Paths.OfficialPath, ("eham-x", "EHAM", "Amsterdam Schiphol"), ("ehrd-x", "EHRD", "Rotterdam"), ("ehle-x", "EHLE", "Lelystad"));
        var session = await StartedAsync(NewSession(flakyStore: true, reader: reader), lib);
        var card = CardRef.Of(CardOf(session.Current, "eham-x"));
        Assert.Null(await Bounded(session.MergeAsync(CardRef.Of(CardOf(session.Current, "ehrd-x")), card)));
        return (session, card);
    }

    /// <summary>The stored cards and the Packages on each, as text to compare.</summary>
    private static IReadOnlyList<string> CardsOf(UserState state)
        => [.. state.Cards.Select(c =>
            $"{c.Id}|{c.Section}|{c.Name}|{c.ImagePath}|{string.Join(",", c.Codes.Select(x => x.Value))}|{string.Join(",", state.PackagesOn(c.Id))}")];

    [Fact]
    public async Task Rename_saves_the_name_and_the_wall_shows_it_at_once()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        var session = await StartedAsync(lib);
        var card = CardOf(session.Current, "a");

        var message = await Bounded(session.RenameAsync(CardRef.Of(card), "Home"));

        Assert.Null(message);
        Assert.Equal("Home", CardOf(session.Current, "a").Name);
        Assert.Equal("Home", Reload().FindCard(card.Id)!.Name);
    }

    [Theory]
    [MemberData(nameof(Edits))]
    public async Task A_locked_database_refuses_every_edit_and_changes_nothing(string edit)
    {
        var (session, card) = await EditableAsync();
        var before = CardsOf(Reload());
        store!.FailBeginCall = store.BeginCalls + 1;

        var message = await Bounded(EditCalls[edit](session, card));

        Assert.Contains("userdata.db", message);
        Assert.Equal(before, CardsOf(Reload()));
    }

    [Theory]
    [MemberData(nameof(Edits))]
    public async Task Every_edit_of_a_card_that_is_gone_returns_the_gone_text(string edit)
    {
        var (session, _) = await EditableAsync();
        var before = CardsOf(Reload());

        var message = await Bounded(EditCalls[edit](session, new CardRef(999)));

        Assert.Equal(AppSession.CardGoneText, message);
        Assert.Equal(before, CardsOf(Reload()));
    }

    [Fact]
    public async Task An_edit_of_a_card_the_state_no_longer_has_returns_the_gone_text()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        var session = await StartedAsync(lib);
        var card = CardRef.Of(CardOf(session.Current, "a"));
        session.State.Cards.RemoveAll(c => c.Id == card.Id);

        var message = await Bounded(session.RenameAsync(card, "Home"));

        Assert.Equal(AppSession.CardGoneText, message);
    }

    [Fact]
    public async Task An_edit_on_a_disposed_session_returns_a_message_instead_of_success()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        var session = await StartedAsync(lib);
        var card = CardRef.Of(CardOf(session.Current, "a"));
        session.Dispose();

        var message = await Bounded(session.RenameAsync(card, "Home"));

        Assert.NotNull(message);
    }

    [Fact]
    public async Task A_merge_with_a_card_that_is_gone_returns_the_gone_text()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        var session = await StartedAsync(lib);
        var before = CardsOf(Reload());

        var message = await Bounded(session.MergeAsync(CardRef.Of(CardOf(session.Current, "a")), new CardRef(999)));

        Assert.Equal(AppSession.CardGoneText, message);
        Assert.Equal(before, CardsOf(Reload()));
    }

    [Fact]
    public async Task A_card_dropped_on_a_built_in_aircraft_is_put_on_it_until_unlinked()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("panel", contentType: "AIRCRAFT");
        machine.AddBuiltInAircraft("asobo-aircraft-c152", "Asobo_C152");
        var session = await StartedAsync(lib);
        var card = CardRef.Of(CardOf(session.Current, "panel"));
        var builtIn = Assert.Single(session.Current.Board!.Cards, c => !c.IsStored);

        Assert.Null(await Bounded(session.MergeAsync(card, CardRef.Of(builtIn))));

        Assert.Equal("asobo-aircraft-c152", Reload().FindCard(card.Id)!.BuiltIn);
        Assert.Equal("asobo-aircraft-c152", Assert.Single(session.Current.Board!.Cards).LinkedBuiltIn!.Name.Value);

        Assert.Null(await Bounded(session.UnlinkBuiltInAsync(card)));

        Assert.Null(Reload().FindCard(card.Id)!.BuiltIn);
        Assert.Equal(2, session.Current.Board!.Cards.Count);
    }

    [Fact]
    public async Task A_built_in_aircraft_keeps_its_name_image_and_tags_and_gives_them_back()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        machine.AddBuiltInAircraft("asobo-aircraft-c152", "Asobo_C152");
        var session = await StartedAsync(lib);
        Card BuiltIn() => Assert.Single(session.Current.Board!.Cards, c => !c.IsStored);
        var card = CardRef.Of(BuiltIn());
        var automatic = BuiltIn().Name;
        var image = Path.GetTempFileName();

        Assert.Null(await Bounded(session.RenameAsync(card, "Trainer")));
        Assert.Null(await Bounded(session.SetImageAsync(card, image)));
        Assert.Null(await Bounded(session.AddTagAsync(card, "school")));
        File.Delete(image);

        Assert.Equal(("Trainer", "school", card.Id), (BuiltIn().Name, Assert.Single(BuiltIn().Tags), BuiltIn().Id));
        Assert.Empty(session.Current.Board!.HiddenTags);
        var stored = Assert.IsType<CardRecord>(Reload().BuiltInCard("asobo-aircraft-c152"));
        Assert.Equal(("Trainer", BuiltIn().ImagePath), (stored.Name, stored.ImagePath));
        Assert.True(File.Exists(stored.ImagePath));

        Assert.NotNull(await Bounded(session.SetImageAsync(card, image)));
        Assert.Null(await Bounded(session.RenameAsync(card, null)));
        Assert.Null(await Bounded(session.SetImageAsync(card, null)));
        Assert.Null(await Bounded(session.RemoveTagAsync(card, "school")));

        Assert.Equal(automatic, BuiltIn().Name);
        Assert.Empty(BuiltIn().Tags);
        Assert.Null(Reload().BuiltInCard("asobo-aircraft-c152"));
    }

    [Fact]
    public async Task A_card_dropped_on_a_renamed_built_in_aircraft_takes_its_name()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("panel", contentType: "AIRCRAFT");
        machine.AddBuiltInAircraft("asobo-aircraft-c152", "Asobo_C152");
        var session = await StartedAsync(lib);
        var builtIn = CardRef.Of(Assert.Single(session.Current.Board!.Cards, c => !c.IsStored));
        await Bounded(session.RenameAsync(builtIn, "Trainer"));

        Assert.Null(await Bounded(session.MergeAsync(CardRef.Of(CardOf(session.Current, "panel")), builtIn)));

        var card = Assert.Single(session.Current.Board!.Cards);
        Assert.Equal(("Trainer", true, 1), (card.Name, card.IsStored, card.Packages.Count));
        Assert.Single(Reload().Cards);
    }

    [Fact]
    public async Task Merging_a_card_into_itself_returns_a_message_and_throws_nothing()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        var session = await StartedAsync(lib);
        var card = CardRef.Of(CardOf(session.Current, "a"));

        var message = await Bounded(session.MergeAsync(card, card));

        // The ArgumentException's text, without its " (Parameter 'target')" suffix.
        Assert.Equal("A card cannot be merged into itself.", message);
    }

    [Fact]
    public async Task AddCode_returns_the_outcome_and_a_taken_code_names_the_holder()
    {
        var session = await AirportsStartedAsync();

        var added = await Bounded(session.AddCodeAsync(CardRef.Of(CardOf(session.Current, "eham-x")), "EHLE"));
        var taken = await Bounded(session.AddCodeAsync(CardRef.Of(CardOf(session.Current, "ehrd-x")), "EHLE"));

        Assert.Equal((new CodeOutcome(CodeResult.Added), (string?)null), added);
        Assert.Null(taken.Message);
        Assert.Equal(CodeResult.Taken, taken.Outcome!.Result);
        Assert.Equal(CardOf(session.Current, "eham-x").Name, taken.Outcome.HolderName);
        Assert.Contains(Code("EHLE"), CardOf(session.Current, "eham-x").Codes);
    }

    [Fact]
    public async Task Split_works_while_the_sim_runs()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        machine.AddPackage("b");
        var sim = new ToggleSim();
        var session = await StartedAsync(NewSession(sim: sim), lib);
        var a = CardRef.Of(CardOf(session.Current, "a"));
        Assert.Null(await Bounded(session.MergeAsync(CardRef.Of(CardOf(session.Current, "b")), a)));
        Assert.Single(session.Current.Board!.Cards);
        sim.Running = true;

        var message = await Bounded(session.SplitAsync(a, Pkg("b")));

        Assert.Null(message);
        Assert.Equal(2, session.Current.Board!.Cards.Count);
        Assert.NotEqual(CardOf(session.Current, "a").Id, CardOf(session.Current, "b").Id);
    }

    [Fact]
    public async Task Moving_to_a_section_puts_the_card_on_its_tab()
    {
        var session = await AirportsStartedAsync();

        var message = await Bounded(session.MoveToSectionAsync(CardRef.Of(CardOf(session.Current, "eham-x")), Category.Other));

        Assert.Null(message);
        var card = CardOf(session.Current, "eham-x");
        Assert.Equal((Category.Other, CardTab.Other), (card.Section, card.Tab));
        Assert.Empty(card.Codes);
    }

    [Fact]
    public async Task SetImage_keeps_a_copy_and_a_file_that_cannot_be_read_changes_nothing()
    {
        var session = await AirportsStartedAsync();
        var card = CardRef.Of(CardOf(session.Current, "eham-x"));
        var file = Path.Combine(machine.Root, "home.png");
        File.WriteAllBytes(file, [1, 2, 3]);

        Assert.Null(await Bounded(session.SetImageAsync(card, file)));
        File.Delete(file);

        var copy = CardOf(session.Current, "eham-x").ImagePath!;
        Assert.Equal(Path.Combine(Path.GetDirectoryName(machine.DatabaseFile)!, "images"), Path.GetDirectoryName(copy));
        Assert.Equal([1, 2, 3], File.ReadAllBytes(copy));

        Assert.NotNull(await Bounded(session.SetImageAsync(card, file)));
        Assert.Equal(copy, CardOf(session.Current, "eham-x").ImagePath);

        Assert.Null(await Bounded(session.SetImageAsync(card, null)));
        Assert.Null(CardOf(session.Current, "eham-x").ImagePath);
    }

    [Fact]
    public async Task Startup_copies_an_image_chosen_before_copies_were_kept_and_leaves_one_that_is_gone()
    {
        var first = await AirportsStartedAsync();
        var file = Path.Combine(machine.Root, "home.png");
        var gone = Path.Combine(machine.Root, "gone.png");
        File.WriteAllBytes(file, [1, 2, 3]);
        first.Dispose();
        using (var database = UserDataDatabase.Open(machine.DatabaseFile, UserDataAccess.Full))
        {
            var store = new SqliteUserStateStore(database);
            var state = store.Load();
            state.CardOf(Pkg("eham-x"))!.ImagePath = file;
            state.CardOf(Pkg("ehrd-x"))!.ImagePath = gone;
            store.Save(state);
        }

        var session = NewSession();
        await Bounded(session.StartAsync());
        File.Delete(file);

        var copy = CardOf(session.Current, "eham-x").ImagePath!;
        Assert.Equal([1, 2, 3], File.ReadAllBytes(copy));
        Assert.Contains(Reload().Cards, c => c.ImagePath == copy);
        Assert.Equal(gone, CardOf(session.Current, "ehrd-x").ImagePath);
    }

    [Fact]
    public async Task RemoveCode_reaches_the_editor()
    {
        var session = await AirportsStartedAsync();
        var card = CardRef.Of(CardOf(session.Current, "eham-x"));

        Assert.Null(await Bounded(session.RemoveCodeAsync(card, Code("EHAM"))));
        Assert.Empty(CardOf(session.Current, "eham-x").Codes);
    }

    [Fact]
    public async Task Airports_lists_the_known_airports_after_discovery()
    {
        var session = NewSession(reader: new AirportReader(machine.Paths.OfficialPath, ("eham-x", "EHAM", "Amsterdam Schiphol"), ("ehrd-x", "EHRD", "Rotterdam")));
        Assert.Empty(session.Airports);
        var lib = machine.AddLibrary();
        machine.AddPackage("eham-x");
        machine.AddPackage("ehrd-x");

        await StartedAsync(session, lib);

        Assert.Equal("Amsterdam Schiphol", session.Airports[Code("EHAM")].Name);
        Assert.Equal("Rotterdam", session.Airports[Code("EHRD")].Name);
    }

    /// <summary>A second, unpooled connection holding the write lock of the user database until it is disposed.</summary>
    private LockHolder HoldWriteLock() => new(machine.DatabaseFile);

    private sealed class LockHolder : IDisposable
    {
        private readonly SqliteConnection connection;

        public LockHolder(string file)
        {
            connection = new SqliteConnection($"Data Source={file};Pooling=False");
            connection.Open();
            Run("BEGIN IMMEDIATE");
        }

        public void Dispose()
        {
            Run("ROLLBACK");
            connection.Dispose();
        }

        private void Run(string sql)
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }
    }

    private const string FolderGone = "Could not change a: its folder is gone. Press F5 to rescan.";

    [Fact]
    public async Task Using_another_copy_shows_it_as_the_one_in_use()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        machine.AddPackage("a");
        var other = machine.AddPackage("a", "Lib2");
        machine.Link("a");
        var session = await StartedAsync(lib, lib2);
        var card = CardOf(session.Current, "a");

        var message = await Bounded(session.UseCopyAsync(CardRef.Of(card), new PackageName("a"), other));

        Assert.Null(message);
        var after = session.Current.Board!.Find(card.Id)!;
        Assert.Equal(other, Assert.Single(after.Packages).Path, ignoreCase: true);
        Assert.Equal(CardState.On, after.State);
    }

    [Fact]
    public async Task Using_a_copy_whose_folder_is_gone_is_refused_with_a_message()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        machine.AddPackage("a");
        var other = machine.AddPackage("a", "Lib2");
        machine.Link("a");
        var session = await StartedAsync(lib, lib2);
        var card = CardOf(session.Current, "a");
        var before = machine.ListCommunity();
        DeletePackage("a", "Lib2");

        var message = await Bounded(session.UseCopyAsync(CardRef.Of(card), new PackageName("a"), other));

        Assert.Equal(FolderGone, message);
        Assert.Equal(before, machine.ListCommunity());
    }

    private void WriteJunkDatabase() => File.WriteAllBytes(machine.DatabaseFile, Enumerable.Repeat((byte)0x5A, 4096).ToArray());

    private sealed class DamagedCache(string file) : IScanCache
    {
        public IReadOnlyList<PackageContent> LoadAll() => throw new UserDataException("damaged page", file, isDamaged: true);

        public void Upsert(IReadOnlyList<PackageContent> contents)
        {
        }

        public void Remove(IReadOnlyCollection<string> paths)
        {
        }
    }

    /// <summary>A stored Library, then a session whose first scan meets damage; only its first services are damaged.</summary>
    private async Task<AppSession> DamagedByTheFirstScanAsync()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        machine.Link("a");
        (await StartedAsync(lib)).Dispose();
        var opened = 0;
        var session = new AppSession(() =>
        {
            var services = AppServices.Open(machine.DatabaseFile);
            services.Sim = new StoppedSim();
            if (opened++ == 0)
                services.WrapCache = _ => new DamagedCache(machine.DatabaseFile);
            return services;
        }, () => machine.Paths, machine.Gsx);
        sessions.Add(session);
        await Bounded(session.StartAsync());
        return session;
    }

    [Fact]
    public async Task A_damaged_file_at_start_offers_its_path()
    {
        WriteJunkDatabase();
        var session = NewSession();

        await Bounded(session.StartAsync());

        Assert.Equal(SessionPhase.Failed, session.Current.Phase);
        Assert.Equal(machine.DatabaseFile, session.Current.DamagedFile);
    }

    [Fact]
    public async Task Damage_met_by_the_first_scan_offers_its_path()
    {
        var session = await DamagedByTheFirstScanAsync();

        Assert.Equal(SessionPhase.Failed, session.Current.Phase);
        Assert.Equal(machine.DatabaseFile, session.Current.DamagedFile);
    }

    [Fact]
    public async Task A_locked_file_offers_nothing()
    {
        UserDataDatabase.Open(machine.DatabaseFile).Dispose();
        using var holder = new SqliteConnection($"Data Source={machine.DatabaseFile};Pooling=False");
        holder.Open();
        using var begin = holder.CreateCommand();
        begin.CommandText = "BEGIN IMMEDIATE";
        begin.ExecuteNonQuery();
        var session = NewSession();

        await Bounded(session.StartAsync());

        Assert.Equal(SessionPhase.Failed, session.Current.Phase);
        Assert.Null(session.Current.DamagedFile);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Deleting_the_damaged_file_goes_to_first_run(bool metByTheScan)
    {
        AppSession session;
        if (metByTheScan)
        {
            session = await DamagedByTheFirstScanAsync();
        }
        else
        {
            machine.AddLibrary();
            machine.AddPackage("a");
            machine.Link("a");
            WriteJunkDatabase();
            session = NewSession();
            await Bounded(session.StartAsync());
        }

        await Bounded(session.DeleteDamagedFileAsync());

        Assert.Equal(SessionPhase.FirstRun, session.Current.Phase);
        Assert.Null(session.Current.DamagedFile);
        Assert.Empty(session.Current.Libraries);
        Assert.Empty(Reload().Libraries);
        AssertLinkedTo("a", "Lib");
    }

    [Fact]
    public async Task A_file_that_cannot_be_deleted_shows_the_error_and_keeps_the_offer()
    {
        WriteJunkDatabase();
        var session = NewSession();
        await Bounded(session.StartAsync());

        using (new FileStream(machine.DatabaseFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            await Bounded(session.DeleteDamagedFileAsync());

        Assert.Equal(SessionPhase.Failed, session.Current.Phase);
        Assert.Contains("cannot be used", session.Current.Error);
        Assert.Equal(machine.DatabaseFile, session.Current.DamagedFile);
    }

    [Fact]
    public async Task Delete_does_nothing_without_a_damaged_file()
    {
        var session = await StartedAsync(machine.AddLibrary());
        var before = session.Current;

        await Bounded(session.DeleteDamagedFileAsync());

        Assert.Same(before, session.Current);
        Assert.Single(Reload().Libraries);
    }
}
