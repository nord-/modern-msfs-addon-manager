using AddonManager.Core.Community;
using AddonManager.Core.Linking;
using AddonManager.Core.Packages;
using static AddonManager.Core.Tests.TestData;

namespace AddonManager.Core.Tests.Linking;

public class LinkPlannerTests
{
    private const string CommunityPath = @"C:\MSFS\Community";

    private static readonly PackageName Foo = new("foo");

    private readonly PackageCopy foo = Copy("foo"), fooNeofly = Copy("foo", lib: Neofly), bar = Copy("bar");
    private readonly List<CommunityEntryInfo> community = [];

    private static CommunityEntryInfo J(string name, string target, bool exists = true) => new(name, EntryKind.Junction, target, exists, exists);

    private LinkPlan Plan(PackageName name, bool on, params PackageCopy[] copies)
    {
        var index = new PackageIndex(copies.Length > 0 ? copies : new[] { foo, bar }, [SimAddons, Neofly]);
        return LinkPlanner.Plan(new Dictionary<PackageName, bool> { [name] = on }, index, CommunityClassifier.Classify(community, index), CommunityPath);
    }

    [Fact]
    public void Off_removes_every_link_to_the_package_and_nothing_else()
    {
        community.AddRange([J("foo", foo.Path), J("foo-linker", foo.Path), new("bar", EntryKind.Directory, null, false, true)]);

        var plan = Plan(Foo, false);

        Assert.Equal(
            [
                new LinkOp(LinkOpKind.Remove, Foo, @"C:\MSFS\Community\foo", null),
                new LinkOp(LinkOpKind.Remove, Foo, @"C:\MSFS\Community\foo-linker", null),
            ],
            plan.Ops);
        Assert.Empty(plan.Rejections);
    }

    [Fact]
    public void Off_with_a_taken_name_is_a_noop()
    {
        community.Add(new CommunityEntryInfo("foo", EntryKind.Directory, null, false, true));

        var plan = Plan(Foo, false);

        Assert.Empty(plan.Ops);
        Assert.Equal([Foo], plan.NoOp);
    }

    [Fact]
    public void Off_never_touches_a_broken_link()
    {
        community.Add(J("foo", @"E:\Gone\foo", exists: false));

        var plan = Plan(Foo, false);

        Assert.Empty(plan.Ops);
        Assert.Equal([Foo], plan.NoOp);
    }

    [Fact]
    public void On_with_another_tools_link_already_there_is_a_noop()
    {
        community.Add(J("foo-linker", foo.Path));

        var plan = Plan(Foo, true);

        Assert.Empty(plan.Ops);
        Assert.Equal([Foo], plan.NoOp);
    }

    [Fact]
    public void On_creates_a_junction_named_after_the_package()
        => Assert.Equal([new LinkOp(LinkOpKind.Create, Foo, @"C:\MSFS\Community\foo", foo.Path)], Plan(Foo, true).Ops);

    [Fact]
    public void On_over_a_taken_name_still_plans_create()
    {
        community.Add(new CommunityEntryInfo("foo", EntryKind.Directory, null, false, true));

        var plan = Plan(Foo, true);

        Assert.Equal([new LinkOp(LinkOpKind.Create, Foo, @"C:\MSFS\Community\foo", foo.Path)], plan.Ops);
        Assert.Empty(plan.Rejections);
    }

    [Fact]
    public void On_repoints_a_broken_link_of_the_same_name()
    {
        community.Add(J("foo", @"E:\Gone\foo", exists: false));

        var op = Plan(Foo, true).Ops.Single();

        Assert.Equal(new LinkOp(LinkOpKind.Repoint, Foo, @"C:\MSFS\Community\foo", foo.Path, @"E:\Gone\foo"), op);
    }

    [Fact]
    public void On_without_any_copy_is_rejected()
    {
        var plan = Plan(new PackageName("missing"), true);

        Assert.Equal(new Rejection(new PackageName("missing"), RejectReason.NotInLibrary), plan.Rejections.Single());
        Assert.Empty(plan.Ops);
    }

    [Fact]
    public void On_uses_the_copy_community_links_to()
    {
        community.Add(J("foo-linker", fooNeofly.Path));

        var plan = Plan(Foo, true, foo, fooNeofly);

        Assert.Empty(plan.Ops);
        Assert.Equal([Foo], plan.NoOp);
    }

    [Fact]
    public void Entry_names_match_case_insensitively()
    {
        community.Add(J("FOO", foo.Path));

        Assert.Equal([Foo], Plan(new PackageName("Foo"), true).NoOp);
        Assert.Equal(@"C:\MSFS\Community\FOO", Plan(Foo, false).Ops.Single().LinkPath);
    }
}
