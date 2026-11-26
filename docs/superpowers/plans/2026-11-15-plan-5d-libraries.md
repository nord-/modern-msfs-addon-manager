# Plan 5d: Libraries in Settings Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let Rickard add and remove Libraries per menu section from Settings after first run; each change saves the list and starts an ordinary run that brings the wall in line.

**Architecture:** Add and Remove are list-only edits in `SyncCoordinator`, saved by `AppSession`, which then requests an incremental run. The run's discovery adopts through `SyncCoordinator.Start` and its completion settles cards, as today. Two new session rules keep the gap safe: a discovery or completion whose Library list is not exactly the saved one is discarded, and every card change is refused until a discovery from the saved list has been published. Settings gets its own view model that reads the Libraries and the link coverage from `SessionView`.

**Tech Stack:** C# / .NET 10, WPF + WPF-UI, CommunityToolkit.Mvvm, xUnit, SQLite `userdata.db`.

**Spec:** `docs/superpowers/specs/2026-11-15-plan-5d-libraries-design.md` (read it with this plan; the goal numbers below are its goals).

**Models:** implementation subagents run on Sonnet; each task review runs on Opus; the final whole-branch review runs on Opus.

## Global Constraints

- CRLF line endings in every file (`.gitattributes`: `* text=auto eol=crlf`).
- Commit messages carry no AI attribution (no `Co-Authored-By`, no "Generated with").
- Never move or delete the user's files; Remove changes only `userdata.db`.
- English UI text. Exact strings:
  - gate: `"Libraries are being updated. Wait for the scan to finish, or press F5."`
  - unreadable folder: `"The folder can't be read: <path>"` (the path as picked)
- Build: `dotnet build ModernMsfsAddonManager.slnx`; tests: `dotnet test ModernMsfsAddonManager.slnx [--filter FullyQualifiedName~<Name>]`.
- The branch is `plan-5d-settings`; spec, plan and code ship in one PR for issue #24.

## Review Focus

1. **A double-clicked Remove** (two `RemoveLibraryAsync` calls for the same folder and section at once): the second one changes nothing, returns null, and no error is shown. Test in Task 3.
2. **The same folder added with another case or a trailing backslash** (`C:\Lib\` after `c:\lib`) is the known folder: no second Library. Test in Task 3.
3. **A sibling folder with the same prefix** (`Lib` and `Lib2`): removing `Lib` leaves `Lib2`'s Packages Managed. Test in Task 3.
4. **The card dialog open across a Remove:** rename and the other edits return the gate text, the dialog stays open and shows it as its `Message` (a name committed by moving to another card or by closing goes to the banner, as today in 5c), and nothing throws. Tests in Task 4 (the session returns the text) and Task 6 (the dialog stays open and shows it).
5. **F5 pressed while the gate is closed:** the full run uses the saved list, and its discovery opens the gate. Test in Task 4.

---

### Task 1: Rank copies by the earliest registered Library that holds them

Spec goal 6, rule change in Core.

**Files:**
- Modify: `src/AddonManager.Core/Packages/PackageIndex.cs` (`LibraryRank`, its two callers)
- Test: `tests/AddonManager.Core.Tests/Packages/PackageIndexTests.cs`
- Test: `tests/AddonManager.Core.Tests/Cards/PackageCatalogTests.cs`

**Interfaces:**
- Produces: `PackageIndex.CopiesOf` and `AllCopies` ordered by the earliest registered Library whose path holds the copy (`PathNormalizer.IsUnder`), then by path. `PackageCopy.Library` stays the innermost Library.

- [ ] **Step 1: Write the failing tests** in `PackageIndexTests`.
  - Libraries: Outer `C:\Sim` (0), Lib `C:\Lib` (1), Inner `C:\Sim\Inner` (2); copies `x` at `C:\Sim\Inner\x` and `C:\Lib\x`.
  - The test changes each case's Library list and checks the order of `CopiesOf(x)`. Each case builds its copies with the innermost registered Library that holds them, as discovery does (`C:\Sim\Inner\x` carries Inner when Inner is registered, Outer otherwise).

```csharp
[Fact]
public void A_copy_is_ranked_by_the_earliest_registered_library_that_holds_it()
// CopiesOf(x) paths == [@"C:\Sim\Inner\x", @"C:\Lib\x"]; the first copy's Library == Inner

[Fact]
public void Adding_an_inner_or_an_outer_library_keeps_the_order_of_copies()
// [Outer, Lib] then [Outer, Lib, Inner]: the same order both times
// [Inner, Lib] then [Inner, Lib, Outer]: the same order both times

[Fact]
public void Removing_an_inner_library_with_a_third_ranked_between_moves_the_copy_after_the_third()
// [Inner, Lib, Outer]: Inner\x first; [Lib, Outer]: Lib\x first
```

- [ ] **Step 2: Write the failing test** in `PackageCatalogTests`.
  - `The_shown_library_of_a_nested_package_is_the_innermost`: the Libraries are Outer `C:\Sim\Addons` (registered first) and Inner `C:\Sim\Addons\Scenery`; a Package in Inner.
  - The Library the catalog gives for the Package is Inner. The innermost-tags case is already covered by `TagsTests.Tags_are_taken_below_the_innermost_library`. If the catalog test already passes, keep it as a guard.
- [ ] **Step 3: Run the tests.**
  - Run: `dotnet test ModernMsfsAddonManager.slnx --filter "FullyQualifiedName~PackageIndexTests|FullyQualifiedName~PackageCatalogTests"`
  - Expected: the first index test FAILs, and the second FAILs in its `[Outer, Lib, Inner]` case (the innermost rank puts `Lib\x` first once Inner is registered). The third passes under both rules; keep it as the guard for the goal 6 exception.
- [ ] **Step 4: Implement.**
  - Replace `LibraryRank(LibraryRoot)` with `LibraryRank(PackageCopy copy)`. It returns the lowest `i` where `PathNormalizer.IsUnder(copy.Path, Libraries[i].Path)`, or `int.MaxValue` when no Library holds the copy.
  - Use it in `byName` and in `AllCopies`.
  - Update the comments ("ordered by Library registration order") to say "by the earliest registered Library that holds it".
- [ ] **Step 5: Run the whole suite.**
  - Run: `dotnet test ModernMsfsAddonManager.slnx`
  - Expected: all PASS. If an existing test asserted the innermost rank, check it against spec 6.1 and update it, saying why in the commit message.
- [ ] **Step 6: Commit** `feat: rank copies by the earliest registered Library holding them (plan 5d)`

---

### Task 2: RegisterLibrary becomes a list edit; adoption goes through Start

Spec goal 4 and "The approach".

**Files:**
- Modify: `src/AddonManager.Core/Sync/SyncCoordinator.cs`
- Test: `tests/AddonManager.Core.Tests/Sync/SyncCoordinatorTests.cs` (the register tests and the test extension at the bottom)

**Interfaces:**
- Produces:
  - `public void RegisterLibrary(UserState state, string path, Category section)`: a new path is added last with that section, stored normalised (`PathNormalizer.Normalize`) as `FirstRunLibraries.Combine` does; a known path (`PathNormalizer.AreEqual`) gains the section in place; a section already registered changes nothing and saves nothing. It runs inside `store.BeginChange()` and calls `store.Save(state)` only when something changed. It uses no `PackageIndex` and no `community`.
  - `public void UnregisterLibrary(UserState state, string path, Category section)`: unchanged behaviour.
  - `RegisterOutcome` is deleted.
  - The test extension becomes `RegisterLibrary(this SyncCoordinator, UserState, LibraryRoot)` (no index), and it returns void.

- [ ] **Step 1: Rewrite the register tests** so adoption runs through `Start` with an index walked from the new list. Every existing test that calls `RegisterLibrary` gets one of these dispositions:
  - Delete `RegisterLibrary_repairs_the_stale_links_it_adopts` and `RegisterLibrary_leaves_the_stale_links_it_adopts_while_the_sim_runs`; their cases move to the `Start` tests below.
  - Delete `Registering_a_library_does_not_repair_a_pending_package` and `Registering_a_library_leaves_pending_packages_alone`. Pending only comes from older data, and `Start` flushes it by design (`Pending_from_a_previous_session_is_applied_once_at_start` covers that). Do not change `Start` to make a pending test pass.
  - `Registering_a_library_adopts_its_packages`, `A_link_to_another_copy_than_the_stored_active_copy_makes_the_linked_copy_active` and `A_stored_copy_that_vanished_gives_way_to_the_linked_copy`: register, then `Start` with the index walked from the new list; the same assertions.
  - `A_stored_copy_on_an_unreachable_library_gives_way_to_the_linked_copy` becomes `Start_after_registering_keeps_the_stored_choice_of_a_package_whose_stored_copy_is_on_an_unreachable_library`. `Reconciler.Diff` skips a Package for which `PackageFacts.IsLibraryNotFound` holds (5b: a Library that doesn't answer changes nothing; spec goal 4's deviation bullet). Assert `PackageState(false, onDrive.Path)` and no fs calls; then a second `Start` with an index where the drive is reachable turns "b" on with `bB.Path`. Do not weaken `IsLibraryNotFound` in `Start`.
  - `Registering_a_library_keeps_other_user_data_of_known_packages`: the same assertions, with a `Start` after the register.
  - `Registering_a_folder_for_another_section_keeps_its_position`: merge it into the new `Registering_a_known_folder_for_another_section_keeps_its_position` below and drop the `r.Repaired` assertion.
  - `Unregistering_a_library_keeps_user_data`: register, `Start`, then unregister; the same assertions. (`Unregistering_a_library_keeps_a_package_with_a_copy_elsewhere_on` doesn't call `RegisterLibrary` and stays as it is.)
  - The sim-running case of the deleted `RegisterLibrary_leaves_the_stale_links_it_adopts_while_the_sim_runs` behaves differently under `Start`: an off Package of the new folder stays off while the sim runs (`KeepCommunity` relinks a Moved row without storing it). It becomes `Start_after_registering_leaves_a_stale_entry_while_the_sim_runs` below.

```csharp
[Fact]
public void Registering_a_library_only_edits_the_list()
// RegisterLibrary(state, LibB): LibB is last in state.Libraries and in store.Load().Libraries; state.Packages and state.Snapshot are unchanged; fs.Calls is empty

[Fact]
public void Registering_a_known_folder_for_another_section_keeps_its_position()

[Fact]
public void Registering_a_registered_section_saves_nothing()   // store save count is unchanged

[Fact]
public void Start_after_registering_turns_on_a_linked_package_of_the_new_folder_with_the_linked_copy_active()

[Fact]
public void Start_after_registering_leaves_an_unlinked_package_of_the_new_folder_off()

[Fact]
public void Start_after_registering_keeps_the_stored_active_copy_of_a_package_linked_to_a_duplicate_copy_in_an_older_library()

[Fact]
public void Start_after_registering_repoints_the_stale_entry_of_an_eligible_off_package_and_turns_it_on()

[Fact]
public void Start_after_registering_leaves_the_stale_entry_of_a_not_shown_off_package()
// The pair is the spec 6.1 deviation. The Not shown set comes from a board in which the Package is in Board.NotShown.

[Fact]
public void Start_after_registering_leaves_a_stale_entry_while_the_sim_runs()
// the sim runs: the Package stays off, its Stale entry stays, RepairsWaiting is true
```

  `Registering_scenery_for_a_known_folder_then_settling_gives_one_eham_card` keeps its assertions, with the new signature.
- [ ] **Step 2: Run the tests.**
  - Run: `dotnet test ModernMsfsAddonManager.slnx --filter FullyQualifiedName~SyncCoordinatorTests`
  - Expected: compile error (the old signature), then FAIL on `Registering_a_library_only_edits_the_list`.
- [ ] **Step 3: Implement** the new `RegisterLibrary` and delete `RegisterOutcome`.
  - Remove what only the old `RegisterLibrary` used: the `only` parameters of `Reconciler.Adopt` and `Reconciler.StaleRepairs`, the `ChangeApplier.AcceptSnapshot(state, packages)` overload, and the Reconciler test of the `only` filter (`ReconcilerTests`). Correct `Reconciler.Adopt`'s summary, which mentions "a Library registered later", and the comment on its `EntryClass.Offline` branch ("a later registration keeps the stored choice").
  - Rewrite the XML docs of `RegisterLibrary` and `UnregisterLibrary`. Drop every remark that promises adoption or `Settlement.Apply` on the last completed input. State that adoption, settling and repairs belong to the next run's discovery (`Start`) and completion.
- [ ] **Step 4: Run the tests.** Run the Step 2 filter, then the whole suite. Expected: PASS.
- [ ] **Step 5: Commit** `refactor: make RegisterLibrary a list edit; adoption runs through Start (plan 5d)`

---

### Task 3: Session Add and Remove (save the list, then run)

Spec goals 2–5, 8–11.

**Files:**
- Create: `src/AddonManager.App/Session/AppSession.Libraries.cs` (a partial of `AppSession`)
- Modify:
  - `src/AddonManager.App/Session/IAppSession.cs`
  - `src/AddonManager.App/Session/SessionView.cs`
  - `src/AddonManager.App/Session/AppSession.cs` (`Publish`; `StartCoreAsync` and `CompleteFirstRunAsync` refresh `librariesView`)
  - `src/AddonManager.App/AppServices.cs` (`WrapCache`)
  - `src/AddonManager.Core/Packages/LibraryRoots.cs`
- Create: `tests/AddonManager.App.Tests/Session/GatedCache.cs`
- Test:
  - `tests/AddonManager.App.Tests/Session/AppSessionLibrariesTests.cs` (new). Move the setup helpers both files use (`FlakyStore`, `ToggleSim`, `NewSession`, `Until`, `Reload` and the like) from `AppSessionTests` into a shared `SessionHarness` class; do not duplicate them.
  - `tests/AddonManager.Core.Tests/Packages/LibraryRootTests.cs`
  - `tests/AddonManager.App.Tests/ViewModels/FakeSession.cs` and `FirstRunFakeSession.cs` (stub the new members)

**Interfaces:**
- Consumes:
  - `SyncCoordinator.RegisterLibrary(UserState, string, Category)` and `UnregisterLibrary(...)` (Task 2).
  - Task 1: `PackageIndex` ranks a copy by the earliest registered Library that holds it. The nested Add and Remove tests below only pass under that rule; if one fails, check that Task 1 is in the branch before changing session code or the test.
- Produces:
  - `SessionView`: `public IReadOnlyList<LibraryRoot> Libraries { get; init; } = [];` and `public CoverageReport? Coverage { get; init; }` (Coverage is filled in Task 5). `Publish` copies the session's current `librariesView` into every view it publishes. `librariesView` is a fresh list, refreshed only when the list changes (startup, first run, Add, Remove), so its reference changes exactly then.
  - `IAppSession`:
    - `string? LibraryRefusal(string folder)`: the `FirstRunLibraries.Refusal` rule against `Paths`, then the readability check (enumerate the folder's first entry; `IOException` or `UnauthorizedAccessException` gives `"The folder can't be read: <folder>"`). It returns null when the folder may be added.
    - `Task<string?> AddLibraryAsync(string path, Category section)`
    - `Task<string?> RemoveLibraryAsync(string path, Category section)`
  - `LibraryRoots.SameList(IReadOnlyList<LibraryRoot> a, IReadOnlyList<LibraryRoot> b)`: true when both have the same count and, at every position, `PathNormalizer.AreEqual` paths and equal `Sections` (`SequenceEqual`).
  - `AppServices.WrapCache`: `internal Func<IScanCache, IScanCache> WrapCache { get; set; } = c => c;`, applied to the `SqliteScanCache` in `UseSim`. This is a test seam for holding a run before its discovery.
  - `GatedCache(IScanCache inner)` (test helper): `Close()`, `Open()`, `int Waiting`, `FailNextLoad(Exception)`. Its `LoadAll` waits on the gate (30 s timeout, like `GatedReader`), then throws the armed exception once if one is set; the other members delegate.
- Behaviour of Add and Remove:
  - They run off the UI thread.
  - When the session is disposed they return null and do nothing, as `CompleteFirstRunAsync` returns quietly.
  - Outside the Ready phase they throw `InvalidOperationException`, as `CompleteFirstRunAsync` does for a wrong phase: Settings is only reachable in Ready, so this is a programming error, not a message for the user.
  - Add returns null at once, without calling `LibraryRefusal`, when `Current.Libraries` already registers that path (`PathNormalizer.AreEqual`) for that section: such a folder is ignored (spec goal 4), even when its drive or share is down.
  - Otherwise Add calls `LibraryRefusal` first, before the lock is taken: its readability check can block for tens of seconds on a share that is down. Only the list edit, the save and the publish run under the lock.
  - Under the lock each one copies the list, calls the coordinator, refreshes `librariesView` and publishes `view` (same Board).
  - On `UserDataException` they restore `State.Libraries` to the copy and return `e.Message`, and they start no run.
  - The list changed when `!LibraryRoots.SameList(copy, State.Libraries)` after the coordinator call; the coordinator methods stay void.
  - When the list changed, they request `RunAsync(false)` after the lock (not awaited), and they return null. A call that changes nothing returns null and starts no run.

- [ ] **Step 1: Write the failing tests.**
  - `LibraryRootTests`: `SameList_compares_paths_order_and_sections`. Cases: the same list is true; another order is false; the same path with other sections is false; another case or a trailing backslash is true.
  - `AppSessionLibrariesTests`. Wait for a run with `Until(() => session.HandledOutcomes > before)`. A test that checks the saved file before the run, or arms something for the run the change requests (`FailBeginCall`, `FailNextLoad`), must hold the run first: the run `AddLibraryAsync` and `RemoveLibraryAsync` request is not awaited, and its `Start` can save the adoption within milliseconds. Close a `GatedCache` (through `WrapCache`) before the change, check the file or arm the failure, then open the gate and wait.

```csharp
Add_saves_the_list_changes_nothing_else_and_its_run_adopts_the_new_folder
// first run with Lib; Lib2 holds a linked "b" and an unlinked "c"
// GatedCache closed before the Add; after Add, Reload() shows Lib2 last and otherwise equals the state from before the Add
// open the gate and wait for the run
// after the run: "b" is on and on a card, "c" is off and on a card (spec 6.5)

Add_of_a_known_folder_to_a_second_section_keeps_its_position_and_gives_the_newly_eligible_packages_cards

Add_of_the_same_folder_with_another_case_or_a_trailing_backslash_is_the_known_folder   // Review Focus 2

Add_refuses_a_folder_that_does_not_exist
// message == $"The folder can't be read: {path}"; the list is unchanged

Add_refuses_community_and_official_with_the_first_run_text

Remove_from_one_of_two_sections_keeps_cards_and_moves_unplaced_packages_to_not_shown

Remove_of_the_last_section_locks_carded_packages_forgets_uncarded_ones_and_gives_a_linked_not_shown_package_a_locked_card
// linked carded → External, unlinked carded → off; both locked "not in a registered Library"
// a carded Package whose folder is deleted → Not found

Remove_of_a_library_that_is_not_found_marks_carded_packages_not_found_forgets_the_rest_and_its_links_broken
// rename the Library folder away before the Remove; it also holds an uncarded Package, which is gone from Reload().Packages after the run

Remove_of_a_not_found_library_repoints_a_link_to_a_copy_in_another_registered_library   // 5b D10

Remove_of_lib_leaves_the_packages_of_lib2_managed   // Review Focus 3

Remove_of_the_folder_holding_the_active_copy_of_a_duplicate_copy_gives_way_to_the_other_copy_or_the_external_entry
// spec goal 5: Package "d" in Lib and Lib2, active copy in Lib2
// unlinked: after removing Lib2 the default rule picks Lib's copy
// linked to Lib2's copy: the link is now an External entry, and "d" is held by it

Remove_of_an_inner_folder_held_by_an_outer_library_changes_no_choice_no_active_copy_and_no_lock
// Inner is Scenery, Outer is Other; an uncarded Scenery Package under Inner ends in Board.NotShown after the run (spec goal 6: sections shrink to the outer Library's)

Add_of_an_inner_and_of_an_outer_folder_changes_no_stored_choice_or_default_active_copy   // a Duplicate copy case

Removing_the_last_library_leaves_no_managed_package
// spec goal 8: no Package is Managed; the wall holds Community entries, GSX profiles and the locked cards of Packages that were on cards
// (linked → External, unlinked → off, "not in a registered Library", as in goal 5); do not change the catalog to drop those cards

A_double_remove_changes_nothing_the_second_time   // Review Focus 1: two concurrent calls; both null; one Library fewer

Add_and_remove_work_while_the_sim_runs_and_the_stale_entry_waits_with_the_banner_line   // ToggleSim; view.LinksWaiting

A_locked_database_leaves_the_list_as_it_was_and_starts_no_run
// flakyStore with FailBeginCall; RequestedRuns is unchanged

A_failing_save_restores_the_list_in_memory   // ArmSaveFailure; RequestedRuns is unchanged

The_watcher_is_rebuilt_with_the_new_folders_after_the_run   // FakeWatchers: the latest watcher's paths include Lib2

The_view_carries_the_libraries_after_every_change
```

- [ ] **Step 2: Run the tests.**
  - Run: `dotnet test ModernMsfsAddonManager.slnx --filter "FullyQualifiedName~AppSessionLibrariesTests|FullyQualifiedName~LibraryRootTests"`
  - Expected: compile errors, then FAILs.
- [ ] **Step 3: Implement.**
  - `LibraryRoots.SameList`, the `SessionView` properties, the `IAppSession` members and `AppSession.Libraries.cs`.
  - Refresh `librariesView` in `StartCoreAsync` (after open) and in `CompleteFirstRunAsync` (after a successful save).
  - Stub the new members in both fakes: `FakeSession` records the Add and Remove calls and returns settable `AddMessage` and `RemoveMessage` (null by default), so view-model tests can return a refusal or a failed save.
  - `LibraryRefusal` with `Paths` null returns null; callers only reach it after `Paths` is set (`FirstRunViewModel.Add` returns early when `Paths` is null, as today).
  - Give both fakes a settable `Func<string, string?> Refuse` behind `LibraryRefusal`, defaulting to `FirstRunLibraries.Refusal` against their `Paths`, so view-model tests can return the "can't be read" text.
- [ ] **Step 4: Run the tests.** Run the Step 2 filter, then the whole suite. Expected: PASS. These tests start no overlapping runs (the watchers are fakes); runs that overlap are Task 4's.
- [ ] **Step 5: Commit** `feat: add and remove Libraries in the session, saved at once and followed by a run (plan 5d)`

---

### Task 4: Discard outdated discoveries and close the card-change gate

Spec "The approach" (outdated list) and goal 7.

**Files:**
- Modify:
  - `src/AddonManager.App/Session/AppSession.cs` (`OnDiscovered`, `Complete`)
  - `src/AddonManager.App/Session/AppSession.Changes.cs` (`Change<T>`)
  - `src/AddonManager.App/Session/AppSession.Libraries.cs`
- Test: `tests/AddonManager.App.Tests/Session/AppSessionLibrariesTests.cs`

**Interfaces:**
- Consumes: `LibraryRoots.SameList`, `AppServices.WrapCache`, `GatedCache` and the Add and Remove of Task 3.
- Produces:
  - `public const string LibrariesUpdatingText = "Libraries are being updated. Wait for the scan to finish, or press F5.";` on `AppSession`.
  - A private `bool librariesChanging`. Add and Remove set it when the list changed. It is cleared only where a board is published from a discovery whose list is `SameList` with `State.Libraries`:
    - in `OnDiscovered`, after `Start` returned and the view with the board was published (when `ShowsWallAtDiscovery`);
    - in `Complete`, after it published.
  - `OnDiscovered` returns right after the `disposed` check when `!SameList(discovery.Index.Libraries, State.Libraries)`. It sets no `latestDiscovery`, no watcher, no `Start` and no publish, so the old run's `Complete` is ignored by the existing `latestDiscovery` check.
  - `Complete` adds the same check for a run whose discovery matched but whose list changed before it completed. It does not count the outcome as handled, settles nothing and publishes nothing.
  - `Change<T>` returns `(default, LibrariesUpdatingText)` while `librariesChanging`, before it calls the change. This covers every card change, `Edit` included.

- [ ] **Step 1: Write the failing tests.**

```csharp
Between_a_change_and_the_next_discovery_every_card_change_is_refused_and_the_board_is_not_republished
// GatedCache closed after the first run; Remove
// SwitchCardAsync, RemoveAsync, RenameAsync, SetImageAsync, AddCodeAsync, RemoveCodeAsync, SplitAsync, MergeAsync,
// MoveToTabAsync and MoveToSectionAsync all return LibrariesUpdatingText
// view.Board is the same reference as before the Remove
// Open the gate and wait for the run: SwitchCardAsync returns null

The_card_dialogs_edits_get_the_gate_text_and_nothing_throws   // Review Focus 4: RenameAsync on the open card's ref

A_run_held_open_across_a_remove_completes_without_settling_or_publishing_and_the_queued_run_does_the_work
// GatedReader: hold the run after its discovery; Remove Lib2, which holds linked "b"
// open: the held run's completion settles and publishes nothing; the queued run's board shows "b" locked External; HandledOutcomes grew by one, not two

A_discovery_from_an_outdated_list_is_discarded
// GatedCache: hold a watcher-started run before its discovery; Remove Lib2, whose "b" has a Stale entry with a copy only in Lib2
// open: the Stale link is not re-pointed into Lib2 (machine.ListCommunity unchanged by the old run)
// and the old run runs no Start and publishes nothing: no view with a new Board reference is raised before the queued run's discovery,
// and flakyStore.BeginCalls grows only by the queued run's steps

An_add_followed_at_once_by_a_remove_of_the_same_folder_adopts_and_repairs_nothing_in_it
// GatedCache closed before the Add; Add Lib2 (a Stale link whose copy is only in Lib2, and a linked Package); Remove Lib2; open; wait for HandledOutcomes
// the link is not re-pointed and the linked Package is not adopted

A_start_that_throws_leaves_the_gate_closed
// GatedCache closed before the Remove; after it returns, FailBeginCall = BeginCalls + 1; open the gate
// SwitchCardAsync still returns LibrariesUpdatingText

A_run_that_fails_before_its_discovery_leaves_the_gate_closed
// GatedCache closed before the Remove; after it returns, FailNextLoad(new IOException()); open the gate
// SwitchCardAsync still returns LibrariesUpdatingText

F5_during_the_gate_runs_with_the_saved_list_and_opens_it   // Review Focus 5: RescanAsync(true)

A_crash_between_save_and_run_is_adopted_at_the_next_start
// GatedCache closed; Add Lib2 (linked "b"); Dispose before discovery
// open the gate after Dispose (the old run then fails quietly against the disposed database)
// a new session without a gated cache, StartAsync: "b" is on and on a card

Add_and_remove_during_a_run_request_one_more_run_with_the_newest_list
```

- [ ] **Step 2: Run the tests.** Run: `dotnet test ModernMsfsAddonManager.slnx --filter FullyQualifiedName~AppSessionLibrariesTests`. Expected: the new tests FAIL.
- [ ] **Step 3: Implement** the behaviour in the Interfaces block.
  - Extend the class remarks of `AppSession` with one sentence each on the discard rule and the gate.
- [ ] **Step 4: Run the tests.**
  - Run the Step 2 filter five times in a row (they are timing-sensitive), then the whole suite.
  - Expected: PASS every time.
- [ ] **Step 5: Commit** `feat: discard runs from an outdated Library list and refuse card changes until the saved list is discovered (plan 5d)`

---

### Task 5: Link coverage in the session view

Spec goals 12 and 13.

**Files:**
- Modify:
  - `src/AddonManager.App/Session/AppSession.cs` (`OnDiscovered`, `WithCurrentCommunity`, `Publish`)
  - `src/AddonManager.App/Session/AppSession.Libraries.cs`
- Test: `tests/AddonManager.App.Tests/Session/AppSessionLibrariesTests.cs`

**Interfaces:**
- Consumes: Task 3 (`SessionView.Coverage`, `AppSession.Libraries.cs`, `SessionHarness`) and Task 4 (the accepted-discovery path in `OnDiscovered`, the test file).
- Produces: `SessionView.Coverage = LinkCoverage.Measure(lastCommunity, State.Libraries)`. It is recomputed whenever the session reads Community (an accepted discovery, every `WithCurrentCommunity` read) or the list changes, and the same instance is published otherwise. A new instance with the same content is harmless: Settings only rebuilds its lists.
  - `lastCommunity` is the Community entries the session last read: `discovery.Community.Select(c => c.Entry)` at an accepted discovery, and the entries `WithCurrentCommunity` reads. Take the discovery's entries before `Start` is called, so the read `BuildBoard` makes after `Start`'s repairs overwrites them (spec goal 13: the coverage reflects the repairs).
  - `OnDiscovered` builds `next = view with {...}` and publishes only when `next` differs from `view`. Put the current `Coverage` and `Libraries` into `next` before that comparison (one helper used both there and in `Publish`), so a discovery that changes only the coverage is still published.
  - `ReadCommunity()` (the cached read) stays for the first-run screen only.

- [ ] **Step 1: Write the failing tests.**

```csharp
The_coverage_follows_the_libraries_after_an_add_and_a_remove
// Lib2 holds linked "b": Covered goes 0 → 1 after Add and back after Remove

The_coverage_follows_a_card_switch_the_app_makes   // Counted grows when the switch creates a link

A_community_change_by_another_tool_shows_in_the_coverage_only_at_the_next_discovery
// machine.Link without a run: Coverage unchanged; after RescanAsync(false): changed
```

- [ ] **Step 2: Run the tests.** Use the Task 4 filter. Expected: FAIL (Coverage is null).
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the tests.** Run the filter, then the whole suite. Expected: PASS.
- [ ] **Step 5: Commit** `feat: publish the link coverage with the session view (plan 5d)`

---

### Task 6: Settings view model and views; first-run screen shares them

Spec goals 1, 11, 12, 14 and "Reuse".

**Files:**
- Create:
  - `src/AddonManager.App/ViewModels/SettingsViewModel.cs`
  - `src/AddonManager.App/ViewModels/CoverageText.cs`
  - `src/AddonManager.App/Views/CoverageView.xaml(.cs)`
- Modify:
  - `src/AddonManager.App/ViewModels/FirstRunViewModel.cs`
  - `src/AddonManager.App/ViewModels/MainViewModel.cs` (remove `SettingsSection`, `SettingsLibraries`, `PackagesRoot`, `DatabaseFile` and `RefreshSettings`)
  - `src/AddonManager.App/Views/SettingsView.xaml(.cs)`
  - `src/AddonManager.App/Views/FirstRunView.xaml`
  - `src/AddonManager.App/Views/LibrarySection.xaml.cs` (the summary says "first-run screen and Settings")
  - `src/AddonManager.App/MainWindow.xaml(.cs)`
  - `src/AddonManager.App/App.xaml.cs`
- Test:
  - `tests/AddonManager.App.Tests/ViewModels/SettingsViewModelTests.cs` (new)
  - `FirstRunViewModelTests.cs`
  - `MainViewModelTests.cs` (move any Settings tests to the new file)

**Interfaces:**
- Consumes: `IAppSession.LibraryRefusal`, `AddLibraryAsync`, `RemoveLibraryAsync`, `SessionView.Libraries` (Task 3), `AppSession.LibrariesUpdatingText` (Task 4) and `SessionView.Coverage` (filled in Task 5). Task 6 starts after Task 5.
- Produces:
  - `CoverageText`, a static class:
    - `NotCoveredTitle` and `NotCountedTitle` (moved from `FirstRunViewModel`, same text);
    - `static (string Summary, IReadOnlyList<string> NotCovered, IReadOnlyList<string> NotCounted) From(CoverageReport report)`, with the formats `FirstRunViewModel.Recompute` uses today (`"{Covered} of {Counted} links covered"`, `"{Name} ({Target})"`, `Name`).
  - Both view models expose the same coverage members: `string? Coverage`, `IReadOnlyList<string> NotCovered`, `bool HasNotCovered`, `IReadOnlyList<string> NotCounted`, `bool HasNotCounted`. `CoverageView` binds to these names on its DataContext.
  - `SettingsViewModel(IAppSession session, Action<Action> post, Func<string?> pickFolder)`:
    - `IReadOnlyList<string> Scenery`, `Aircraft` and `Other`;
    - commands `AddScenery`, `AddAircraft`, `AddOther`, `RemoveScenery(string)`, `RemoveAircraft(string)` and `RemoveOther(string)`;
    - `string? Message` (the refusal or failed save from the last command; cleared by the next command that succeeds);
    - `string? PackagesRoot` (`session.Paths?.PackagesPath`) and `string DatabaseFile` (`session.DatabaseFile`), read in the constructor and on every refresh, as `MainViewModel.RefreshSettings` does today; plus the coverage members.
    - The constructor applies `session.Current`, as `FirstRunViewModel` does.
    - It refreshes on `session.Changed` (posted, reading `session.Current`, coalesced the way `FirstRunViewModel.OnSessionChanged` does). It refreshes only when `Libraries` or `Coverage` is a new reference.
    - It never reads `session.State`.
  - `FirstRunViewModel.Add` uses `session.LibraryRefusal(folder)` instead of calling `FirstRunLibraries.Refusal`, off the UI thread (`await Task.Run(() => session.LibraryRefusal(folder))`, so the Add commands become async). The readability check exists for a share that is down, and enumerating one can block for tens of seconds; the first-run window must not freeze meanwhile. It still returns early when `Paths` is null, as today, and it checks `section.Any(f => PathNormalizer.AreEqual(f, folder))` before calling `LibraryRefusal`, so a folder already in the section is ignored without a readability check.
  - The `Note` property and its `TextBlock` are deleted (goal 14).

- [ ] **Step 1: Write the failing tests** (FakeSession).

```csharp
SettingsViewModelTests:
Sections_list_the_folders_registered_for_each_section_from_the_view
Add_passes_the_picked_folder_and_section_to_the_session
A_refusal_or_failed_save_is_shown_as_the_message_and_the_next_success_clears_it
A_cancelled_pick_calls_nothing
Adding_a_folder_already_in_the_section_shows_no_message   // the session returns null; Message is null
Remove_passes_the_folder_and_section
The_coverage_text_follows_the_view   // "1 of 2 links covered", NotCovered and NotCounted lines
Refreshes_when_only_the_libraries_changed   // same Board reference, new Libraries

FirstRunViewModelTests:
Add_shows_the_sessions_refusal_for_an_unreadable_folder
// update the title assertion to CoverageText.NotCoveredTitle
// convert every Add…Command.Execute(null) in this file to await …ExecuteAsync(null): the Add commands become async

MainViewModelTests (Review Focus 4):
The_card_dialog_stays_open_and_shows_the_gate_text
// FakeSession returns LibrariesUpdatingText with an unchanged board for a rename committed by NameLostFocusAsync: CardDialog is still set and its Message == LibrariesUpdatingText
// keep 5c's routing: do not send dialog refusals to the banner (only a name committed by moving to another card or by closing goes there)
// a guard: it may pass before the change (NameLostFocusAsync already sets Message); do not change working code to make it red
```

- [ ] **Step 2: Run the tests.** Run: `dotnet test ModernMsfsAddonManager.slnx --filter "FullyQualifiedName~SettingsViewModelTests|FullyQualifiedName~FirstRunViewModelTests|FullyQualifiedName~MainViewModelTests"`. Expected: compile errors, then FAILs.
- [ ] **Step 3: Implement the view models.**
- [ ] **Step 4: Implement the views.**
  - `CoverageView` holds the coverage block that is now in `FirstRunView.xaml` (summary, Not covered, Not counted), and both screens use it.
  - `SettingsView`:
    - the three `LibrarySection` controls bound to `SettingsViewModel`;
    - `Message` in `#FFB000`, below the sections;
    - `CoverageView`;
    - then the read-only Packages folder and Database lines;
    - and "More settings come in a later version."
  - `SettingsView` gets its own DataContext in code-behind, the way `FirstRunView` does in `MainWindow`:
    - in `MainWindow.xaml`, move the `ShowSettings` visibility binding off the `SettingsView` element onto a wrapping `Grid`, as for `FirstRunView` (the comment above it explains why: the container binds to `MainViewModel`, the view inside to its own view model). Left on the element, the binding would resolve against `SettingsViewModel`, fail silently and leave Settings visible over the wall;
    - name the inner view `x:Name="Settings"` and set its DataContext in the `MainWindow` constructor, which gains a `SettingsViewModel` parameter.
  - `App.xaml.cs` creates the `SettingsViewModel` with `PickFolder` and passes it to `MainWindow`.
- [ ] **Step 5: Run the tests.** Run the Step 2 filter, then the whole suite and `dotnet build ModernMsfsAddonManager.slnx`. Expected: PASS, with no new warnings.
- [ ] **Step 6: Commit** `feat: edit Libraries and see the link coverage in Settings (plan 5d)`

---

### Task 7: Docs and the manual check

**Files:**
- Modify:
  - `CLAUDE.md` (project status: 5d is implemented, manual check pending; 5e (#29) is next)
  - `README.md` (Settings changes the Libraries)
  - `ANALYS.md` (the 5d section: implemented, with the date; manual check pending)
  - `GLOSSARY.md` (only if a term changed)

- [ ] **Step 1: Update the docs.** CRLF.
- [ ] **Step 2: Commit** `docs: record plan 5d in CLAUDE.md, README and the analysis`
- [ ] **Step 3: Hand-off to Rickard (not a subagent step).** The controller asks Rickard for the manual check below after the commit, and changes "manual check pending" to done in `CLAUDE.md` and `ANALYS.md` only when he confirms it. Do this on the development machine with `dotnet run --project src/AddonManager.App -- --data-dir <folder>` and the folders from `tools/dev-check/New-TestPackages.ps1`. Steps from the spec's Testing section:
  1. Add a folder and see its cards appear.
  2. Add it to a second section.
  3. Remove it from one section, then from all, and see the cards stay, locked.
  4. Add a nested folder and remove it again.
  5. Try a card switch right after a Remove: it gives the gate text.
  6. Pick a folder whose read permission was removed (Properties → Security → Deny "List folder contents" for your user), or one on a share that is down: "The folder can't be read: <path>" is shown, in Settings and on the first-run screen of a fresh `--data-dir`.
