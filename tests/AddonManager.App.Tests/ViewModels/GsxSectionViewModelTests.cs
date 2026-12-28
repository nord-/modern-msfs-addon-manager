using AddonManager.App.ViewModels;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;
using static AddonManager.App.Tests.ViewModels.Boards;

namespace AddonManager.App.Tests.ViewModels;

public sealed class GsxSectionViewModelTests
{
    private static PackageSummary Profile(string name, string? creator = null, string? version = null, string? scenario = null) => new(
        new PackageName(name), name, @"C:\GSX\" + name + ".ini", PackageSource.GsxFolder, Presence.Found, LockReason.GsxProfile, true,
        Category.Scenery, null, version, null, [], [], null, null, [], [], [])
    {
        Creator = creator,
        Scenario = scenario,
    };

    private static GsxAirport Gsx(string code, params PackageSummary[] profiles)
        => new(Code(code), profiles.Length == 0 ? GsxMark.Missing : GsxMark.Installed, profiles, GsxStatus.SearchLink(Code(code)));

    private static GsxSectionViewModel Section(string[] codes, params GsxAirport[] gsx)
        => GsxSectionViewModel.Build(Card(1, "Card", codes: codes) with { GsxAirports = gsx });

    [Theory]
    [InlineData("LukSid", "1.2", "Orbx ESSA", "by LukSid · v1.2 · for Orbx ESSA")]
    [InlineData(null, null, "Orbx ESSA", "for Orbx ESSA")]
    [InlineData(null, null, null, null)]
    public void A_profile_line_leaves_out_what_is_missing(string? creator, string? version, string? scenario, string? detail)
    {
        var vm = Section(["ESSA"], Gsx("ESSA", Profile("essa-x", creator, version, scenario)));

        Assert.Equal([new GsxProfileRow("essa-x", detail, @"C:\GSX\essa-x.ini", true)], vm.Rows);
    }

    [Fact]
    public void Each_profile_of_a_code_has_a_row()
    {
        var vm = Section(["ESSA"], Gsx("ESSA", Profile("essa-a"), Profile("essa-b")));

        Assert.Equal(["essa-a", "essa-b"], vm.Rows.Cast<GsxProfileRow>().Select(r => r.Name));
    }

    [Fact]
    public void Each_code_without_a_profile_has_its_own_line()
    {
        var vm = Section(["ENSB", "ESSA"], Gsx("ENSB"), Gsx("ESSA"));

        Assert.Equal(["No GSX profile for ENSB.", "No GSX profile for ESSA."], vm.Rows.Cast<GsxNoProfileRow>().Select(r => r.Text));
    }

    [Fact]
    public void A_code_whose_profiles_are_all_off_lists_them_and_says_that_none_is_on()
    {
        var vm = Section(["ESSA"], new GsxAirport(Code("ESSA"), GsxMark.Missing, [Profile("essa-x") with { Off = true }], ""));

        Assert.False(Assert.IsType<GsxProfileRow>(vm.Rows[0]).On);
        Assert.Equal("No GSX profile is on for ESSA.", Assert.IsType<GsxNoProfileRow>(vm.Rows[1]).Text);
    }

    [Fact]
    public void Without_a_gsx_folder_the_section_has_the_search_button_only()
    {
        var vm = Section(["EPGD", "EPWA"]);

        Assert.True(vm.IsVisible);
        Assert.Empty(vm.Rows);
        Assert.Equal("https://flightsim.to/miscellaneous/gsx-pro?q=epgd", vm.SearchLink);
    }

    private static CardPackage OwnProfile(string name, string code) => new(
        PackageKind.GsxProfile, new PackageName(name), name, @"C:\GSX\" + name + ".ini", "2", null, PackageSource.GsxFolder, Presence.Found,
        LockReason.GsxProfile, null, [], [Code(code)], false, false, false)
    {
        Creator = "LukSid",
        Scenario = "Orbx " + code,
    };

    [Fact]
    public void A_profile_of_a_code_the_card_lacks_is_listed_last()
    {
        var card = Card(1, "Card", codes: ["ESSA"]) with
        {
            Packages = [OwnProfile("essa-x", "ESSA"), OwnProfile("eham-x", "EHAM")],
            GsxAirports = [Gsx("ESSA", Profile("essa-x"))],
        };

        var vm = GsxSectionViewModel.Build(card);

        Assert.Equal(
            [
                new GsxProfileRow("essa-x", null, @"C:\GSX\essa-x.ini", true),
                new GsxProfileRow("eham-x", "by LukSid · v2 · for Orbx EHAM", @"C:\GSX\eham-x.ini", true),
            ],
            vm.Rows);
    }

    [Fact]
    public void A_card_without_a_code_shows_its_own_profile_without_the_search_button()
    {
        var vm = GsxSectionViewModel.Build(Card(1, "Card") with { Packages = [OwnProfile("eham-x", "EHAM")] });

        Assert.True(vm.IsVisible);
        Assert.Null(vm.SearchLink);
        Assert.Equal("eham-x", Assert.IsType<GsxProfileRow>(Assert.Single(vm.Rows)).Name);
    }

    [Fact]
    public void A_card_without_a_code_has_no_section() => Assert.False(Section([]).IsVisible);
}
