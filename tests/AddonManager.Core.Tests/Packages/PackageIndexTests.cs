using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using static AddonManager.Core.Tests.TestData;

namespace AddonManager.Core.Tests.Packages;

public class PackageIndexTests
{
    [Fact]
    public void DisplayName_falls_back_to_folder_name()
    {
        Assert.Equal("grancanaria", Copy("grancanaria", title: "  ").DisplayName);
        Assert.Equal("Gran Canaria", Copy("grancanaria", title: "Gran Canaria").DisplayName);
    }

    [Fact]
    public void Same_name_in_two_places_is_a_duplicate_copy_and_lookup_ignores_case()
    {
        var index = new PackageIndex([Copy("Neofly-Neofly-Cargo", lib: Neofly), Copy("neofly-neofly-cargo", lib: SimAddons)], [SimAddons, Neofly]);

        Assert.True(index.IsDuplicateCopy(new PackageName("NEOFLY-NEOFLY-CARGO")));
        Assert.Equal(SimAddons, index.CopiesOf(new("neofly-neofly-cargo"))[0].Library);
        Assert.Single(index.Names);
    }

    private static readonly LibraryRoot Outer = new(@"C:\Sim\Addons");
    private static readonly LibraryRoot Inner = new(@"C:\Sim\Addons\Scenery");

    [Fact]
    public void A_copy_seen_through_two_libraries_belongs_to_the_innermost()
    {
        var path = @"C:\Sim\Addons\Scenery\esgg";
        var index = new PackageIndex([Copy("esgg", path, Outer), Copy("esgg", path, Inner)], [Outer, Inner]);

        Assert.Equal(Inner, index.FindByPath(path)!.Library);
        Assert.Single(index.CopiesOf(new("esgg")));
    }

    [Fact]
    public void LibraryOf_works_for_a_path_that_is_not_indexed()
    {
        var index = new PackageIndex([], [Outer, Inner]);

        Assert.Equal(Inner, index.LibraryOf(@"C:\Sim\Addons\Scenery\gone"));
        Assert.Null(index.LibraryOf(@"D:\y"));
    }

    [Fact]
    public void A_second_copy_with_the_same_path_is_ignored()
    {
        var index = new PackageIndex([Copy("x", @"C:\Sim\Addons\x"), Copy("x", @"c:\sim\addons\X\")], [SimAddons]);

        Assert.False(index.IsDuplicateCopy(new("x")));
    }

    [Fact]
    public void FindByPath_ignores_case_and_trailing_separator()
    {
        var copy = Copy("x");
        var index = new PackageIndex([copy], [SimAddons]);

        Assert.Equal(copy, index.FindByPath(@"c:\sim\addons\X\"));
        Assert.Null(index.FindByPath(@"C:\Sim\Addons\y"));
    }

    [Fact]
    public void An_inaccessible_folder_is_answered_separately_from_an_unreachable_library()
    {
        var unplugged = new LibraryRoot(@"E:\Addons");
        var index = new PackageIndex([], [SimAddons, unplugged], [unplugged], [@"C:\Sim\Addons\Locked"]);

        Assert.Equal([@"C:\Sim\Addons\Locked"], index.Inaccessible);
        Assert.True(index.IsInaccessible(@"c:\sim\addons\locked\x"));
        Assert.False(index.IsInaccessible(@"C:\Sim\Addons\Open\x"));
        Assert.False(index.IsUnreachable(@"C:\Sim\Addons\Locked\x"));
        Assert.True(index.IsUnreachable(@"E:\Addons\x"));
        Assert.False(index.IsInaccessible(@"E:\Addons\x"));
        Assert.Empty(new PackageIndex([], [SimAddons]).Inaccessible);
    }

    [Fact]
    public void Library_root_equality_uses_the_normalised_path_only()
    {
        Assert.Equal(new LibraryRoot(@"C:\Sim\Addons"), new LibraryRoot(@"c:\sim\addons\"));
        Assert.Equal(new LibraryRoot(@"C:\Sim\Addons").GetHashCode(), new LibraryRoot(@"c:\sim\addons\").GetHashCode());
    }

    [Theory]
    [InlineData("1.10.0", "1.9.9")]
    [InlineData("v2.0", "1.9")]
    [InlineData("2.0", "v1.9")]
    [InlineData("1.0", null)]
    [InlineData("1.0", "")]
    [InlineData("123456789012345678901234567890.0", "1.0")]
    public void Copies_are_ordered_by_version(string higher, string? lower)
    {
        // The higher version sits on the later path, so path order alone would get it wrong.
        var index = new PackageIndex(
            [Copy("x", @"C:\Sim\Addons\a\x", version: lower), Copy("x", @"C:\Sim\Addons\b\x", version: higher)], [SimAddons]);

        Assert.Equal(higher, index.CopiesOf(new("x"))[0].Manifest.PackageVersion);
    }
}
