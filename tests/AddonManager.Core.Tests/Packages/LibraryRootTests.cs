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

    [Theory]
    [InlineData(@"C:\P\Community", true)]          // is
    [InlineData(@"C:\P", true)]                    // holds
    [InlineData(@"C:\", true)]                     // holds
    [InlineData(@"C:\P\Community\x", true)]        // lies inside
    [InlineData(@"C:\P\Official\Steam", true)]     // is Official
    [InlineData(@"C:\P\Official", true)]           // holds Official
    [InlineData(@"C:\P\Official\Steam\x", true)]   // lies inside Official
    [InlineData(@"C:\P\Other", false)]
    [InlineData(@"C:\Sim\Addons", false)]
    public void OverlapsSim_is_true_for_community_official_and_what_holds_them(string folder, bool expected)
        => Assert.Equal(expected, LibraryRoots.OverlapsSim(folder, [@"C:\P\Community", @"C:\P\Official\Steam"]));
}
