using AddonManager.Core.Cards;
using AddonManager.Core.Tests.Cards;

namespace AddonManager.Core.Tests.Scenarios;

/// <summary>The World Map's rings over Rickard's sanitised content. No Library Package is linked there, so nothing is on.</summary>
public sealed class AirportRingScenarioTests
{
    private static readonly Board Wall = Build();

    private static Board Build()
    {
        var (state, input) = RickardWorld.Build();
        Settlement.Apply(state, input.Reanalyze(state), World.Now);
        return BoardBuilder.Build(state, input.Reanalyze(state));
    }

    [Fact]
    public void Every_airport_with_scenery_or_a_profile_has_a_ring()
    {
        Assert.Equal(288, Wall.Rings.Count);
        // Every Marketplace airport, 8 of them with an add-on that is off.
        Assert.Equal(112, Wall.Rings.Count(r => r.Color == RingColor.Blue));
        Assert.Equal(176, Wall.Rings.Count(r => r.Color == RingColor.Grey));
        Assert.All(Wall.Rings, r => Assert.NotNull(r.Name));
        Assert.All(Wall.Rings.Where(r => r.CardId is null), r => Assert.NotEmpty(r.Marketplace));
    }
}
