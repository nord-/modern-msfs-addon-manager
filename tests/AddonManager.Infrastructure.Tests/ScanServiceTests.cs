using AddonManager.Core.Community;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using AddonManager.Infrastructure.Tests.Fakes;

namespace AddonManager.Infrastructure.Tests;

public sealed class ScanServiceTests : IDisposable
{
    private static readonly TimeSpan Bound = TimeSpan.FromSeconds(10);

    private sealed class FakeSimManaged(List<string> folders) : ISimManagedPackages
    {
        public IReadOnlyList<string> PackageFolders() => folders;
    }

    private readonly TempFolder temp = new();
    private readonly GatedContentReader reader = new();
    private readonly InMemoryScanCache cache = new();
    private readonly List<string> simFolders = [];
    private readonly string community;
    private readonly ScanService service;
    private readonly UserState state;

    // Three Library Packages plus one Sim-managed Package.
    private const int TargetCount = 4;
    private readonly string simPackage;

    public ScanServiceTests()
    {
        community = Directory.CreateDirectory(Path.Combine(temp.Root, "community")).FullName;
        Package("lib", "p1");
        Package("lib", "p2");
        Package("lib", "p3");
        simPackage = Package("official", "asobo-sim");
        simFolders.Add(simPackage);
        state = new UserState { Libraries = [new LibraryRoot(Path.Combine(temp.Root, "lib"))] };
        service = new ScanService(reader, cache, community, new FakeSimManaged(simFolders));
    }

    public void Dispose()
    {
        service.Dispose();
        temp.Dispose();
    }

    private string Package(string folder, string name, string contentType = "SCENERY")
    {
        var path = Directory.CreateDirectory(Path.Combine(temp.Root, folder, name)).FullName;
        File.WriteAllText(Path.Combine(path, "manifest.json"), $$"""{"title":"{{name}}","content_type":"{{contentType}}"}""");
        return path;
    }

    private static UserState StateWith(params string[] libraryPaths) => new() { Libraries = [.. libraryPaths.Select(p => new LibraryRoot(p))] };

    private string LibPath(string folder) => Path.Combine(temp.Root, folder);

    private static string Key(string path) => PathNormalizer.Normalize(path);

    private static Task<T> Bounded<T>(Task<T> task) => task.WaitAsync(Bound);

    private static IEnumerable<string> Names(ScanOutcome outcome) => outcome.Content.Contents.Select(c => c.Name.Value);

    [Fact]
    public async Task A_run_reads_the_gsx_folder()
    {
        var gsx = Directory.CreateDirectory(Path.Combine(temp.Root, "gsx")).FullName;
        File.WriteAllText(Path.Combine(gsx, "eham.ini"), "");
        using var withGsx = new ScanService(reader, cache, community, new FakeSimManaged(simFolders), gsx);

        var outcome = await Bounded(withGsx.RunAsync(state, false));

        Assert.True(outcome.Gsx.Found);
        Assert.Equal("eham", Assert.Single(outcome.Gsx.Profiles).Name.Value);
    }

    [Fact]
    public async Task The_completed_input_carries_the_run()
    {
        var gsx = Directory.CreateDirectory(Path.Combine(temp.Root, "gsx")).FullName;
        File.WriteAllText(Path.Combine(gsx, "eham.ini"), "");
        using var withGsx = new ScanService(reader, cache, community, new FakeSimManaged(simFolders), gsx);

        var outcome = await Bounded(withGsx.RunAsync(state, false));
        var input = outcome.ToBoardInput();

        Assert.True(input.ScanComplete);
        Assert.Equal("eham", Assert.Single(input.Profiles).Name.Value);
    }

    [Fact]
    public async Task A_run_without_a_gsx_folder_reports_it_missing()
    {
        var withoutFolder = await Bounded(service.RunAsync(state, false));
        using var absent = new ScanService(reader, cache, community, new FakeSimManaged(simFolders), Path.Combine(temp.Root, "nope"));
        var withAbsentFolder = await Bounded(absent.RunAsync(state, false));

        Assert.False(withoutFolder.Gsx.Found);
        Assert.False(withAbsentFolder.Gsx.Found);
    }

    [Fact]
    public async Task Discovery_is_reported_before_content_is_read()
    {
        var markerCallsAtDiscovery = -1;
        var discoveredTargets = 0;

        await Bounded(service.RunAsync(state, false, new ScanCallbacks(OnDiscovered: d =>
        {
            markerCallsAtDiscovery = reader.MarkerCalls;
            discoveredTargets = d.Targets.Count;
        })));

        Assert.Equal(0, markerCallsAtDiscovery);
        Assert.Equal(TargetCount, discoveredTargets);
        Assert.Equal(TargetCount, reader.MarkerCalls);
    }

    [Fact]
    public async Task A_call_during_a_run_joins_it()
    {
        reader.Gate = new SemaphoreSlim(0);
        var first = service.RunAsync(state, false);
        var second = service.RunAsync(state, false);
        var third = service.RunAsync(state, true);
        reader.Gate.Release(int.MaxValue);
        await Bounded(Task.WhenAll(first, second, third));

        Assert.Same(first, second);
        Assert.Same(first, third);
        Assert.Equal(TargetCount, reader.MarkerCalls);   // one run
        Assert.Equal(1, reader.MaxConcurrentMarkerCalls);
        Assert.Equal(1, cache.LoadCount);
    }

    [Fact]
    public async Task A_package_whose_marker_is_unchanged_is_reused()
    {
        await Bounded(service.RunAsync(state, false));
        var afterFirst = reader.ReadCalls;

        var second = await Bounded(service.RunAsync(state, false));

        Assert.Equal(afterFirst, reader.ReadCalls);
        Assert.Equal(TargetCount, second.Content.Reused);
    }

    private async Task<BoardInput> ScannedAsync() => (await Bounded(service.RunAsync(state, false))).ToBoardInput();

    private Task<ScanOutcome> ScanOnlyAsync(BoardInput input, bool full, params string[] folders)
        => Bounded(service.RunAsync(state, full, only: new KnownPackages(input, folders)));

    private string InLib(string name) => Path.Combine(LibPath("lib"), name);

    private void Retitle(string name, string title)
        => File.WriteAllText(Path.Combine(InLib(name), "manifest.json"), $$"""{"title":"{{title}}","content_type":"SCENERY"}""");

    private static IEnumerable<string> Titles(IEnumerable<PackageContent> contents) => contents.Select(c => c.Manifest.Title!);

    [Fact]
    public async Task A_scan_with_a_list_reads_only_those_folders()
    {
        var input = await ScannedAsync();
        var reads = reader.ReadCalls;
        Retitle("p1", "p1 new");
        Retitle("p2", "p2 new");

        var outcome = await ScanOnlyAsync(input, full: true, InLib("p1"));

        Assert.Equal(reads + 1, reader.ReadCalls);
        Assert.Equal(input.Contents.Select(c => c.Path), outcome.Content.Contents.Select(c => c.Path));
        Assert.Equal(["p1 new", "p2", "p3", "asobo-sim"], Titles(outcome.ToBoardInput().Contents));
        Assert.Equal(TargetCount, cache.LoadAll().Count);
        Assert.True(outcome.Content.Changed);
    }

    [Fact]
    public async Task A_scan_with_a_list_adds_a_new_package_and_removes_one_that_is_gone()
    {
        var input = await ScannedAsync();
        Package("lib", "p4");
        Directory.Delete(InLib("p2"), true);

        var next = (await ScanOnlyAsync(input, full: false, InLib("p4"), InLib("p2"))).ToBoardInput();

        string[] expected = ["p1", "p3", "p4"];
        Assert.Equal(expected, next.Index.AllCopies.Select(c => c.Name.Value));
        Assert.Equal(["p1", "p3", "asobo-sim", "p4"], next.Contents.Select(c => c.Name.Value));
        Assert.Equal(["asobo-sim", .. expected], cache.LoadAll().Select(c => c.Name.Value).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_folder_outside_every_library_or_in_one_that_does_not_answer_is_left_as_it_was()
    {
        var input = await ScannedAsync();
        var reads = reader.ReadCalls;
        var outside = Package("elsewhere", "stray");
        var p1 = InLib("p1");
        Directory.Move(LibPath("lib"), LibPath("unplugged"));

        var outcome = await ScanOnlyAsync(input, full: true, outside, p1);

        Assert.Equal(reads, reader.ReadCalls);
        Assert.False(outcome.Content.Changed);
        Assert.Equal(input.Contents.Select(c => c.Path), outcome.Content.Contents.Select(c => c.Path));
        Assert.Equal(input.Index.AllCopies, outcome.Discovery.Index.AllCopies);
    }

    [Fact]
    public async Task A_scan_with_an_empty_list_reads_the_gsx_folder_and_no_package()
    {
        var gsx = Directory.CreateDirectory(Path.Combine(temp.Root, "gsx")).FullName;
        using var withGsx = new ScanService(reader, cache, community, new FakeSimManaged(simFolders), gsx);
        var input = (await Bounded(withGsx.RunAsync(state, false))).ToBoardInput();
        var (markers, loads) = (reader.MarkerCalls, cache.LoadCount);
        File.WriteAllText(Path.Combine(gsx, "EHAM-x.ini"), "[x]");

        var outcome = await Bounded(withGsx.RunAsync(state, true, only: new KnownPackages(input, [])));

        Assert.Equal((markers, loads), (reader.MarkerCalls, cache.LoadCount));
        Assert.Single(outcome.Gsx.Profiles);
        Assert.False(outcome.Content.Changed);
    }

    [Fact]
    public async Task Discovery_is_reported_with_the_whole_index_also_with_a_list()
    {
        var input = await ScannedAsync();
        DiscoveryOutcome? reported = null;

        await Bounded(service.RunAsync(state, false, new ScanCallbacks(OnDiscovered: d => reported = d),
            new KnownPackages(input, [InLib("p1")])));

        Assert.Equal(["p1", "p2", "p3"], reported!.Index.AllCopies.Select(c => c.Name.Value));
    }

    private static PackageMemo MemoAt(string path)
        => new(path, PackageSource.Library, "x", null, null, null, [], []);

    [Fact]
    public async Task A_call_after_the_run_finished_starts_a_new_run()
    {
        var first = service.RunAsync(state, false);
        await Bounded(first);
        var second = service.RunAsync(state, false);
        await Bounded(second);

        Assert.NotSame(first, second);
        Assert.Equal(2 * TargetCount, reader.MarkerCalls);
    }

    [Fact]
    public async Task Cancelling_one_caller_does_not_cancel_the_shared_run()
    {
        reader.Gate = new SemaphoreSlim(0);
        using var cancel = new CancellationTokenSource();

        var first = service.RunAsync(state, false);
        var second = service.RunAsync(state, false, cancellationToken: cancel.Token);
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Bounded(second));
        reader.Gate.Release(int.MaxValue);

        Assert.NotNull(await Bounded(first));
        Assert.Equal(TargetCount, reader.MarkerCalls);   // the run still ran to the end
    }

    [Fact]
    public async Task Cancelling_the_caller_of_the_run_in_progress_does_not_cancel_it()
    {
        reader.Gate = new SemaphoreSlim(0);
        using var cancel = new CancellationTokenSource();

        var first = service.RunAsync(state, false, cancellationToken: cancel.Token);
        var sharer = service.RunAsync(state, false);
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Bounded(first));
        reader.Gate.Release(int.MaxValue);

        Assert.NotNull(await Bounded(sharer));
        Assert.Equal(TargetCount, reader.MarkerCalls);
    }

    [Fact]
    public async Task Changing_state_during_a_run_does_not_affect_it()
    {
        reader.Gate = new SemaphoreSlim(0);

        var run = service.RunAsync(state, false);
        state.Libraries.Clear();
        reader.Gate.Release(int.MaxValue);
        var outcome = await Bounded(run);

        Assert.Contains("p1", Names(outcome));
    }

    [Fact]
    public async Task A_faulted_run_releases_the_slot()
    {
        reader.ThrowOnFirstMarker(new InvalidOperationException());

        await Assert.ThrowsAsync<InvalidOperationException>(() => Bounded(service.RunAsync(state, false)));

        Assert.NotNull(await Bounded(service.RunAsync(state, false)));
    }

    [Fact]
    public async Task A_faulted_run_faults_every_caller_that_shares_it()
    {
        reader.ThrowOnFirstMarker(new InvalidOperationException());
        reader.Gate = new SemaphoreSlim(0);
        var first = service.RunAsync(state, false);
        var second = service.RunAsync(state, false);
        reader.Gate.Release(int.MaxValue);

        Assert.Same(first, second);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Bounded(first));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Bounded(second));
    }

    [Fact]
    public async Task Sim_managed_targets_are_scanned()
    {
        var outcome = await Bounded(service.RunAsync(state, false));
        var d = outcome.Discovery;

        Assert.Contains("asobo-sim", Names(outcome));
        Assert.Contains(d.Targets, t => t.Source == PackageSource.SimManaged);
    }

    [Fact]
    public async Task Unreachable_library_content_is_kept()
    {
        Package("libB", "offline-pkg");
        var both = StateWith(LibPath("lib"), LibPath("libB"));
        await Bounded(service.RunAsync(both, false));
        Directory.Delete(LibPath("libB"), recursive: true);

        var kept = await Bounded(service.RunAsync(both, false));
        Assert.Contains("offline-pkg", Names(kept));
        Assert.Equal([new LibraryRoot(LibPath("libB"))], kept.Discovery.Index.Unreachable);

        // Once the Library is no longer registered its content goes.
        var gone = await Bounded(service.RunAsync(StateWith(LibPath("lib")), false));
        Assert.DoesNotContain("offline-pkg", Names(gone));
        Assert.DoesNotContain(cache.LoadAll(), c => c.Name.Value == "offline-pkg");
    }

    [Fact]
    public async Task Content_of_a_reachable_library_that_vanished_is_not_kept()
    {
        var gone = Package("lib", "doomed");
        await Bounded(service.RunAsync(state, false));
        Directory.Delete(gone, recursive: true);

        var outcome = await Bounded(service.RunAsync(state, false));

        Assert.DoesNotContain("doomed", Names(outcome));
    }

    // Every user row, as text, so the test sees whether a run changed what a save would write.
    private static string Dump(UserDataDatabase db)
        => db.Read(c =>
        {
            var text = new System.Text.StringBuilder();
            foreach (var table in new[] { "library", "card", "card_code", "package", "setting" })
            {
                using var cmd = c.CreateCommand();
                cmd.CommandText = $"SELECT * FROM {table}";
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                    text.Append(table).Append(':').AppendJoin('|', Enumerable.Range(0, reader.FieldCount).Select(i => reader.GetValue(i))).AppendLine();
            }

            return text.ToString();
        });

    [Fact]
    public async Task User_state_is_not_saved_and_community_is_unchanged()
    {
        File.WriteAllText(Path.Combine(community, "stray.txt"), "x");
        Directory.CreateDirectory(Path.Combine(community, "fixed-pkg"));
        File.WriteAllText(Path.Combine(community, "fixed-pkg", "manifest.json"), "{}");
        new JunctionFileSystem().CreateJunction(Path.Combine(community, "p1"), Path.Combine(LibPath("lib"), "p1"));
        using var userData = UserDataDatabase.Open(Path.Combine(temp.Root, "state.db"));
        var store = new SqliteUserStateStore(userData);
        store.Save(state);
        var stateBefore = Dump(userData);
        var communityBefore = Describe(community);

        await Bounded(service.RunAsync(state, true));

        store.Save(state);
        Assert.Equal(stateBefore, Dump(userData));
        Assert.Empty(state.Packages);
        Assert.Equal(communityBefore, Describe(community));
    }

    [Fact]
    public async Task Community_entries_are_scanned_before_library_packages()
    {
        Directory.CreateDirectory(Path.Combine(community, "fixed-pkg"));
        File.WriteAllText(Path.Combine(community, "fixed-pkg", "manifest.json"), "{\"content_type\":\"SCENERY\"}");

        var d = (await Bounded(service.RunAsync(state, false))).Discovery;

        Assert.Equal("fixed-pkg", d.Targets[0].Name.Value);
    }

    [Fact]
    public async Task The_cache_gives_the_input_of_the_last_scan()
    {
        Assert.Null(service.FromCache(state));
        Directory.CreateDirectory(Path.Combine(community, "fixed-pkg"));
        File.WriteAllText(Path.Combine(community, "fixed-pkg", "manifest.json"), "{\"content_type\":\"SCENERY\"}");
        new JunctionFileSystem().CreateJunction(Path.Combine(community, "a-link"), Path.Combine(LibPath("lib"), "p2"));
        var scanned = (await Bounded(service.RunAsync(state, false))).ToBoardInput();

        var cached = service.FromCache(state)!;

        Assert.True(cached.ScanComplete);
        Assert.Equal(scanned.Contents.Select(c => c.Path), cached.Contents.Select(c => c.Path));
        Assert.Equal(scanned.Index.AllCopies.Select(c => (c.Name, c.Path, c.Library)), cached.Index.AllCopies.Select(c => (c.Name, c.Path, c.Library)));
        Assert.Equal(scanned.Community.Select(e => (e.Entry.Name, e.Case)), cached.Community.Select(e => (e.Entry.Name, e.Case)));
    }

    [Fact]
    public async Task The_cache_leaves_out_what_no_library_holds_and_keeps_an_unreachable_ones_content()
    {
        await Bounded(service.RunAsync(state, false));

        var removed = service.FromCache(StateWith())!;
        Assert.Equal(["asobo-sim"], removed.Contents.Select(c => c.Name.Value));
        Assert.Empty(removed.Index.AllCopies);

        Directory.Move(LibPath("lib"), LibPath("unplugged"));
        var unreachable = service.FromCache(state)!;
        Assert.Equal(TargetCount, unreachable.Contents.Count);
        Assert.Empty(unreachable.Index.AllCopies);
        Assert.Single(unreachable.Index.Unreachable);
    }

    [Fact]
    public async Task Elapsed_covers_the_whole_run()
    {
        var outcome = await Bounded(service.RunAsync(state, false));

        Assert.True(outcome.Elapsed > TimeSpan.Zero);
    }

    [Fact]
    public async Task Progress_is_reported_for_every_target()
    {
        var reports = new List<ScanProgress>();
        var progress = new SynchronousProgress<ScanProgress>(reports.Add);

        await Bounded(service.RunAsync(state, false, new ScanCallbacks(Progress: progress)));

        Assert.Equal(TargetCount, reports.Count);
        Assert.Equal(TargetCount, reports[^1].Done);
    }

    [Fact]
    public async Task Dispose_cancels_the_run_in_progress()
    {
        reader.Gate = new SemaphoreSlim(0);
        var first = service.RunAsync(state, false);
        var second = service.RunAsync(state, false);

        service.Dispose();
        reader.Gate.Release(int.MaxValue);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Bounded(first));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Bounded(second));
        Assert.True(reader.MarkerCalls <= 1);
    }

    [Fact]
    public void A_call_after_dispose_throws()
    {
        service.Dispose();

        Assert.Throws<ObjectDisposedException>(() => { _ = service.RunAsync(state, false); });
    }

    [Fact]
    public async Task A_link_into_a_folder_discovery_could_not_list_is_Other_in_the_outcome()
    {
        var hidden = Package(@"lib\closed", "hidden");
        new JunctionFileSystem().CreateJunction(Path.Combine(community, "hidden"), hidden);
        var closed = new DirectoryInfo(Path.GetDirectoryName(hidden)!);
        var user = System.Security.Principal.WindowsIdentity.GetCurrent().User!;
        var deny = new System.Security.AccessControl.FileSystemAccessRule(
            user,
            System.Security.AccessControl.FileSystemRights.ListDirectory,
            System.Security.AccessControl.AccessControlType.Deny);
        var security = closed.GetAccessControl();
        security.AddAccessRule(deny);
        closed.SetAccessControl(security);

        try
        {
            var outcome = await Bounded(service.RunAsync(state, false));

            Assert.Equal([Key(closed.FullName)], outcome.Discovery.Inaccessible);
            Assert.Equal(EntryCase.Other, outcome.Discovery.Community.Single(e => e.Entry.Name == "hidden").Case);
        }
        finally
        {
            security = closed.GetAccessControl();
            security.RemoveAccessRule(deny);
            closed.SetAccessControl(security);
        }
    }

    private static string Describe(string folder)
        => string.Join("\n", Directory.EnumerateFileSystemEntries(folder, "*", new EnumerationOptions { RecurseSubdirectories = false, AttributesToSkip = 0 })
            .Order()
            .Select(p => $"{p}|{new FileInfo(p).Attributes}|{File.GetLastWriteTimeUtc(p).Ticks}"));

    private sealed class SynchronousProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }
}
