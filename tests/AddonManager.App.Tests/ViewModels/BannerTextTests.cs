using AddonManager.App.ViewModels;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;

namespace AddonManager.App.Tests.ViewModels;

public sealed class BannerTextTests
{
    [Fact]
    public void Nothing_to_say_has_no_lines() => Assert.Empty(BannerText.Lines(null, null));

    [Fact]
    public void An_error_is_a_line() => Assert.Equal(["Disk full"], BannerText.Lines(null, "Disk full"));

    [Fact]
    public void Progress_is_a_line() => Assert.Equal(["Scanning… 3 of 10"], BannerText.Lines(new ScanProgress(3, 10, null), null));

    [Fact]
    public void Lines_come_in_order()
        => Assert.Equal(["Disk full", "Scanning… 1 of 2"], BannerText.Lines(new ScanProgress(1, 2, null), "Disk full"));
}
