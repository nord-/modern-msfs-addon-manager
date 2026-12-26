using AddonManager.App.ViewModels;

namespace AddonManager.App.Tests.ViewModels;

public sealed class HoverDelayTests
{
    private readonly HoverDelay delay = new();

    /// <summary>Drag-over events every 50 ms from <paramref name="from"/>; the time of the first one that is due.</summary>
    private long? FirstDue(object target, long from, long to)
    {
        for (var now = from; now <= to; now += 50)
            if (delay.Over(target, now))
                return now;
        return null;
    }

    [Fact]
    public void A_target_is_due_after_half_a_second() => Assert.Equal(1500, FirstDue("a", 1000, 2000));

    [Fact]
    public void Another_target_starts_over()
    {
        Assert.Null(FirstDue("a", 1000, 1400));

        Assert.Equal(1950, FirstDue("b", 1450, 3000));
    }

    [Fact]
    public void Leaving_and_coming_back_starts_over()
    {
        Assert.Null(FirstDue("a", 1000, 1400));

        Assert.Equal(5500, FirstDue("a", 5000, 6000));
    }
}
