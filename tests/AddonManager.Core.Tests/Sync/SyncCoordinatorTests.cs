using AddonManager.Core.Cards;
using AddonManager.Core.Community;
using AddonManager.Core.Content;
using AddonManager.Core.Linking;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using AddonManager.Core.Sync;
using AddonManager.Core.Tests.Cards;
using AddonManager.Core.Tests.Fakes;
using static AddonManager.Core.Tests.Content.ContentBuilder;
using static AddonManager.Core.Tests.TestData;

namespace AddonManager.Core.Tests.Sync;

public class SyncCoordinatorTests
{
    private const string CommunityPath = @"C:\MSFS\Community";

    private static readonly PackageName Pkg = new("pkg"), Other = new("other"), M = new("m");

    private readonly PackageCopy pkg = Copy("pkg"), other = Copy("other"), mNew = Copy("m", @"C:\Sim\Addons\Scenery\m");
    private readonly FakeCommunity community = new();
    private readonly FakeLinkFileSystem fs;
    private readonly InMemoryUserStateStore store = new();
    private readonly FakeSim sim = new();
    private readonly PackageIndex index;
    private readonly ChangeApplier applier;
    private readonly SyncCoordinator coordinator;
    private readonly UserState state = new();

    public SyncCoordinatorTests()
    {
        fs = new FakeLinkFileSystem(community);
        index = new PackageIndex([pkg, other, mNew], [SimAddons]);
        applier = new ChangeApplier(fs, community, store, sim, CommunityPath);
        coordinator = new SyncCoordinator(applier, community, store);
    }

    private static readonly Board NoBoard = new([], [], new Banner([], [], 0, 0, [], []));

    private bool StoredOn(PackageName name) => store.Load().IsOn(name);

    private bool InSnapshot(string name) => state.Snapshot!.Any(s => s.Name == name);

    [Fact]
    public void First_start_adopts_community()
    {
        community.AddJunction("pkg", pkg.Path);

        var o = coordinator.Start(state, index);

        Assert.True(o.FirstRun);
        Assert.NotNull(state.Snapshot);
        Assert.True(state.IsOn(Pkg));
        Assert.True(StoredOn(Pkg));
    }

    [Fact]
    public void Second_start_with_no_changes_changes_nothing()
    {
        community.AddJunction("pkg", pkg.Path);
        coordinator.Start(state, index);

        var o = coordinator.Start(state, index);

        Assert.False(o.FirstRun);
        Assert.Null(o.Repaired);
        Assert.False(o.RepairsWaiting);
        Assert.True(state.IsOn(Pkg));
        Assert.Empty(fs.Calls);
    }

    [Fact]
    public void A_junction_removed_outside_the_app_turns_the_package_off_and_writes_nothing_to_community()
    {
        community.AddJunction("pkg", pkg.Path);
        coordinator.Start(state, index);
        community.Remove("pkg");

        var o = coordinator.Start(state, index);

        Assert.False(state.IsOn(Pkg));
        Assert.False(StoredOn(Pkg));
        Assert.False(InSnapshot("pkg"));
        Assert.Null(o.Repaired);
        Assert.False(o.RepairsWaiting);
        Assert.Empty(fs.Calls);
        Assert.False(community.Has("pkg"));
    }

    [Fact]
    public void A_junction_added_outside_the_app_turns_the_package_on_with_that_copy()
    {
        coordinator.Start(state, index);
        community.AddJunction("other", other.Path);

        coordinator.Start(state, index);

        Assert.True(state.IsOn(Other));
        Assert.True(StoredOn(Other));
        Assert.Equal(other.Path, state.Packages[Other].ActiveCopyPath);
        Assert.True(InSnapshot("other"));
        Assert.Empty(fs.Calls);
    }

    [Fact]
    public void A_package_on_in_the_app_but_not_linked_is_turned_off()
    {
        coordinator.Start(state, index);
        state.SetOn(Pkg, true);

        coordinator.Start(state, index);

        Assert.False(state.IsOn(Pkg));
        Assert.Empty(fs.Calls);
    }

    [Fact]
    public void Community_is_adopted_while_the_sim_runs_without_touching_it()
    {
        community.AddJunction("pkg", pkg.Path);
        coordinator.Start(state, index);
        community.Remove("pkg");
        community.AddJunction("other", other.Path);
        sim.IsRunning = true;

        var o = coordinator.Start(state, index);

        Assert.False(state.IsOn(Pkg));
        Assert.True(state.IsOn(Other));
        Assert.True(StoredOn(Other));
        Assert.False(o.RepairsWaiting);
        Assert.Empty(fs.Calls);
    }

    [Fact]
    public void A_link_replaced_by_an_external_one_turns_the_package_off()
    {
        var esgg = Copy("esgg");
        var idx = IndexOf([esgg], SimAddons);
        community.AddJunction("esgg", esgg.Path);
        coordinator.Start(state, idx);
        community.AddJunction("esgg", @"D:\Elsewhere\esgg");

        coordinator.Start(state, idx);

        Assert.False(state.IsOn(Esgg));
        Assert.Equal(@"D:\Elsewhere\esgg", community.TargetOf("esgg"));
        Assert.Empty(fs.Calls);
    }

    [Fact]
    public void Pending_from_a_previous_session_is_applied_once_at_start()
    {
        coordinator.Start(state, index);
        SeedPending();

        var reloaded = store.Load();
        var o = coordinator.Start(reloaded, index);
        coordinator.Start(store.Load(), index);

        Assert.Equal([Pkg], o.Flushed!.Applied);
        Assert.Single(fs.Calls);
        Assert.Empty(store.Load().Pending);
    }

    [Fact]
    public void Start_while_the_sim_runs_reports_pending_as_deferred()
    {
        coordinator.Start(state, index);
        SeedPending();
        sim.IsRunning = true;

        var o = coordinator.Start(state, index);

        Assert.True(o.Flushed!.Deferred);
        Assert.Empty(fs.Calls);
        Assert.Null(coordinator.Start(new UserState { Snapshot = [] }, index).Flushed);
    }

    [Fact]
    public void Sim_exit_flushes_pending()
    {
        coordinator.Start(state, index);
        SeedPending();

        coordinator.OnSimExited(state, index);

        Assert.Single(fs.Calls);
        Assert.Empty(state.Pending);
    }

    /// <summary>Older data can hold a pending change; nothing creates one any more.</summary>
    private void SeedPending()
    {
        state.SetOn(Pkg, true);
        state.Pending.Add(Pkg);
        store.Save(state);
    }

    private const string OldM = @"C:\Sim\Addons\m";

    /// <summary>A stored choice and a snapshot for a Package whose link points at its old, vanished location.</summary>
    private void StaleLinkOf(bool on)
    {
        community.AddJunction("m", OldM, targetExists: false);
        state.SetOn(M, on);
        state.Snapshot = SnapshotEntry.From(community.Read());
    }

    private string? SnapshotTargetOf(string name) => state.Snapshot!.Single(s => s.Name == name).Target;

    [Fact]
    public void A_stale_link_of_a_package_that_is_on_is_repaired()
    {
        StaleLinkOf(on: true);

        var o = coordinator.Start(state, index);

        Assert.False(o.RepairsWaiting);
        Assert.Equal([M], o.Repaired!.Applied);
        Assert.Equal(new FsCall(FsCallKind.Create, Path.Combine(CommunityPath, "m"), mNew.Path), fs.Calls.Last());
        Assert.Equal(mNew.Path, community.TargetOf("m"));
        Assert.True(PathNormalizer.AreEqual(mNew.Path, SnapshotTargetOf("m")!));
        Assert.Equal(mNew.Path, state.Packages[M].ActiveCopyPath);
        Assert.Null(coordinator.Start(state, index).Repaired);
    }

    [Fact]
    public void First_run_repairs_stale_links()
    {
        community.AddJunction("m", OldM, targetExists: false);

        var o = coordinator.Start(state, index);

        Assert.True(o.FirstRun);
        Assert.True(state.IsOn(M));
        Assert.Equal([M], o.Repaired!.Applied);
        Assert.Equal(mNew.Path, community.TargetOf("m"));
    }

    [Fact]
    public void A_repair_waits_while_the_sim_runs()
    {
        community.AddJunction("m", OldM, targetExists: false);
        sim.IsRunning = true;

        var first = coordinator.Start(state, index);

        Assert.True(first.RepairsWaiting);
        Assert.Null(first.Repaired);
        Assert.Empty(fs.Calls);
        Assert.True(state.IsOn(M));

        sim.IsRunning = false;
        var next = coordinator.Start(state, index);

        Assert.False(next.RepairsWaiting);
        Assert.Equal([M], next.Repaired!.Applied);
        Assert.Equal(mNew.Path, community.TargetOf("m"));
    }

    [Fact]
    public void A_sim_start_between_the_check_and_the_repair_waits()
    {
        StaleLinkOf(on: true);
        sim.RunningFromRead = 2;

        var o = coordinator.Start(state, index);

        Assert.True(o.RepairsWaiting);
        Assert.Null(o.Repaired);
        Assert.Empty(fs.Calls);
    }

    [Fact]
    public void A_stale_link_of_a_package_that_is_off_turns_it_on_and_re_points_the_link()
    {
        StaleLinkOf(on: false);

        var o = coordinator.Start(state, index);

        Assert.Equal([M], o.Repaired!.Applied);
        Assert.False(o.RepairsWaiting);
        Assert.Equal(mNew.Path, community.TargetOf("m"));
        Assert.True(state.IsOn(M));
        Assert.True(StoredOn(M));
        Assert.Equal(mNew.Path, state.Packages[M].ActiveCopyPath);
        Assert.True(PathNormalizer.AreEqual(mNew.Path, SnapshotTargetOf("m")!));

        var calls = fs.Calls.Count;
        Assert.Null(coordinator.Start(state, index).Repaired);
        Assert.Equal(calls, fs.Calls.Count);
    }

    [Fact]
    public void A_stale_link_of_a_package_that_is_off_waits_while_the_sim_runs()
    {
        StaleLinkOf(on: false);
        sim.IsRunning = true;

        var first = coordinator.Start(state, index);

        Assert.True(first.RepairsWaiting);
        Assert.Null(first.Repaired);
        Assert.Empty(fs.Calls);
        Assert.False(state.IsOn(M));
        Assert.Equal(OldM, community.TargetOf("m"));

        sim.IsRunning = false;
        var next = coordinator.Start(state, index);

        Assert.False(next.RepairsWaiting);
        Assert.Equal([M], next.Repaired!.Applied);
        Assert.True(state.IsOn(M));
        Assert.Equal(mNew.Path, community.TargetOf("m"));
    }

    [Fact]
    public void A_not_shown_package_that_is_off_with_a_stale_link_changes_nothing_at_any_discovery()
    {
        StaleLinkOf(on: false);
        var board = new Board([], [new NotShownPackage(M, "m", null, Category.Scenery, false)], NoBoard.Banner);

        var first = coordinator.Start(state, index, board);
        sim.IsRunning = true;
        var second = coordinator.Start(state, index, board);

        foreach (var o in new[] { first, second })
        {
            Assert.Null(o.Repaired);
            Assert.False(o.RepairsWaiting);
        }
        Assert.Empty(fs.Calls);
        Assert.Equal(OldM, community.TargetOf("m"));
        Assert.False(state.IsOn(M));
        Assert.False(StoredOn(M));
    }

    [Fact]
    public void A_not_shown_package_that_is_on_with_a_stale_link_is_repaired()
    {
        StaleLinkOf(on: true);
        var board = new Board([], [new NotShownPackage(M, "m", null, Category.Scenery, true)], NoBoard.Banner);

        var o = coordinator.Start(state, index, board);

        Assert.Equal(M, Assert.Single(o.Repaired!.Applied));
        Assert.True(PathNormalizer.AreEqual(mNew.Path, community.TargetOf("m")!));
    }

    [Fact]
    public void A_failed_repair_is_reported_and_tried_again()
    {
        StaleLinkOf(on: true);
        fs.FailOn("m", mNew.Path);

        var o = coordinator.Start(state, index);

        Assert.Equal(M, o.Repaired!.Failed.Single().Package);
        Assert.Empty(o.Repaired.Applied);
        Assert.True(PathNormalizer.AreEqual(OldM, SnapshotTargetOf("m")!));

        // The fake restores the old link as an existing one; on disk it stays broken, so classify it as Stale again.
        community.AddJunction("m", OldM, targetExists: false);
        var again = coordinator.Start(state, index);

        Assert.Equal(M, again.Repaired!.Failed.Single().Package);
    }

    [Fact]
    public void A_failed_re_point_of_an_off_package_is_reported_and_tried_again()
    {
        StaleLinkOf(on: false);
        fs.FailOn("m", mNew.Path);

        var o = coordinator.Start(state, index);

        Assert.Equal(M, o.Repaired!.Failed.Single().Package);
        Assert.False(state.IsOn(M));

        community.AddJunction("m", OldM, targetExists: false);
        var again = coordinator.Start(state, index);

        Assert.Equal(M, again.Repaired!.Failed.Single().Package);
    }

    private static readonly LibraryRoot LibB = new(@"C:\B", LibraryRoot.AllSections);
    private static readonly PackageName Esgg = new("esgg"), PB = new("b"), PC = new("c");

    private PackageIndex IndexOf(IEnumerable<PackageCopy> copies, params LibraryRoot[] libraries) => new(copies, libraries);

    /// <summary>A normal start with Library A, then a Community that links b into the not yet registered Library B.</summary>
    private (PackageCopy bB, PackageCopy c, PackageIndex indexB) StartedWithForeignLink()
    {
        var bB = Copy("b", lib: LibB);
        var c = Copy("c", lib: LibB);
        community.AddJunction("b", bB.Path);
        coordinator.Start(state, index);
        return (bB, c, IndexOf([pkg, other, mNew, bB, c], SimAddons, LibB));
    }

    [Fact]
    public void First_run_repairs_a_stale_link_of_a_library_package()
    {
        var esgg = Copy("esgg", @"C:\Sim\Addons\Scenery\esgg");
        community.AddJunction("esgg", @"C:\Sim\Addons\esgg", targetExists: false);

        var o = coordinator.Start(state, IndexOf([esgg], SimAddons));

        Assert.True(o.FirstRun);
        Assert.True(state.IsOn(Esgg));
        Assert.Equal(esgg.Path, community.TargetOf("esgg"));
    }

    [Fact]
    public void Registering_a_library_only_edits_the_list()
    {
        StartedWithForeignLink();
        var packages = new Dictionary<PackageName, PackageState>(state.Packages);
        var snapshot = state.Snapshot!.ToList();

        coordinator.RegisterLibrary(state, LibB);

        Assert.Equal(LibB, state.Libraries.Last());
        Assert.Equal(LibB.Sections, state.Libraries.Last().Sections);
        Assert.Equal(LibB.Sections, store.Load().Libraries.Last().Sections);
        Assert.Equal(LibB, store.Load().Libraries.Last());
        Assert.Equal(packages, state.Packages);
        Assert.Equal(snapshot, state.Snapshot);
        Assert.Empty(fs.Calls);
    }

    [Fact]
    public void Registering_a_registered_section_saves_nothing()
    {
        state.Libraries.Add(new LibraryRoot(LibB.Path, [Category.Scenery]));
        var saves = store.SaveCount;

        coordinator.RegisterLibrary(state, @"c:\b\", Category.Scenery);

        Assert.Equal(saves, store.SaveCount);
        Assert.Equal([Category.Scenery], state.Libraries.Single().Sections);
    }

    [Fact]
    public void Registering_a_library_adopts_its_packages()
    {
        var (_, _, indexB) = StartedWithForeignLink();

        coordinator.RegisterLibrary(state, LibB);
        coordinator.Start(state, indexB);

        Assert.True(state.IsOn(PB));
        Assert.False(state.IsOn(PC));
        Assert.Contains(LibB, state.Libraries);
        coordinator.Start(state, indexB);
        Assert.True(state.IsOn(PB));
        Assert.Empty(fs.Calls);
    }

    [Fact]
    public void Registering_a_library_keeps_other_user_data_of_known_packages()
    {
        var (bB, _, indexB) = StartedWithForeignLink();
        state.Packages[PB] = new PackageState(false, bB.Path);
        state.Content.OptedIn.Add(PB);

        coordinator.RegisterLibrary(state, LibB);
        coordinator.Start(state, indexB);

        Assert.Equal(new PackageState(true, bB.Path), state.Packages[PB]);
        Assert.Contains(PB, state.Content.OptedIn);
    }

    [Fact]
    public void A_link_to_another_copy_than_the_stored_active_copy_makes_the_linked_copy_active()
    {
        var (bB, _, _) = StartedWithForeignLink();
        var bA = Copy("b");
        var indexAB = IndexOf([pkg, other, mNew, bA, bB], SimAddons, LibB);
        state.Packages[PB] = new PackageState(false, bA.Path);

        coordinator.RegisterLibrary(state, LibB);
        coordinator.Start(state, indexAB);

        Assert.Equal(new PackageState(true, bB.Path), state.Packages[PB]);
        Assert.Equal(bB.Path, store.Load().Packages[PB].ActiveCopyPath);
        Assert.Equal(bB.Path, community.TargetOf("b"));
        Assert.Empty(fs.Calls);
    }

    [Fact]
    public void A_stored_copy_that_vanished_gives_way_to_the_linked_copy()
    {
        var (bB, _, indexB) = StartedWithForeignLink();
        state.Packages[PB] = new PackageState(false, Copy("b").Path);

        coordinator.RegisterLibrary(state, LibB);
        coordinator.Start(state, indexB);

        Assert.Equal(new PackageState(true, bB.Path), state.Packages[PB]);
    }

    [Fact]
    public void Start_after_registering_keeps_the_stored_choice_of_a_package_whose_stored_copy_is_on_an_unreachable_library()
    {
        var (bB, _, _) = StartedWithForeignLink();
        var drive = new LibraryRoot(@"E:\Addons", LibraryRoot.AllSections);
        var onDrive = Copy("b", lib: drive);
        var unreachable = new PackageIndex([pkg, other, mNew, bB], [SimAddons, LibB, drive], [drive]);
        state.Packages[PB] = new PackageState(false, onDrive.Path);

        coordinator.RegisterLibrary(state, LibB);
        coordinator.Start(state, unreachable);

        Assert.Equal(new PackageState(false, onDrive.Path), state.Packages[PB]);
        Assert.Empty(fs.Calls);

        var reachable = new PackageIndex([pkg, other, mNew, bB, onDrive], [SimAddons, LibB, drive]);
        coordinator.Start(state, reachable);

        Assert.Equal(new PackageState(true, bB.Path), state.Packages[PB]);
    }

    [Fact]
    public void Start_after_registering_turns_on_a_linked_package_of_the_new_folder_with_the_linked_copy_active()
    {
        var (bB, _, indexB) = StartedWithForeignLink();

        coordinator.RegisterLibrary(state, LibB);
        coordinator.Start(state, indexB);

        Assert.Equal(new PackageState(true, bB.Path), state.Packages[PB]);
        Assert.Equal(new PackageState(true, bB.Path), store.Load().Packages[PB]);
        Assert.Empty(fs.Calls);
    }

    [Fact]
    public void Start_after_registering_leaves_an_unlinked_package_of_the_new_folder_off()
    {
        var (_, _, indexB) = StartedWithForeignLink();

        coordinator.RegisterLibrary(state, LibB);
        coordinator.Start(state, indexB);

        Assert.False(state.IsOn(PC));
        Assert.False(StoredOn(PC));
        Assert.Empty(fs.Calls);
    }

    [Fact]
    public void Start_after_registering_keeps_the_stored_active_copy_of_a_package_linked_to_a_duplicate_copy_in_an_older_library()
    {
        var bA = Copy("b");
        var bB = Copy("b", lib: LibB);
        community.AddJunction("b", bA.Path);
        coordinator.Start(state, IndexOf([pkg, other, mNew, bA], SimAddons));
        Assert.Equal(new PackageState(true, bA.Path), state.Packages[PB]);

        coordinator.RegisterLibrary(state, LibB);
        coordinator.Start(state, IndexOf([pkg, other, mNew, bA, bB], SimAddons, LibB));

        Assert.Equal(new PackageState(true, bA.Path), state.Packages[PB]);
        Assert.Equal(bA.Path, community.TargetOf("b"));
        Assert.Empty(fs.Calls);
    }

    /// <summary>A started session whose Community holds a stale link of esgg, a Package of the not yet registered Library B.</summary>
    private (PackageCopy esgg, PackageIndex indexB) StartedWithStaleLinkIntoNewFolder()
    {
        var esgg = Copy("esgg", @"C:\B\Scenery\esgg", LibB);
        community.AddJunction("esgg", @"C:\B\esgg", targetExists: false);
        coordinator.Start(state, index);
        return (esgg, IndexOf([pkg, other, mNew, esgg], SimAddons, LibB));
    }

    [Fact]
    public void Start_after_registering_repoints_the_stale_entry_of_an_eligible_off_package_and_turns_it_on()
    {
        var (esgg, indexB) = StartedWithStaleLinkIntoNewFolder();

        coordinator.RegisterLibrary(state, LibB);
        var o = coordinator.Start(state, indexB);

        Assert.Equal([Esgg], o.Repaired!.Applied);
        Assert.False(o.RepairsWaiting);
        Assert.True(state.IsOn(Esgg));
        Assert.Equal(esgg.Path, community.TargetOf("esgg"));
    }

    [Fact]
    public void Start_after_registering_leaves_the_stale_entry_of_a_not_shown_off_package()
    {
        var (_, indexB) = StartedWithStaleLinkIntoNewFolder();
        var board = new Board([], [new NotShownPackage(Esgg, "esgg", null, Category.Scenery, false)], NoBoard.Banner);

        coordinator.RegisterLibrary(state, LibB);
        var o = coordinator.Start(state, indexB, board);

        Assert.Null(o.Repaired);
        Assert.False(o.RepairsWaiting);
        Assert.False(state.IsOn(Esgg));
        Assert.Equal(@"C:\B\esgg", community.TargetOf("esgg"));
        Assert.Empty(fs.Calls);
    }

    [Fact]
    public void Start_after_registering_leaves_a_stale_entry_while_the_sim_runs()
    {
        var (_, indexB) = StartedWithStaleLinkIntoNewFolder();
        sim.IsRunning = true;

        coordinator.RegisterLibrary(state, LibB);
        var o = coordinator.Start(state, indexB);

        Assert.True(o.RepairsWaiting);
        Assert.Null(o.Repaired);
        Assert.False(state.IsOn(Esgg));
        Assert.Equal(@"C:\B\esgg", community.TargetOf("esgg"));
        Assert.Empty(fs.Calls);
    }

    [Fact]
    public void Unregistering_a_library_keeps_user_data()
    {
        var (_, _, indexB) = StartedWithForeignLink();
        coordinator.RegisterLibrary(state, LibB);
        coordinator.Start(state, indexB);
        var before = state.Packages[PB];

        coordinator.UnregisterLibrary(state, LibB);

        Assert.DoesNotContain(LibB, state.Libraries);
        Assert.Equal(before, state.Packages[PB]);
    }

    [Fact]
    public void Unregistering_a_library_keeps_a_package_with_a_copy_elsewhere_on()
    {
        var bA = Copy("b");
        var bB = Copy("b", lib: LibB);
        var both = IndexOf([bA, bB], SimAddons, LibB);
        state.Libraries.Add(LibB);
        community.AddJunction("b", bB.Path);
        coordinator.Start(state, both);
        Assert.True(state.IsOn(PB));

        coordinator.UnregisterLibrary(state, LibB);
        coordinator.Start(state, IndexOf([bA], SimAddons));

        Assert.True(state.IsOn(PB));
        Assert.Empty(fs.Calls);
    }

    [Fact]
    public void Registering_a_known_folder_for_another_section_keeps_its_position()
    {
        var bA = Copy("b");
        var bB = Copy("b", lib: LibB);
        var both = IndexOf([bA, bB], LibB, SimAddons);
        state.Libraries.AddRange([new LibraryRoot(LibB.Path, [Category.Scenery]), new LibraryRoot(SimAddons.Path, [Category.Scenery])]);
        coordinator.Start(state, both);
        state.SetOn(PB, true, bB.Path);

        coordinator.RegisterLibrary(state, LibB.Path, Category.Other);

        Assert.Equal([LibB.Path, SimAddons.Path], state.Libraries.Select(l => l.Path));
        Assert.Equal([Category.Scenery, Category.Other], state.Libraries[0].Sections);
        Assert.Equal(new PackageState(true, bB.Path), state.Packages[PB]);
        Assert.Empty(fs.Calls);
        Assert.Equal(state.Libraries[0].Sections, store.Load().Libraries[0].Sections);
    }

    [Fact]
    public void Registering_scenery_for_a_known_folder_then_settling_gives_one_eham_card()
    {
        var w = new World();
        w.Library(@"C:\Sim\Addons", Category.Other);
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.Place();
        Assert.Empty(w.State.Cards);

        coordinator.RegisterLibrary(w.State, @"C:\Sim\Addons", Category.Scenery);
        w.Place();

        var card = Assert.Single(w.State.Cards);
        Assert.Equal(Category.Scenery, card.Section);
        Assert.Equal(CardTab.Airports, card.Tab);
        Assert.Equal([Code("EHAM")], card.Codes);
    }

    [Fact]
    public void Removing_a_section_keeps_the_cards_and_the_managed_entries()
    {
        var w = new World();
        w.Library(@"C:\Sim\Addons", Category.Scenery, Category.Other);
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.Linked("eham-x");
        w.Place();
        w.State.SetOn(new PackageName("eham-x"), true);
        var card = Assert.Single(w.State.Cards);

        coordinator.UnregisterLibrary(w.State, @"C:\Sim\Addons", Category.Scenery);

        Assert.Equal([Category.Other], w.State.Libraries.Single().Sections);
        Assert.Same(card, Assert.Single(w.State.Cards));
        Assert.Equal(EntryClass.Managed, Assert.Single(w.Input().Community).Class);
        Assert.True(w.State.IsOn(new PackageName("eham-x")));
    }

    [Fact]
    public void Removing_a_section_moves_the_unplaced_packages_it_made_eligible_to_not_shown()
    {
        var w = new World();
        w.Library(@"C:\Sim\Addons", Category.Scenery, Category.Other);
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.Place();
        w.State.SetCard(PackageKey.Folder(new PackageName("eham-x")), null);
        w.State.RemoveEmptyCards();

        coordinator.UnregisterLibrary(w.State, @"C:\Sim\Addons", Category.Scenery);

        var board = BoardBuilder.Build(w.State, w.Input());
        Assert.Empty(board.Cards);
        Assert.Equal("eham-x", Assert.Single(board.NotShown).Name.Value);
    }

    [Fact]
    public void Removing_the_last_section_turns_the_links_external_and_keeps_the_cards()
    {
        var w = new World();
        w.Library(@"C:\Sim\Addons", Category.Scenery);
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.Linked("eham-x");
        w.Place();
        var card = Assert.Single(w.State.Cards);

        coordinator.UnregisterLibrary(w.State, @"C:\Sim\Addons", Category.Scenery);

        Assert.Empty(w.State.Libraries);
        Assert.Same(card, Assert.Single(w.State.Cards));
        Assert.Equal(EntryClass.External, Assert.Single(w.Input().Community).Class);
        Assert.Contains(new PackageName("eham-x"), w.State.Packages.Keys);
    }

    [Fact]
    public void At_startup_a_not_found_packages_vanished_link_turns_it_off()
    {
        state.Libraries.Add(SimAddons);
        community.AddJunction("pkg", pkg.Path);
        coordinator.Start(state, index);
        var card = state.NewCard(Category.Scenery, CardTab.Landscapes, [], DateTimeOffset.UnixEpoch);
        state.Packages[Pkg] = state.Packages[Pkg] with
        {
            CardId = card.Id,
            Memo = new PackageMemo(pkg.Path, PackageSource.Library, "Pkg", "SCENERY", null, null, BglPlacement.Places, [], [], AircraftRole.None, []),
        };

        // The Package's folder is gone and another tool removed its link; the board built from cached data shows it as Not found.
        community.Remove("pkg");
        var goneIndex = IndexOf([other, mNew], SimAddons);
        var board = BoardBuilder.Build(state, BoardInput.WithoutContent(goneIndex, CommunityClassifier.Classify(community.Read(), goneIndex)));
        Assert.Equal(Presence.NotFound, board.CardOf(PackageKey.Folder(Pkg))!.Packages.Single(p => p.Name == Pkg).Presence);

        coordinator.Start(state, goneIndex, board);

        Assert.False(state.IsOn(Pkg));
        Assert.Empty(fs.Calls);
    }
}

/// <summary>Most coordinator tests have no content scan: they pass a board with no Not found Packages.</summary>
internal static class SyncCoordinatorTestExtensions
{
    private static readonly Board NoBoard = new([], [], new Banner([], [], 0, 0, [], []));

    public static StartupOutcome Start(this SyncCoordinator coordinator, UserState state, PackageIndex index)
        => coordinator.Start(state, index, NoBoard);

    /// <summary>Registers a Library for each of its sections: a new folder is added with the first, the rest add their section.</summary>
    public static void RegisterLibrary(this SyncCoordinator coordinator, UserState state, LibraryRoot library)
    {
        foreach (var section in library.Sections)
            coordinator.RegisterLibrary(state, library.Path, section);
    }

    public static void UnregisterLibrary(this SyncCoordinator coordinator, UserState state, LibraryRoot library)
    {
        foreach (var section in library.Sections)
            coordinator.UnregisterLibrary(state, library.Path, section);
    }
}
