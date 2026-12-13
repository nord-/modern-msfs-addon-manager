using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;
using AddonManager.Core.Tests.Cards;

namespace AddonManager.Core.Tests.Scenarios;

/// <summary>The GSX status over Rickard's sanitised content (spec 8, 13): the profiles in the GSX folder of the real machine.</summary>
public sealed class GsxScenarioTests
{
    private static readonly Board Wall = Build();

    private static Board Build()
    {
        var (state, input) = RickardWorld.Build();
        Settlement.Apply(state, input.Reanalyze(state), World.Now);
        return BoardBuilder.Build(state, input.Reanalyze(state));
    }

    private static AirportCode Code(string text) => Assert.IsType<AirportCode>(AirportCode.TryParse(text, out var c) ? c : null);

    private static Card CardOf(string name)
        => Assert.IsType<Card>(Wall.CardOf(PackageKey.Folder(new PackageName(name))));

    private static GsxAirport Airport(string code)
        => Assert.Single(Wall.CardsAt(Code(code))).GsxAirports.Single(a => a.Code == Code(code));

    [Theory]
    [InlineData("LDSP")]
    [InlineData("LFMN")]
    [InlineData("LFPG")]
    public void Two_profiles_at_ldsp_lfmn_and_lfpg(string code)
    {
        var card = Assert.Single(Wall.CardsAt(Code(code)));

        Assert.Equal(GsxMark.TwoProfiles, card.Gsx);
        Assert.Equal(2, Airport(code).Active.Count);
    }

    [Fact]
    public void Every_profile_only_card_is_on_airports()
    {
        var profilePackages = Wall.Cards.SelectMany(c => c.Packages).Count(p => p.Kind == PackageKind.GsxProfile);
        var profileOnly = Wall.Cards.Where(c => c.Packages.All(p => p.Kind == PackageKind.GsxProfile)).ToList();

        Assert.Equal(33, profilePackages);
        Assert.NotEmpty(profileOnly);
        Assert.All(profileOnly, c => Assert.Equal((Category.Scenery, CardTab.Airports), (c.Section, c.Tab)));
    }

    [Fact]
    public void No_gsx_data_on_aerosoft_crj()
    {
        var card = CardOf("aerosoft-crj");

        Assert.Equal(GsxMark.None, card.Gsx);
        Assert.Empty(card.GsxAirports);
    }

    [Fact]
    public void The_gsx_folder_is_found()
        => Assert.False(Wall.Banner.GsxFolderMissing);
}
