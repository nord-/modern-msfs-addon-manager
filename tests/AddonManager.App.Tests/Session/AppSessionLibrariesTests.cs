using AddonManager.App.Session;
using AddonManager.Core.Cards;
using AddonManager.Core.Community;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using AddonManager.Infrastructure;

namespace AddonManager.App.Tests.Session;

/// <summary>Add and Remove of Libraries in the session (plan 5d): the list is saved at once, and the run that follows does the rest.</summary>
public sealed class AppSessionLibrariesTests : SessionHarness
{
    private const string Community = "This folder is, holds or lies inside the sim's Community folder.";
    private const string Official = "This folder is, holds or lies inside the sim's Official folder.";

    private static LibraryRoot Section(string path) => new(path, [Category.Other]);

    private async Task<AppSession> ReadyAsync(AppSession session, params LibraryRoot[] roots)
    {
        await Bounded(session.StartAsync());
        await Bounded(session.CompleteFirstRunAsync(roots));
        Assert.Equal(SessionPhase.Ready, session.Current.Phase);
        return session;
    }

    /// <summary>Waits for the run the change requests: the change returns with Scanning published, and Ready comes only at the run's end.</summary>
    private static async Task<string?> RunAfterAsync(AppSession session, Func<Task<string?>> change)
    {
        var message = await Bounded(change());
        await Until(() => session.Current.Phase == SessionPhase.Ready);
        return message;
    }

    /// <summary>How many runs started after the first <paramref name="start"/> views: every run publishes Scanning first.</summary>
    private int RunsSince(int start)
    {
        var views = Views();
        return Enumerable.Range(start, views.Count - start)
            .Count(i => views[i].Phase == SessionPhase.Scanning && (i == 0 || views[i - 1].Phase != SessionPhase.Scanning));
    }

    private static string Fingerprint(UserState state)
        => string.Join("\n", state.Packages.OrderBy(p => p.Key.Value, StringComparer.Ordinal)
                .Select(p => $"{p.Key.Value}|{p.Value.On}|{p.Value.ActiveCopyPath}|{p.Value.CardId}|{p.Value.Section}")
                .Concat(state.Cards.Select(c => $"card {c.Id}|{c.Section}|{c.Tab}|{c.Name}"))
                .Append($"snapshot {string.Join(",", (state.Snapshot ?? []).Select(e => e.Name).Order())}"));

    /// <summary>What the user stored for a Package; the memo is left out, since a run may refresh it.</summary>
    private static (bool On, string? ActiveCopy, long? Card, Category? Section) Choice(UserState state, string name)
    {
        var stored = state.Packages[PackageName(name)];
        return (stored.On, stored.ActiveCopyPath, stored.CardId, stored.Section);
    }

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
    public async Task Add_saves_the_list_changes_nothing_else_and_its_run_adopts_the_new_folder()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        var lib2 = machine.AddLibrary("Lib2");
        machine.AddPackage("b", "Lib2");
        machine.AddPackage("c", "Lib2");
        var session = await ReadyAsync(NewSession(gateCache: true), Section(lib));
        machine.Link("b", "Lib2");
        var before = Fingerprint(Reload());
        gatedCache!.Close();

        Assert.Null(await Bounded(session.AddLibraryAsync(lib2, Category.Other)));

        await Until(() => gatedCache.Waiting > 0);
        var saved = Reload();
        Assert.True(Holds(saved.Libraries, lib, lib2));
        Assert.Equal(before, Fingerprint(saved));
        Assert.Equal(SessionPhase.Scanning, session.Current.Phase);
        gatedCache.Open();
        await Until(() => session.Current.Phase == SessionPhase.Ready);

        Assert.True(Pack(session.Current, "b").On);
        var c = Pack(session.Current, "c");
        Assert.False(c.On);
        Assert.NotNull(session.Current.Board!.CardOf(Pkg("c")));
    }

    [Fact]
    public async Task Adding_a_library_shows_scanning_until_its_run_completes()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        machine.AddPackage("b", "Lib2");
        var session = await ReadyAsync(NewSession(gateCache: true), Section(lib));
        gatedCache!.Close();

        Assert.Null(await Bounded(session.AddLibraryAsync(lib2, Category.Other)));

        Assert.Equal(SessionPhase.Scanning, session.Current.Phase);
        gatedCache.Open();
        await Until(() => session.Current.Phase == SessionPhase.Ready);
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
        Assert.Null(await Bounded(session.AddLibraryAsync(lib2, Category.Other)));

        Assert.Null(await Bounded(session.AddLibraryAsync(lib3, Category.Other)));
        Assert.Null(await Bounded(session.RemoveLibraryAsync(lib, Category.Other)));

        gatedCache.Open();
        await Until(() => session.Current.Phase == SessionPhase.Ready);
        Assert.True(Holds(Reload().Libraries, lib, lib2));
        Assert.Equal(1, RunsSince(start));
    }

    [Fact]
    public async Task Add_of_a_known_folder_to_a_second_section_keeps_its_position_and_gives_the_newly_eligible_packages_cards()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("s");
        machine.AddPackage("ac", contentType: "AIRCRAFT");
        var lib2 = machine.AddLibrary("Lib2");
        var session = await ReadyAsync(NewSession(), Section(lib), Section(lib2));
        Assert.Contains(session.Current.Board!.NotShown, p => p.Name.Value == "ac");

        Assert.Null(await RunAfterAsync(session, () => session.AddLibraryAsync(lib, Category.Aircraft)));

        var saved = Reload();
        Assert.True(Holds(saved.Libraries, lib, lib2));
        Assert.Equal([Category.Aircraft, Category.Other], saved.Libraries[0].Sections);
        Assert.NotNull(session.Current.Board!.CardOf(Pkg("ac")));
        Assert.DoesNotContain(session.Current.Board.NotShown, p => p.Name.Value == "ac");
    }

    [Fact]
    public async Task Add_of_the_same_folder_with_another_case_or_a_trailing_backslash_is_the_known_folder()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        var session = await ReadyAsync(NewSession(), Section(lib));
        var start = Views().Count;

        Assert.Null(await Bounded(session.AddLibraryAsync(lib.ToUpperInvariant() + @"\", Category.Other)));
        Assert.Equal(0, RunsSince(start));
        Assert.Single(session.Current.Libraries);

        Assert.Null(await RunAfterAsync(session, () => session.AddLibraryAsync(lib.ToUpperInvariant() + @"\", Category.Aircraft)));

        var library = Assert.Single(Reload().Libraries);
        Assert.Equal([Category.Aircraft, Category.Other], library.Sections);
        Assert.Single(session.Current.Libraries);
    }

    [Fact]
    public async Task Add_refuses_a_folder_that_does_not_exist()
    {
        var lib = machine.AddLibrary();
        var session = await ReadyAsync(NewSession(), Section(lib));
        var missing = Path.Combine(machine.Root, "Nope");
        var start = Views().Count;

        var message = await Bounded(session.AddLibraryAsync(missing, Category.Other));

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
    public async Task Add_refuses_community_and_official_with_the_first_run_text()
    {
        var lib = machine.AddLibrary();
        var session = await ReadyAsync(NewSession(), Section(lib));

        Assert.Equal(Community, await Bounded(session.AddLibraryAsync(machine.Community, Category.Other)));
        Assert.Equal(Official, await Bounded(session.AddLibraryAsync(Path.Combine(machine.PackagesRoot, "Official"), Category.Other)));
        Assert.True(Holds(Reload().Libraries, lib));
    }

    [Fact]
    public async Task Remove_from_one_of_two_sections_keeps_cards_and_moves_unplaced_packages_to_not_shown()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("s");
        machine.AddPackage("ac", contentType: "AIRCRAFT");
        var session = await ReadyAsync(NewSession(), new LibraryRoot(lib, [Category.Aircraft, Category.Other]));
        var cards = Reload().Cards.Count;
        machine.AddPackage("late", contentType: "AIRCRAFT");
        await Bounded(session.RescanAsync(false));
        Assert.NotNull(session.Current.Board!.CardOf(Pkg("late")));
        machine.AddPackage("later", contentType: "AIRCRAFT");

        Assert.Null(await RunAfterAsync(session, () => session.RemoveLibraryAsync(lib, Category.Aircraft)));

        Assert.Equal([Category.Other], Assert.Single(Reload().Libraries).Sections);
        Assert.NotNull(session.Current.Board!.CardOf(Pkg("ac")));
        Assert.NotNull(session.Current.Board.CardOf(Pkg("s")));
        Assert.Null(session.Current.Board.CardOf(Pkg("later")));
        Assert.Contains(session.Current.Board.NotShown, p => p.Name.Value == "later");
        Assert.Equal(cards + 1, Reload().Cards.Count);
    }

    [Fact]
    public async Task Remove_of_the_last_section_locks_carded_packages_forgets_uncarded_ones_and_gives_a_linked_not_shown_package_a_locked_card()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("linked");
        machine.AddPackage("unlinked");
        machine.AddPackage("gone");
        machine.AddPackage("plane", contentType: "AIRCRAFT");
        machine.AddPackage("plane2", contentType: "AIRCRAFT");
        machine.Link("linked");
        machine.Link("plane");
        var session = await ReadyAsync(NewSession(), Section(lib));
        Assert.Contains(session.Current.Board!.NotShown, p => p.Name.Value == "plane2");
        Assert.Contains(session.Current.Board.NotShown, p => p.Name.Value == "plane");
        Assert.Contains(PackageName("plane2"), Reload().Packages.Keys);
        DeletePackage("gone");

        Assert.Null(await RunAfterAsync(session, () => session.RemoveLibraryAsync(lib, Category.Other)));

        Assert.Empty(Reload().Libraries);
        var view = session.Current;
        var linked = Pack(view, "linked");
        // A linked Package is an External entry from now on (held by it); an unlinked one is off and locked.
        Assert.Equal(LockReason.HeldByEntry, linked.Lock);
        Assert.Equal(EntryClass.External, linked.Holder?.Class);
        Assert.Equal("Not in a registered Library", linked.DisabledReason);
        var unlinked = Pack(view, "unlinked");
        Assert.Equal(LockReason.NotInRegisteredLibrary, unlinked.Lock);
        Assert.False(unlinked.On);
        Assert.Equal("Not in a registered Library", unlinked.DisabledReason);
        Assert.Equal(Presence.NotFound, Pack(view, "gone").Presence);
        Assert.DoesNotContain(PackageName("plane2"), Reload().Packages.Keys);
        Assert.Null(view.Board!.CardOf(Pkg("plane2")));
        Assert.NotNull(view.Board.CardOf(Pkg("plane")));
        var plane = Pack(view, "plane");
        Assert.Equal(LockReason.HeldByEntry, plane.Lock);
        Assert.Equal(EntryClass.External, plane.Holder?.Class);
        Assert.Equal("Not in a registered Library", plane.DisabledReason);
    }

    [Fact]
    public async Task Remove_of_a_library_that_is_not_found_marks_carded_packages_not_found_forgets_the_rest_and_its_links_broken()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        machine.AddPackage("plane", contentType: "AIRCRAFT");
        machine.Link("a");
        var session = await ReadyAsync(NewSession(), Section(lib));
        Assert.Contains(PackageName("plane"), Reload().Packages.Keys);
        Directory.Move(lib, lib + "_away");

        Assert.Null(await RunAfterAsync(session, () => session.RemoveLibraryAsync(lib, Category.Other)));

        var view = session.Current;
        Assert.Equal(Presence.NotFound, Pack(view, "a").Presence);
        Assert.DoesNotContain(PackageName("plane"), Reload().Packages.Keys);
        Assert.Contains(view.Board!.Banner.Broken, e => e.Entry.Name == "a");
    }

    [Fact]
    public async Task Remove_of_a_not_found_library_repoints_a_link_to_a_copy_in_another_registered_library()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        machine.AddPackage("d");
        machine.AddPackage("d", "Lib2");
        machine.Link("d");
        var session = await ReadyAsync(NewSession(), Section(lib), Section(lib2));
        AssertLinkedTo("d", "Lib");
        Directory.Move(lib, lib + "_away");

        Assert.Null(await RunAfterAsync(session, () => session.RemoveLibraryAsync(lib, Category.Other)));

        AssertLinkedTo("d", "Lib2");
        Assert.True(Pack(session.Current, "d").On);
    }

    [Fact]
    public async Task Remove_of_lib_leaves_the_packages_of_lib2_managed()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        machine.AddPackage("a");
        machine.AddPackage("b", "Lib2");
        machine.Link("a");
        machine.Link("b", "Lib2");
        var session = await ReadyAsync(NewSession(), Section(lib), Section(lib2));

        Assert.Null(await RunAfterAsync(session, () => session.RemoveLibraryAsync(lib, Category.Other)));

        var b = Pack(session.Current, "b");
        Assert.Equal(LockReason.None, b.Lock);
        Assert.True(b.On);
        Assert.True(PathNormalizer.AreEqual(Path.Combine(machine.Root, "Lib2"), b.Library?.Path ?? ""));
        Assert.Equal(EntryClass.External, Pack(session.Current, "a").Holder?.Class);
    }

    [Fact]
    public async Task Remove_of_the_folder_holding_the_active_copy_of_a_duplicate_copy_gives_way_to_the_other_copy_or_the_external_entry()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        foreach (var name in new[] { "d1", "d2" })
        {
            machine.AddPackage(name);
            machine.AddPackage(name, "Lib2");
            machine.Link(name, "Lib2");
        }

        var session = await ReadyAsync(NewSession(), Section(lib), Section(lib2));
        Assert.Null(await Bounded(session.SwitchCardAsync(CardRef.Of(CardOf(session.Current, "d1")))));
        Assert.False(Pack(session.Current, "d1").On);
        Assert.True(PathNormalizer.IsUnder(Reload().Packages[PackageName("d1")].ActiveCopyPath ?? "", lib2));

        Assert.Null(await RunAfterAsync(session, () => session.RemoveLibraryAsync(lib2, Category.Other)));

        var d1 = Pack(session.Current, "d1");
        Assert.True(PathNormalizer.IsUnder(d1.Path, lib));
        Assert.Equal(LockReason.None, d1.Lock);
        var d2 = Pack(session.Current, "d2");
        Assert.Equal(LockReason.HeldByEntry, d2.Lock);
        Assert.Equal(EntryClass.External, d2.Holder?.Class);
        AssertLinkedTo("d2", "Lib2");
    }

    [Fact]
    public async Task Remove_of_an_inner_folder_held_by_an_outer_library_changes_no_choice_no_active_copy_and_no_lock()
    {
        var inner = machine.AddLibrary(@"Outer\Inner");
        var outer = machine.AddLibrary("Outer");
        machine.AddPackage("s", @"Outer\Inner", "AIRCRAFT");
        machine.Link("s", @"Outer\Inner");
        var session = await ReadyAsync(NewSession(), new LibraryRoot(outer, [Category.Other]), new LibraryRoot(inner, [Category.Aircraft]));
        machine.AddPackage("late", @"Outer\Inner", "AIRCRAFT");
        var before = Choice(Reload(), "s");

        Assert.Null(await RunAfterAsync(session, () => session.RemoveLibraryAsync(inner, Category.Aircraft)));

        var s = Pack(session.Current, "s");
        Assert.Equal(LockReason.None, s.Lock);
        Assert.True(s.On);
        Assert.True(Holds(Reload().Libraries, outer));
        Assert.Contains(session.Current.Board!.NotShown, p => p.Name.Value == "late");
        Assert.Equal(before, Choice(Reload(), "s"));
    }

    [Fact]
    public async Task Add_of_an_inner_and_of_an_outer_folder_changes_no_stored_choice_or_default_active_copy()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary(@"Outer\Lib2");
        var inner = machine.AddLibrary(@"Lib\Inner");
        var outer = machine.AddLibrary("Outer");
        machine.AddPackage("e", @"Lib\Inner");
        machine.AddPackage("e", @"Outer\Lib2");
        machine.AddPackage("f");
        machine.AddPackage("f", @"Outer\Lib2");
        machine.Link("f", @"Outer\Lib2");
        var session = await ReadyAsync(NewSession(), Section(lib), Section(lib2));
        var e = Pack(session.Current, "e").Path;
        Assert.True(PathNormalizer.IsUnder(e, inner));
        var before = Fingerprint(Reload());

        Assert.Null(await RunAfterAsync(session, () => session.AddLibraryAsync(inner, Category.Other)));
        Assert.Null(await RunAfterAsync(session, () => session.AddLibraryAsync(outer, Category.Other)));

        Assert.True(Holds(Reload().Libraries, lib, lib2, inner, outer));
        Assert.Equal(e, Pack(session.Current, "e").Path);
        Assert.True(PathNormalizer.IsUnder(Pack(session.Current, "f").Path, lib2));
        Assert.Equal(before, Fingerprint(Reload()));
    }

    [Fact]
    public async Task Removing_the_last_library_leaves_no_managed_package()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        machine.AddPackage("b");
        machine.Link("a");
        machine.WriteGsx("EHAM-Test.ini");
        var session = await ReadyAsync(NewSession(), Section(lib));

        Assert.Null(await RunAfterAsync(session, () => session.RemoveLibraryAsync(lib, Category.Other)));

        Assert.Empty(Reload().Libraries);
        var packages = session.Current.Board!.Cards.SelectMany(c => c.Packages).ToList();
        var folders = packages.Where(p => p.Kind == PackageKind.Folder).ToList();
        Assert.Equal(EntryClass.External, folders.Single(p => p.Name.Value == "a").Holder?.Class);
        Assert.Equal("Not in a registered Library", folders.Single(p => p.Name.Value == "a").DisabledReason);
        Assert.Equal(LockReason.NotInRegisteredLibrary, folders.Single(p => p.Name.Value == "b").Lock);
        Assert.DoesNotContain(packages, p => p.Holder?.Class == EntryClass.Managed);
        Assert.Contains(packages, p => p.Kind == PackageKind.GsxProfile);
        Assert.Equal(2, folders.Count);
    }

    [Fact]
    public async Task A_double_remove_changes_nothing_the_second_time()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        machine.AddPackage("a");
        var session = await ReadyAsync(NewSession(), Section(lib), Section(lib2));
        var start = Views().Count;

        Assert.Null(await RunAfterAsync(session, () => session.RemoveLibraryAsync(lib, Category.Other)));
        Assert.Null(await Bounded(session.RemoveLibraryAsync(lib, Category.Other)));

        Assert.True(Holds(Reload().Libraries, lib2));
        Assert.Equal(SessionPhase.Ready, session.Current.Phase);
        Assert.Equal(1, RunsSince(start));
    }

    [Fact]
    public async Task Add_and_remove_work_while_the_sim_runs_and_the_stale_entry_waits_with_the_banner_line()
    {
        var sim = new ToggleSim();
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        machine.AddPackage("a");
        machine.Link("a");
        var session = await ReadyAsync(NewSession(sim: sim), Section(lib));
        sim.Running = true;
        machine.MovePackage("a", "Lib", "Lib2");

        Assert.Null(await RunAfterAsync(session, () => session.AddLibraryAsync(lib2, Category.Other)));

        Assert.True(Holds(Reload().Libraries, lib, lib2));
        Assert.True(session.Current.LinksWaiting);
        AssertLinkedTo("a", "Lib");

        sim.Running = false;
        await Bounded(session.RescanAsync(false));
        AssertLinkedTo("a", "Lib2");

        sim.Running = true;
        Assert.Null(await RunAfterAsync(session, () => session.RemoveLibraryAsync(lib2, Category.Other)));
        Assert.True(Holds(Reload().Libraries, lib));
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

        var message = await Bounded(session.AddLibraryAsync(lib2, Category.Other));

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

        var message = await Bounded(session.AddLibraryAsync(lib2, Category.Other));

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

        await RunAfterAsync(session, () => session.AddLibraryAsync(lib2, Category.Other));
        var added = session.Current.Libraries;
        await RunAfterAsync(session, () => session.RemoveLibraryAsync(lib, Category.Other));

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

        Assert.Null(await Bounded(session.AddLibraryAsync(machine.AddLibrary(), Category.Other)));
        Assert.Null(await Bounded(session.RemoveLibraryAsync(machine.AddLibrary(), Category.Other)));
        Assert.Empty(session.State.Libraries);

        session.Dispose();
        Assert.Null(await Bounded(session.AddLibraryAsync(machine.AddLibrary(), Category.Other)));
        Assert.Null(await Bounded(session.RemoveLibraryAsync(machine.AddLibrary(), Category.Other)));
    }

    [Fact]
    public async Task A_crash_between_save_and_run_is_adopted_at_the_next_start()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        machine.AddPackage("a");
        machine.AddPackage("b", "Lib2");
        machine.Link("b", "Lib2");
        var session = await ReadyAsync(NewSession(gateCache: true), Section(lib));
        gatedCache!.Close();
        Assert.Null(await Bounded(session.AddLibraryAsync(lib2, Category.Other)));
        await Until(() => gatedCache.Waiting > 0);

        session.Dispose();
        gatedCache.Open();
        var second = NewSession();
        await Bounded(second.StartAsync());

        Assert.Equal(SessionPhase.Ready, second.Current.Phase);
        Assert.True(Pack(second.Current, "b").On);
    }

    [Fact]
    public async Task The_coverage_follows_the_libraries_after_an_add_and_a_remove()
    {
        var lib = machine.AddLibrary();
        var lib2 = machine.AddLibrary("Lib2");
        machine.AddPackage("a");
        machine.AddPackage("b", "Lib2");
        machine.Link("b", "Lib2");
        var session = await ReadyAsync(NewSession(), Section(lib));
        Assert.Equal((0, 1), (session.Current.Coverage!.Covered, session.Current.Coverage.Counted));

        await RunAfterAsync(session, () => session.AddLibraryAsync(lib2, Category.Other));
        Assert.Equal((1, 1), (session.Current.Coverage!.Covered, session.Current.Coverage.Counted));

        await RunAfterAsync(session, () => session.RemoveLibraryAsync(lib2, Category.Other));
        Assert.Equal((0, 1), (session.Current.Coverage!.Covered, session.Current.Coverage.Counted));
    }

    [Fact]
    public async Task The_coverage_follows_a_card_switch_the_app_makes()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        var session = await ReadyAsync(NewSession(), Section(lib));
        Assert.Equal(0, session.Current.Coverage!.Counted);

        Assert.Null(await Bounded(session.SwitchCardAsync(CardRef.Of(CardOf(session.Current, "a")))));

        Assert.Equal(1, session.Current.Coverage!.Counted);
        Assert.Equal(1, session.Current.Coverage.Covered);
    }

    [Fact]
    public async Task A_community_change_by_another_tool_shows_in_the_coverage_only_at_the_next_discovery()
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        var session = await ReadyAsync(NewSession(), Section(lib));
        var before = session.Current.Coverage;
        Assert.Equal(0, before!.Counted);

        machine.Link("a");

        Assert.Same(before, session.Current.Coverage);
        await Bounded(session.RescanAsync(false));
        Assert.Equal(1, session.Current.Coverage!.Counted);
    }

    private static AirportCode Code(string value) => AirportCode.TryParse(value, out var code) ? code : throw new ArgumentException(value);

    private static PackageName PackageName(string name) => new(name);
}
