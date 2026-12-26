using AddonManager.Core.Packages;
using static AddonManager.Core.Tests.TestData;

namespace AddonManager.Core.Tests.Packages;

public class ActiveCopySelectorTests
{
    [Fact]
    public void The_linked_copy_wins_over_a_higher_version()
    {
        var old = Copy("x", lib: SimAddons, version: "1.0");
        var index = new PackageIndex([old, Copy("x", lib: Neofly, version: "2.0")], [SimAddons, Neofly]);

        Assert.Equal(old, ActiveCopySelector.Select(new("x"), index, communityTarget: old.Path + @"\"));
    }

    [Fact]
    public void The_highest_version_wins_without_a_link()
    {
        var newer = Copy("x", lib: Neofly, version: "2.0");
        var index = new PackageIndex([Copy("x", lib: SimAddons, version: "1.0"), newer], [SimAddons, Neofly]);

        Assert.Equal(newer, ActiveCopySelector.Select(new("x"), index, communityTarget: null));
        Assert.Equal(newer, ActiveCopySelector.Select(new("x"), index, communityTarget: @"C:\gone\x"));
    }

    [Fact]
    public void Equal_versions_go_by_path_whatever_the_library_order()
    {
        var a = Copy("x", lib: SimAddons);
        var b = Copy("x", lib: Neofly);

        Assert.Equal(a, ActiveCopySelector.Select(new("x"), new PackageIndex([b, a], [Neofly, SimAddons]), null));
    }

    [Fact]
    public void Unknown_package_has_no_active_copy()
        => Assert.Null(ActiveCopySelector.Select(new("x"), new PackageIndex([], [SimAddons]), null));
}
