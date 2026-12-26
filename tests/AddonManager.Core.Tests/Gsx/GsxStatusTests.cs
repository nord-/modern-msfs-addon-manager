using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;
using AddonManager.Core.Tests.Cards;
using static AddonManager.Core.Tests.Content.ContentBuilder;

namespace AddonManager.Core.Tests.Gsx;

public sealed class GsxStatusTests
{
    private static World NewWorld()
    {
        var w = new World();
        w.Library(@"C:\Sim\Addons");
        return w;
    }

    private static IReadOnlyList<PackageSummary> Profiles(World w) => ProfileCatalog.Build(w.State, w.Input());

    private static GsxAirport At(string code, IReadOnlyList<PackageSummary> profiles) => GsxStatus.For(Code(code), profiles);

    [Fact]
    public void One_active_profile_is_installed()
    {
        var w = NewWorld();
        w.Profile("eham", "EHAM");

        var airport = At("EHAM", Profiles(w));

        Assert.Equal(GsxMark.Installed, airport.Status);
        Assert.Equal([new PackageName("eham")], airport.Profiles.Select(p => p.Name));
    }

    [Fact]
    public void No_profile_is_missing()
    {
        var w = NewWorld();
        w.Profile("lppt", "LPPT");

        var airport = At("EHAM", Profiles(w));

        Assert.Equal(GsxMark.Missing, airport.Status);
        Assert.Empty(airport.Profiles);
    }

    [Fact]
    public void Two_active_profiles_are_two_profiles()
    {
        var w = NewWorld();
        w.Profile("ldsp-b", "LDSP");
        w.Profile("ldsp-a", "LDSP");

        var airport = At("LDSP", Profiles(w));

        Assert.Equal(GsxMark.TwoProfiles, airport.Status);
        Assert.Equal([new PackageName("ldsp-a"), new PackageName("ldsp-b")], airport.Profiles.Select(p => p.Name));
    }

    [Fact]
    public void A_profile_whose_file_is_gone_does_not_count()
    {
        var w = NewWorld();
        w.Profile("lpma", "LPMA");
        w.Place();
        w.WithoutProfile("lpma");

        var profiles = Profiles(w);
        var airport = At("LPMA", profiles);

        Assert.Empty(profiles);
        Assert.Equal(GsxMark.Missing, airport.Status);
        Assert.Empty(airport.Profiles);
    }

    [Fact]
    public void Search_link_uses_the_lower_case_icao_code()
    {
        Assert.Equal("https://flightsim.to/miscellaneous/gsx-pro?q=eham", GsxStatus.SearchLink(Code("EHAM")));
        Assert.Equal("https://flightsim.to/miscellaneous/gsx-pro?q=eham", At("EHAM", []).SearchLink);
    }
}
