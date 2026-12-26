using AddonManager.Core.Packages;

namespace AddonManager.Core.Tests.Packages;

public class LibraryRootTests
{
    [Fact]
    public void Equality_ignores_case_and_a_trailing_backslash()
        => Assert.Equal(new LibraryRoot(@"C:\L\"), new LibraryRoot(@"c:\l"));

    [Fact]
    public void SameList_compares_paths_and_order()
    {
        LibraryRoot[] list = [new(@"C:\A"), new(@"C:\B")];

        Assert.True(LibraryRoots.SameList(list, [list[0], list[1]]));
        Assert.False(LibraryRoots.SameList(list, [list[1], list[0]]));
        Assert.False(LibraryRoots.SameList(list, [list[0]]));
        Assert.True(LibraryRoots.SameList(list, [new(@"c:\a\"), new(@"C:\b")]));
    }
}
