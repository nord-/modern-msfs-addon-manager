using AddonManager.Core.Content;

namespace AddonManager.Core.Tests.Content;

public class CategoryRulesTests
{
    [Theory]
    [InlineData("SCENERY", null, Category.Scenery)]
    [InlineData("SCENERY", true, Category.Scenery)]
    [InlineData("SCENERY", false, Category.Other)] // fsdreamteam-gsx-pro, neofly-neofly-smokes
    [InlineData("aircraft", null, Category.Aircraft)]
    [InlineData("LIVERY", null, Category.Aircraft)]
    [InlineData("INSTRUMENTS", null, Category.Aircraft)]
    [InlineData("MISC", null, Category.Other)]
    [InlineData(null, null, Category.Other)]
    public void Provisional(string? type, bool? hasBgl, Category expected) => Assert.Equal(expected, CategoryRules.Provisional(type, hasBgl));

    // The menu section follows the content type alone: no BGL files and air traffic do not change it (spec 3.2).
    [Theory]
    [InlineData("SCENERY", Category.Scenery)] // fsdreamteam-gsx-pro, neofly-neofly-smokes: no BGL files, still Scenery
    [InlineData("scenery", Category.Scenery)]
    [InlineData("AIRCRAFT", Category.Aircraft)] // fsltl-traffic-base: air traffic, still Aircraft
    [InlineData("LIVERY", Category.Aircraft)]
    [InlineData("INSTRUMENTS", Category.Aircraft)]
    [InlineData("MISC", Category.Other)]
    [InlineData("TOOL", Category.Other)]
    [InlineData(null, Category.Other)]
    public void Final(string? type, Category expected) => Assert.Equal(expected, CategoryRules.Final(type));

    [Theory]
    [InlineData("INSTRUMENTS", true)]
    [InlineData("instruments", true)]
    [InlineData("AIRCRAFT", false)]
    [InlineData(null, false)]
    public void IsInstruments(string? type, bool expected) => Assert.Equal(expected, CategoryRules.IsInstruments(type));

    [Theory]
    [InlineData("AIRCRAFT", true)]
    [InlineData("livery", true)]
    [InlineData("SCENERY", false)]
    [InlineData(null, false)]
    public void IsAircraftType(string? type, bool expected) => Assert.Equal(expected, CategoryRules.IsAircraftType(type));
}
