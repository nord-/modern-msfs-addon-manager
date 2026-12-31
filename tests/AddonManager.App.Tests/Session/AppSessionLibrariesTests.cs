using AddonManager.App.Session;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Linking;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using AddonManager.Infrastructure;

namespace AddonManager.App.Tests.Session;

/// <summary>Add and Remove of Libraries in the session (spec 3.1): Add saves the list and scans; Remove saves it and rebuilds the wall without a scan.</summary>
public sealed class AppSessionLibrariesTests : SessionHarness
{

    private static LibraryRoot Section(string path) => new(path);

    /// <summary>
    /// Creates a Package whose content type maps to Other by default, so it gets a card in the Other section:
    /// a Package's section is the mapping of its content type alone (rework spec 3.2), and <c>SCENERY</c> would make it Scenery.
    /// </summary>
    private string AddPackage(string name, string library = "Lib", string contentType = "MISC")
        => machine.AddPackage(name, library, contentType);

    private async Task<AppSession> ReadyAsync(AppSession session, params LibraryRoot[] roots)
    {
        await Bounded(session.StartAsync());
        await Bounded(session.CompleteFirstRunAsync(roots));
        Assert.Equal(SessionPhase.Ready, session.Current.Phase);
        return session;
    }

    /// <summary>Waits for the run the change requests: the change returns with the scan under way.</summary>
    private static async Task<string?> RunAfterAsync(AppSession session, Func<Task<string?>> change)
    {
        var message = await Bounded(change());
        await Until(() => !session.Current.IsScanning);
        return message;
    }

    /// <summary>How many runs started after the first <paramref name="start"/> views: every run says it is scanning first.</summary>
    private int RunsSince(int start)
    {
        var views = Views();
        return Enumerable.Range(start, views.Count - start)
            .Count(i => views[i].IsScanning && (i == 0 || !views[i - 1].IsScanning));
    }

    private static string Fingerprint(UserState state)
        => string.Join("\n", state.Packages.OrderBy(p => p.Key.Value, StringComparer.Ordinal)
                .Select(p => $"{p.Key.Value}|{p.Value.CardId}")
                .Concat(state.Cards.Select(c => $"card {c.Id}|{c.Section}|{c.Name}")));

    /// <summary>The card the user's data puts a Package on; the memo is left out, since a run may refresh it.</summary>
    private static long? CardIdOf(UserState state, string name) => state.Packages[PackageName(name)].CardId;

    private static CardPackage Pack(SessionView view, string name)
        => CardOf(view, name).Packages.Single(p => p.Name.Value == name);

    private static IReadOnlyList<string> Paths(UserState state) => [.. state.Libraries.Select(l => l.Path)];

    private static bool Holds(IEnumerable<LibraryRoot> libraries, params string[] paths)
        => libraries.Select(l => l.Path).SequenceEqual(paths, new PathComparer());

    private sealed class PathComparer : IEqualityComparer<string>
    {
        public bool Equals(string? x, string? y) => PathNormalizer.AreEqual(x ?? "", y ?? "");

        public int GetHashCode(string value) => PathNormalizer.Normalize(value).ToUpperInvariant().GetHashCode();
    }

    [Fact]
    public async Task Add_saves_the_list_changes_nothing_else_and_its_run_scans_the_new_folder()
    {
        var lib = machine.AddLibrary();
        AddPackage("a");
        var lib2 = machine.AddLibrary("Lib2");
        AddPackage("b", "Lib2");
        AddPackage("c", "Lib2");
        var session = await ReadyAsync(NewSession(gateCache: true), Section(lib));
        machine.Link("b", "Lib2");
        var before = Fingerprint(Reload());
        gatedCache!.Close();

        Assert.Null(await Bounded(session.AddLibraryAsync(lib2)));

        await Until(() => gatedCache.Waiting > 0);
        var saved = Reload();
        Assert.True(Holds(saved.Libraries, lib, lib2));
        Assert.Equal(before, Fingerprint(saved));
        Assert.True(session.Current.IsScanning);
        gatedCache.Open();
        await Until(() => !session.Current.IsScanning);

        Assert.True(Pack(session.Current, "b").On);
        var c = Pack(session.Current, "c");
        Assert.False(c.On);
        Assert.NotNull(session.Current.Board!.CardOf(Pkg("c")));
    }

    [Fact]
    public async Task Adding_a_library_keeps_the_wall_until_its_run_completes()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        AddPackage("b", "Lib2");
        var session = await ReadyAsync(NewSession(gateCache: true), Section(lib));
        gatedCache!.Close();

        Assert.Null(await Bounded(session.AddLibraryAsync(lib2)));

        Assert.Equal(SessionPhase.Ready, session.Current.Phase);
        Assert.True(session.Current.IsScanning);
        Assert.Null(session.Current.Board!.CardOf(Pkg("b")));
        gatedCache.Open();
        await Until(() => !session.Current.IsScanning);
        Assert.NotNull(session.Current.Board!.CardOf(Pkg("b")));
    }

    [Fact]
    public async Task A_second_change_during_the_scan_does_nothing_and_starts_no_second_run()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        var lib3 = machine.AddLibrary("Lib3");
        var session = await ReadyAsync(NewSession(gateCache: true), Section(lib));
        gatedCache!.Close();
        var start = Views().Count;
        Assert.Null(await Bounded(session.AddLibraryAsync(lib2)));

        Assert.Equal(AppSession.ScanRunningText, await Bounded(session.AddLibraryAsync(lib3)));
        Assert.Equal(AppSession.ScanRunningText, await Bounded(session.RemoveLibraryAsync(lib)));

        gatedCache.Open();
        await Until(() => !session.Current.IsScanning);
        Assert.True(Holds(Reload().Libraries, lib, lib2));
        Assert.Equal(1, RunsSince(start));
    }

    [Fact]
    public async Task Add_of_the_same_folder_with_another_case_or_a_trailing_backslash_is_the_known_folder()
    {
        var lib = machine.AddLibrary();
        AddPackage("a");
        var session = await ReadyAsync(NewSession(), Section(lib));
        var start = Views().Count;

        Assert.Null(await Bounded(session.AddLibraryAsync(lib.ToUpperInvariant() + @"\")));
        Assert.Equal(0, RunsSince(start));
        Assert.Single(session.Current.Libraries);

        Assert.Single(Reload().Libraries);
    }

    [Fact]
    public async Task Add_refuses_a_folder_that_does_not_exist()
    {
        var lib = machine.AddLibrary();
        var session = await ReadyAsync(NewSession(), Section(lib));
        var missing = Path.Combine(machine.Root, "Nope");
        var start = Views().Count;

        var message = await Bounded(session.AddLibraryAsync(missing));

        Assert.Equal($"The folder can't be read: {missing}", message);
        Assert.True(Holds(Reload().Libraries, lib));
        Assert.Equal(0, RunsSince(start));
    }

    [Fact]
    public async Task A_path_the_runtime_rejects_is_refused_as_unreadable_instead_of_throwing()
    {
        var lib = machine.AddLibrary();
        var session = await ReadyAsync(NewSession(), Section(lib));

        Assert.Equal("The folder can't be read:    ", session.LibraryRefusal("   "));
    }

    [Fact]
    public async Task Remove_saves_the_list_and_drops_the_librarys_packages_from_the_board_without_a_scan()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        AddPackage("a");
        AddPackage("b", "Lib2");
        machine.Link("a");
        var session = await ReadyAsync(NewSession(), Section(lib), Section(lib2));
        Assert.True(Pack(session.Current, "a").On);
        var start = Views().Count;

        Assert.Null(await Bounded(session.RemoveLibraryAsync(lib)));

        Assert.Equal(SessionPhase.Ready, session.Current.Phase);
        Assert.Equal(0, RunsSince(start));
        Assert.Null(session.Current.Board!.CardOf(Pkg("a")));
        Assert.NotNull(session.Current.Board.CardOf(Pkg("b")));
        var saved = Reload();
        Assert.True(Holds(saved.Libraries, lib2));
        Assert.DoesNotContain(PackageName("a"), saved.Packages.Keys);
        AssertLinkedTo("a", "Lib");
    }

    [Fact]
    public async Task After_remove_the_link_shows_under_linked_from_other_folders()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        AddPackage("a");
        machine.Link("a");
        var session = await ReadyAsync(NewSession(), Section(lib), Section(lib2));
        Assert.Empty(session.LinkedFolders(Paths(session.State)));

        Assert.Null(await Bounded(session.RemoveLibraryAsync(lib)));

        var row = Assert.Single(session.LinkedFolders(Paths(session.State)));
        Assert.True(PathNormalizer.AreEqual(lib, row.Folder));
        Assert.Equal(1, row.Count);
    }

    [Fact]
    public async Task Remove_gives_way_to_the_copy_in_the_other_library_without_a_scan()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        AddPackage("dup");
        AddPackage("dup", "Lib2");
        machine.Link("dup");
        var session = await ReadyAsync(NewSession(), Section(lib), Section(lib2));
        var start = Views().Count;

        Assert.Null(await Bounded(session.RemoveLibraryAsync(lib)));

        Assert.Equal(0, RunsSince(start));
        var dup = Pack(session.Current, "dup");
        Assert.True(PathNormalizer.IsUnder(dup.Path, lib2));
        Assert.False(dup.On);
        AssertLinkedTo("dup", "Lib");
    }

    [Fact]
    public async Task Remove_of_an_inner_library_held_by_an_outer_one_forgets_nothing()
    {
        var lib = machine.AddLibrary();
        var inner = machine.AddLibrary(@"Lib\Inner");
        AddPackage("e", @"Lib\Inner");
        var session = await ReadyAsync(NewSession(), Section(lib), Section(inner));
        var before = Fingerprint(Reload());

        Assert.Null(await Bounded(session.RemoveLibraryAsync(inner)));

        Assert.Equal(before, Fingerprint(Reload()));
        Assert.True(PathNormalizer.AreEqual(lib, Pack(session.Current, "e").Library!.Path));
    }

    [Fact]
    public async Task A_folder_that_holds_community_is_not_offered_under_linked_from_other_folders()
    {
        var lib = machine.AddLibrary();
        AddPackage("mine", "Packages");
        machine.Link("mine", "Packages");
        var session = await ReadyAsync(NewSession(), Section(lib));

        Assert.Empty(session.LinkedFolders(Paths(session.State)));
    }

    [Fact]
    public async Task A_library_the_scan_skips_holds_no_package_and_hides_no_linked_folder()
    {
        var lib = machine.AddLibrary();
        machine.AddLibrary("Elsewhere");
        AddPackage("a");
        AddPackage("b", "Elsewhere");
        machine.Link("a");
        machine.Link("b", "Elsewhere");
        var session = await ReadyAsync(NewSession(), Section(lib));

        // The machine's root holds the Packages folder, so it is skipped.
        Assert.Null(await RunAfterAsync(session, () => session.AddLibraryAsync(machine.Root)));

        var row = Assert.Single(session.LinkedFolders(Paths(session.State)));
        Assert.True(PathNormalizer.AreEqual(Path.Combine(machine.Root, "Elsewhere"), row.Folder));

        Assert.Null(await Bounded(session.RemoveLibraryAsync(lib)));

        Assert.Null(session.Current.Board!.CardOf(Pkg("a")));
        await Bounded(session.RescanAsync(false));
        Assert.Null(session.Current.Board!.CardOf(Pkg("a")));
    }

    [Fact]
    public async Task Add_and_remove_are_refused_while_the_sim_runs()
    {
        var sim = new ToggleSim();
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        AddPackage("a");
        var session = await ReadyAsync(NewSession(sim: sim), Section(lib));
        sim.Running = true;
        var start = Views().Count;

        Assert.Equal(SimRunningException.Text, await Bounded(session.AddLibraryAsync(lib2)));
        Assert.Equal(SimRunningException.Text, await Bounded(session.RemoveLibraryAsync(lib)));

        Assert.True(Holds(Reload().Libraries, lib));
        Assert.Equal(0, RunsSince(start));
        Assert.NotNull(session.Current.Board!.CardOf(Pkg("a")));
    }

    // failsAt: 0 the change scope, 1 the list's own save, 2 the save of the settled cards.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task A_remove_that_cannot_be_saved_keeps_the_list_the_cards_and_the_board(int failsAt)
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        AddPackage("a");
        var session = await ReadyAsync(NewSession(flakyStore: true), Section(lib), Section(lib2));
        var before = Fingerprint(Reload());
        var board = session.Current.Board;
        if (failsAt > 0)
            store!.ArmSaveFailure(new UserDataException("The disk said no.", machine.DatabaseFile), skip: failsAt - 1);
        else
            store!.FailBeginCall = store.BeginCalls + 1;

        var message = await Bounded(session.RemoveLibraryAsync(lib));

        Assert.NotNull(message);
        Assert.True(Holds(session.State.Libraries, lib, lib2));
        Assert.Equal(before, Fingerprint(session.State));
        Assert.Equal(before, Fingerprint(Reload()));
        Assert.Same(board, session.Current.Board);
    }

    [Fact]
    public async Task Remove_of_lib_leaves_the_packages_of_lib2_managed()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        AddPackage("a");
        AddPackage("b", "Lib2");
        machine.Link("a");
        machine.Link("b", "Lib2");
        var session = await ReadyAsync(NewSession(), Section(lib), Section(lib2));

        Assert.Null(await RunAfterAsync(session, () => session.RemoveLibraryAsync(lib)));

        var b = Pack(session.Current, "b");
        Assert.Equal(LockReason.None, b.Lock);
        Assert.True(b.On);
        Assert.True(PathNormalizer.AreEqual(Path.Combine(machine.Root, "Lib2"), b.Library?.Path ?? ""));
        Assert.Null(session.Current.Board!.CardOf(Pkg("a")));
        AssertLinkedTo("a", "Lib");
    }

    [Fact]
    public async Task Add_of_an_inner_and_of_an_outer_folder_changes_no_stored_choice_or_default_active_copy()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary(@"Outer\Lib2");
        var inner = machine.AddLibrary(@"Lib\Inner");
        var outer = machine.AddLibrary("Outer");
        AddPackage("e", @"Lib\Inner");
        AddPackage("e", @"Outer\Lib2");
        AddPackage("f");
        AddPackage("f", @"Outer\Lib2");
        machine.Link("f", @"Outer\Lib2");
        var session = await ReadyAsync(NewSession(), Section(lib), Section(lib2));
        var e = Pack(session.Current, "e").Path;
        Assert.True(PathNormalizer.IsUnder(e, inner));
        var before = Fingerprint(Reload());

        Assert.Null(await RunAfterAsync(session, () => session.AddLibraryAsync(inner)));
        Assert.Null(await RunAfterAsync(session, () => session.AddLibraryAsync(outer)));

        Assert.True(Holds(Reload().Libraries, lib, lib2, inner, outer));
        Assert.Equal(e, Pack(session.Current, "e").Path);
        Assert.True(PathNormalizer.IsUnder(Pack(session.Current, "f").Path, lib2));
        Assert.Equal(before, Fingerprint(Reload()));
    }

    [Fact]
    public async Task Removing_the_last_library_leaves_no_managed_package()
    {
        var lib = machine.AddLibrary();
        AddPackage("a");
        AddPackage("b");
        machine.Link("a");
        machine.WriteGsx("EHAM-Test.ini");
        // The profile gets a card only while its Airport is known.
        var reader = new AppSessionTests.AirportReader(machine.Paths.OfficialPath, ("a", "EHAM", "Schiphol"));
        var session = await ReadyAsync(NewSession(reader: reader), Section(lib));

        Assert.Null(await RunAfterAsync(session, () => session.RemoveLibraryAsync(lib)));

        Assert.Empty(Reload().Libraries);
        var packages = session.Current.Board!.Cards.SelectMany(c => c.Packages).ToList();
        var folders = packages.Where(p => p.Kind == PackageKind.Folder).ToList();
        AssertLinkedTo("a", "Lib");
        Assert.Contains(packages, p => p.Kind == PackageKind.GsxProfile);
        Assert.Empty(folders);
    }

    [Fact]
    public async Task A_double_remove_changes_nothing_the_second_time()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        AddPackage("a");
        var session = await ReadyAsync(NewSession(), Section(lib), Section(lib2));
        var start = Views().Count;

        Assert.Null(await RunAfterAsync(session, () => session.RemoveLibraryAsync(lib)));
        Assert.Null(await Bounded(session.RemoveLibraryAsync(lib)));

        Assert.True(Holds(Reload().Libraries, lib2));
        Assert.Equal(SessionPhase.Ready, session.Current.Phase);
        Assert.Equal(0, RunsSince(start));
    }

    [Fact]
    public async Task A_locked_database_leaves_the_list_as_it_was_and_starts_no_run()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        var session = await ReadyAsync(NewSession(flakyStore: true), Section(lib));
        var start = Views().Count;
        var libraries = session.Current.Libraries;
        store!.FailBeginCall = store.BeginCalls + 1;

        var message = await Bounded(session.AddLibraryAsync(lib2));

        Assert.NotNull(message);
        Assert.True(Holds(session.State.Libraries, lib));
        Assert.Same(libraries, session.Current.Libraries);
        Assert.True(Holds(Reload().Libraries, lib));
        Assert.Equal(0, RunsSince(start));
    }

    [Fact]
    public async Task A_failing_save_restores_the_list_in_memory()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        var session = await ReadyAsync(NewSession(flakyStore: true), Section(lib));
        var start = Views().Count;
        var libraries = session.Current.Libraries;
        store!.ArmSaveFailure(new UserDataException("The disk said no.", machine.DatabaseFile));

        var message = await Bounded(session.AddLibraryAsync(lib2));

        Assert.Equal("The disk said no.", message);
        Assert.True(Holds(session.State.Libraries, lib));
        Assert.Same(libraries, session.Current.Libraries);
        Assert.True(Holds(Reload().Libraries, lib));
        Assert.Equal(0, RunsSince(start));
    }

    [Fact]
    public async Task The_view_carries_the_libraries_after_every_change()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        var session = await ReadyAsync(NewSession(), Section(lib));
        Assert.True(Holds(session.Current.Libraries, lib));
        var start = Views().Count;

        await RunAfterAsync(session, () => session.AddLibraryAsync(lib2));
        var added = session.Current.Libraries;
        await RunAfterAsync(session, () => session.RemoveLibraryAsync(lib));

        Assert.True(Holds(added, lib, lib2));
        Assert.True(Holds(session.Current.Libraries, lib2));
        var seen = Views().Skip(start).ToList();
        Assert.All(seen, v => Assert.NotEmpty(v.Libraries));
        Assert.Contains(seen, v => Holds(v.Libraries, lib, lib2));
        // The reference changes only when the list does.
        Assert.InRange(seen.Select(v => v.Libraries).Distinct().Count(), 2, 3);
    }

    [Fact]
    public async Task Add_and_remove_do_nothing_outside_ready_and_when_disposed()
    {
        var session = NewSession();
        await Bounded(session.StartAsync());

        Assert.Null(await Bounded(session.AddLibraryAsync(machine.AddLibrary())));
        Assert.Null(await Bounded(session.RemoveLibraryAsync(machine.AddLibrary())));
        Assert.Empty(session.State.Libraries);

        session.Dispose();
        Assert.Null(await Bounded(session.AddLibraryAsync(machine.AddLibrary())));
        Assert.Null(await Bounded(session.RemoveLibraryAsync(machine.AddLibrary())));
    }

    [Fact]
    public async Task A_crash_between_save_and_run_is_picked_up_at_the_next_start()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        AddPackage("a");
        AddPackage("b", "Lib2");
        machine.Link("b", "Lib2");
        var session = await ReadyAsync(NewSession(gateCache: true), Section(lib));
        gatedCache!.Close();
        Assert.Null(await Bounded(session.AddLibraryAsync(lib2)));
        await Until(() => gatedCache.Waiting > 0);

        session.Dispose();
        gatedCache.Open();
        var second = NewSession();
        await Bounded(second.StartAsync());

        Assert.Equal(SessionPhase.Ready, second.Current.Phase);
        Assert.True(Pack(second.Current, "b").On);
    }

    private static AirportCode Code(string value) => AirportCode.TryParse(value, out var code) ? code : throw new ArgumentException(value);

    private static PackageName PackageName(string name) => new(name);
}
