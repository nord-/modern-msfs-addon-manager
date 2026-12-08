using AddonManager.App.ViewModels;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using static AddonManager.App.Tests.ViewModels.Boards;

namespace AddonManager.App.Tests.ViewModels;

public sealed class BannerTextTests
{
    private const string Gsx = @"C:\GSX";

    private static IReadOnlyList<string> Lines(Banner? banner, ScanProgress? progress = null, string? error = null)
        => BannerText.Lines(banner, progress, error, Gsx);

    [Fact]
    public void An_empty_banner_has_no_lines() => Assert.Empty(Lines(EmptyBanner));

    [Fact]
    public void No_banner_and_nothing_else_has_no_lines() => Assert.Empty(Lines(null));

    [Fact]
    public void An_error_is_a_line() => Assert.Equal(["Disk full"], Lines(EmptyBanner, error: "Disk full"));

    [Fact]
    public void Progress_is_a_line() => Assert.Equal(["Scanning… 3 of 10"], Lines(null, new ScanProgress(3, 10, null)));

    [Fact]
    public void Held_back_rows_are_a_line()
        => Assert.Equal(
            ["Some links wait for MSFS to close. Close MSFS, then press F5."],
            BannerText.Lines(EmptyBanner, null, null, Gsx, linksWaiting: true));

    [Fact]
    public void Each_missing_library_is_a_line()
    {
        var banner = EmptyBanner with { LibrariesNotFound = [new LibraryRoot(@"D:\A", [Category.Scenery]), new LibraryRoot(@"E:\B", [Category.Aircraft])] };
        Assert.Equal([@"Library not found: D:\A", @"Library not found: E:\B"], Lines(banner));
    }

    [Fact]
    public void Unreadable_Packages_are_named()
        => Assert.Equal(["Unreadable: one, two"], Lines(EmptyBanner with { Unreadable = [new PackageName("one"), new PackageName("two")] }));

    [Fact]
    public void A_missing_gsx_folder_is_a_line() => Assert.Equal([@"GSX folder missing: C:\GSX"], Lines(EmptyBanner with { GsxFolderMissing = true }));

    [Fact]
    public void Lines_come_in_order()
    {
        var banner = EmptyBanner with
        {
            LibrariesNotFound = [new LibraryRoot(@"D:\A", [Category.Scenery])],
            Unreadable = [new PackageName("u")],
            GsxFolderMissing = true,
        };

        Assert.Equal(
            [
                "Disk full",
                "Scanning… 1 of 2",
                "Some links wait for MSFS to close. Close MSFS, then press F5.",
                @"Library not found: D:\A",
                "Unreadable: u",
                @"GSX folder missing: C:\GSX",
            ],
            BannerText.Lines(banner, new ScanProgress(1, 2, null), "Disk full", Gsx, linksWaiting: true));
    }
}
