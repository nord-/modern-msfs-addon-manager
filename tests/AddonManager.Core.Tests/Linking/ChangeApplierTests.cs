using AddonManager.Core.Linking;
using AddonManager.Core.Packages;
using AddonManager.Core.Tests.Fakes;
using static AddonManager.Core.Tests.TestData;

namespace AddonManager.Core.Tests.Linking;

public class ChangeApplierTests
{
    private const string CommunityPath = @"C:\MSFS\Community";

    private static readonly PackageName Foo = new("foo");

    private readonly PackageCopy foo = Copy("foo", @"C:\Lib\foo", new LibraryRoot(@"C:\Lib"));
    private readonly PackageCopy fooNeofly = Copy("foo", lib: Neofly);
    private readonly PackageCopy bar = Copy("bar"), good = Copy("good");

    private readonly FakeCommunity community = new();
    private readonly FakeLinkFileSystem fs;
    private readonly FakeSim sim = new();
    private readonly PackageIndex index;
    private readonly ChangeApplier applier;

    public ChangeApplierTests()
    {
        fs = new FakeLinkFileSystem(community);
        index = new PackageIndex([foo, fooNeofly, bar, good], [foo.Library, SimAddons, Neofly]);
        applier = new ChangeApplier(fs, community, sim, CommunityPath);
    }

    private static string C(string name) => Path.Combine(CommunityPath, name);

    private static Dictionary<PackageName, bool> On(params string[] names) => names.ToDictionary(n => new PackageName(n), _ => true);

    private static Dictionary<PackageName, bool> Off(params string[] names) => names.ToDictionary(n => new PackageName(n), _ => false);

    [Fact]
    public void SetChoices_changes_the_link()
    {
        var r = applier.SetChoices(index, On("foo"));

        Assert.Equal([new FsCall(FsCallKind.Create, C("foo"), foo.Path)], fs.Calls);
        Assert.Equal([Foo], r.Applied);
        Assert.Equal(foo.Path, community.TargetOf("foo"));
    }

    [Fact]
    public void Turning_off_removes_every_link_to_the_package_once_in_the_result()
    {
        community.AddJunction("foo", foo.Path);
        community.AddJunction("foo-linker", foo.Path);

        var r = applier.SetChoices(index, Off("foo"));

        Assert.Equal([FsCallKind.Remove, FsCallKind.Remove], fs.Calls.Select(c => c.Kind));
        Assert.False(community.Has("foo"));
        Assert.False(community.Has("foo-linker"));
        Assert.Equal([Foo], r.Applied);
    }

    [Fact]
    public void Turning_on_over_a_taken_name_fails()
    {
        community.AddDirectory("foo", hasManifest: true);

        var r = applier.SetChoices(index, On("foo"));

        Assert.Equal((Foo, "'foo' already exists."), r.Failed.Single());
        Assert.Empty(fs.Calls);
        Assert.Empty(r.Applied);
    }

    [Fact]
    public void Turning_off_a_taken_name_never_touches_the_holder()
    {
        community.AddDirectory("foo", hasManifest: true);

        var r = applier.SetChoices(index, Off("foo"));

        Assert.Empty(fs.Calls);
        Assert.Empty(r.Failed);
        Assert.True(community.Has("foo"));
    }

    [Fact]
    public void A_failed_link_is_reported_and_other_packages_still_apply()
    {
        fs.FailOn("foo", error: new NotSupportedException("unexpected"));

        var r = applier.SetChoices(index, On("foo", "good"));

        Assert.Equal(Foo, r.Failed.Single().Package);
        Assert.Equal([new PackageName("good")], r.Applied);
        Assert.True(community.Has("good"));
    }

    [Fact]
    public void RepairBrokenLinks_repoints_every_broken_link_that_has_a_copy()
    {
        community.AddJunction("foo", @"E:\Gone\foo", targetExists: false);
        community.AddJunction("orphan", @"E:\Gone\orphan", targetExists: false);

        var r = applier.RepairBrokenLinks(index);

        Assert.Equal([Foo], r.Applied);
        Assert.Equal(foo.Path, community.TargetOf("foo"));
        Assert.Equal(@"E:\Gone\orphan", community.TargetOf("orphan"));
    }

    [Fact]
    public void RepairBrokenLinks_repoints_a_broken_link_also_when_another_link_already_makes_the_package_on()
    {
        community.AddJunction("foo", @"E:\Gone\foo", targetExists: false);
        community.AddJunction("foo-linker", foo.Path);

        var r = applier.RepairBrokenLinks(index);

        Assert.Equal([Foo], r.Applied);
        Assert.Equal(foo.Path, community.TargetOf("foo"));
        Assert.Equal(foo.Path, community.TargetOf("foo-linker"));
    }

    [Fact]
    public void A_failed_repoint_of_a_broken_link_restores_the_broken_link()
    {
        community.AddJunction("foo", @"E:\Gone\foo", targetExists: false);
        fs.FailOn("foo", foo.Path);

        var r = applier.SetChoices(index, On("foo"));

        Assert.Equal(Foo, r.Failed.Single().Package);
        Assert.Equal(@"E:\Gone\foo", community.TargetOf("foo"));
        Assert.Equal([FsCallKind.Remove, FsCallKind.Create], fs.Calls.Select(c => c.Kind));
    }

    [Fact]
    public void When_the_old_link_cant_be_restored_both_failures_are_reported()
    {
        community.AddJunction("foo", @"E:\Gone\foo", targetExists: false);
        fs.FailOn("foo", foo.Path);
        fs.FailOn("foo", @"E:\Gone\foo");

        var r = applier.SetChoices(index, On("foo"));

        var failure = r.Failed.Single();
        Assert.Equal(Foo, failure.Package);
        Assert.Contains("could not restore", failure.Error);
    }

    [Fact]
    public void A_gone_target_is_rejected_before_any_link_changes()
    {
        community.AddJunction("foo", @"E:\Gone\foo", targetExists: false);
        fs.Gone(foo.Path);

        var r = applier.SetChoices(index, On("foo", "good"));

        Assert.Equal(new Rejection(Foo, RejectReason.TargetGone), r.Rejected.Single());
        Assert.Equal(@"E:\Gone\foo", community.TargetOf("foo"));
        Assert.Equal([new PackageName("good")], r.Applied);
        Assert.DoesNotContain(fs.Calls, c => c.LinkPath == C("foo"));
    }

    [Fact]
    public void Turning_on_without_a_copy_is_rejected_as_not_in_library()
    {
        var r = applier.SetChoices(index, On("missing"));

        Assert.Equal(RejectReason.NotInLibrary, r.Rejected.Single().Reason);
        Assert.Empty(fs.Calls);
    }

    [Theory]
    [InlineData("SetChoices")]
    [InlineData("SetChoicesNeedingNoLink")]
    [InlineData("RepairBrokenLinks")]
    [InlineData("RemoveBrokenLink")]
    public void Every_entry_point_refuses_while_the_sim_runs(string change)
    {
        community.AddJunction("foo", @"E:\Gone\foo", targetExists: false);
        sim.IsRunning = true;

        Assert.Throws<SimRunningException>(() => _ = change switch
        {
            "SetChoices" => applier.SetChoices(index, On("good")),
            "SetChoicesNeedingNoLink" => applier.SetChoices(index, Off("good")),
            "RepairBrokenLinks" => applier.RepairBrokenLinks(index),
            _ => applier.RemoveBrokenLink(index, Foo),
        });

        Assert.Empty(fs.Calls);
        Assert.Equal(@"E:\Gone\foo", community.TargetOf("foo"));
    }

    [Fact]
    public void The_sim_refusal_text_is_the_one_the_user_sees()
        => Assert.Equal("MSFS is running. Close it to change add-ons.", new SimRunningException().Message);

    [Fact]
    public void RemoveBrokenLink_removes_only_a_broken_entry()
    {
        community.AddJunction("foo", @"E:\Gone\foo", targetExists: false);
        community.AddJunction("bar", bar.Path);

        applier.RemoveBrokenLink(index, Foo);

        Assert.False(community.Has("foo"));
        Assert.Throws<InvalidOperationException>(() => applier.RemoveBrokenLink(index, new PackageName("bar")));
        Assert.Throws<InvalidOperationException>(() => applier.RemoveBrokenLink(index, new PackageName("missing")));
        Assert.True(community.Has("bar"));
    }

    [Fact]
    public void Use_copy_repoints_the_link()
    {
        community.AddJunction("foo-linker", foo.Path);

        var r = applier.UseCopy(index, Foo, fooNeofly.Path);

        Assert.Equal(fooNeofly.Path, community.TargetOf("foo-linker"));
        Assert.False(community.Has("foo"));
        Assert.Equal([Foo], r.Applied);
    }

    [Fact]
    public void Use_copy_leaves_one_link_when_two_copies_are_linked()
    {
        community.AddJunction("foo", foo.Path);
        community.AddJunction("foo-linker", fooNeofly.Path);

        applier.UseCopy(index, Foo, fooNeofly.Path);

        Assert.False(community.Has("foo"));
        Assert.Equal(fooNeofly.Path, community.TargetOf("foo-linker"));
    }

    [Fact]
    public void Use_copy_only_removes_the_others_when_the_copy_is_already_linked()
    {
        community.AddJunction("foo", foo.Path);
        community.AddJunction("foo-linker", foo.Path);

        applier.UseCopy(index, Foo, foo.Path);

        Assert.Equal([FsCallKind.Remove], fs.Calls.Select(c => c.Kind));
        Assert.Equal(foo.Path, community.TargetOf("foo"));
    }

    [Fact]
    public void Use_copy_does_nothing_while_the_package_is_off()
    {
        var r = applier.UseCopy(index, Foo, fooNeofly.Path);

        Assert.Empty(fs.Calls);
        Assert.Empty(r.Applied);
    }

    [Fact]
    public void Use_copy_keeps_the_other_links_when_the_repoint_fails()
    {
        community.AddJunction("foo", foo.Path);
        community.AddJunction("foo-linker", foo.Path);
        fs.FailOn("foo", fooNeofly.Path);

        var r = applier.UseCopy(index, Foo, fooNeofly.Path);

        Assert.Equal(Foo, r.Failed.Single().Package);
        Assert.Equal(foo.Path, community.TargetOf("foo"));
        Assert.Equal(foo.Path, community.TargetOf("foo-linker"));
    }

    [Fact]
    public void Use_copy_restores_the_link_when_it_fails()
    {
        community.AddJunction("foo", foo.Path);
        fs.FailOn("foo", fooNeofly.Path);

        var r = applier.UseCopy(index, Foo, fooNeofly.Path);

        Assert.Equal(Foo, r.Failed.Single().Package);
        Assert.Equal(foo.Path, community.TargetOf("foo"));
    }

    [Fact]
    public void Use_copy_is_refused_while_the_sim_runs()
    {
        community.AddJunction("foo", foo.Path);
        sim.IsRunning = true;

        Assert.Throws<SimRunningException>(() => applier.UseCopy(index, Foo, fooNeofly.Path));
        Assert.Empty(fs.Calls);
    }

    [Fact]
    public void Use_copy_changes_no_link_when_the_folder_of_the_copy_is_gone()
    {
        community.AddJunction("foo", foo.Path);
        fs.Gone(fooNeofly.Path);

        var r = applier.UseCopy(index, Foo, fooNeofly.Path);

        Assert.Empty(fs.Calls);
        Assert.Equal([new Rejection(Foo, RejectReason.TargetGone)], r.Rejected);
    }

    [Fact]
    public void Use_copy_of_an_unknown_path_throws()
        => Assert.Throws<ArgumentException>(() => applier.UseCopy(index, Foo, @"C:\other\foo"));
}
