using AddonManager.App.Session;
using AddonManager.App.ViewModels;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;
using static AddonManager.App.Tests.ViewModels.Boards;

namespace AddonManager.App.Tests.ViewModels;

public sealed class GsxSectionViewModelTests
{
    private static CardPackage Profile(string name, string code, Presence presence = Presence.Found, bool removable = false)
        => Package(name) with { Kind = PackageKind.GsxProfile, Codes = [Code(code)], Presence = presence, Removable = removable };

    private static PackageSummary Summary(string name) => new(
        new PackageName(name), name, @"C:\GSX\" + name + ".ini", PackageSource.GsxFolder, Presence.Found, LockReason.GsxProfile, true,
        Category.Scenery, null, null, null, [], [], null, null, [], [], []);

    private static GsxAirport Gsx(string code, string[] active)
        => new(Code(code), GsxMark.None, [.. active.Select(Summary)], GsxStatus.SearchLink(Code(code)));

    private static Card CardWith(long id, string name, string[] codes, CardPackage[] packages, params GsxAirport[] gsx)
        => Card(id, name, codes: codes) with { Packages = packages, GsxAirports = gsx };

    private static List<GsxProfileRow> Profiles(GsxSectionViewModel vm) => [.. vm.Rows.OfType<GsxProfileRow>()];

    [Fact]
    public void Two_active_profiles_list_each_row_also_on_another_card()
    {
        var other = CardWith(2, "Other EHAM", ["EHAM"], [Profile("EHAM-abc", "EHAM")]);
        var card = CardWith(1, "Schiphol", ["EHAM"], [Package("scenery"), Profile("EHAM-xyz", "EHAM")], Gsx("EHAM", ["EHAM-abc", "EHAM-xyz"]));

        var rows = Profiles(GsxSectionViewModel.Build(card, Board(card, other)));

        Assert.Equal(["EHAM-xyz", "EHAM-abc"], rows.Select(r => r.Name));
        Assert.Equal(new PackageKey(PackageKind.GsxProfile, new PackageName("EHAM-xyz")), rows[0].Key);
        Assert.Null(rows[0].OnCard);
        Assert.Null(rows[1].Key);
        Assert.Equal(new OtherCard("Other EHAM", CardRef.Of(other)), rows[1].OnCard);
        Assert.Equal("EHAM-abc", rows[1].Name);
    }

    [Fact]
    public void A_not_found_profile_is_dimmed_and_keeps_remove()
    {
        var card = CardWith(
            1,
            "Schiphol",
            ["EHAM"],
            [Profile("EHAM-on", "EHAM"), Profile("EHAM-gone", "EHAM", Presence.NotFound, removable: true)],
            Gsx("EHAM", ["EHAM-on"]));

        var rows = Profiles(GsxSectionViewModel.Build(card, Board(card)));

        Assert.Equal(
            [("EHAM-on", false, null, false), ("EHAM-gone", true, "Not found", true)],
            rows.Select(r => (r.Name, r.Dimmed, r.Label, r.CanRemove)));
    }

    [Fact]
    public void A_found_profile_is_not_dimmed_and_has_no_remove_even_when_removable()
    {
        var card = CardWith(
            1,
            "Schiphol",
            ["EHAM"],
            [Profile("EHAM-a", "EHAM", Presence.Found, removable: true), Profile("EHAM-b", "EHAM", Presence.Found, removable: true)]);

        var rows = Profiles(GsxSectionViewModel.Build(card, Board(card)));

        Assert.Equal([("EHAM-a", false, null, false), ("EHAM-b", false, null, false)], rows.Select(r => (r.Name, r.Dimmed, r.Label, r.CanRemove)));
    }

    [Fact]
    public void Profiles_of_codes_the_card_lacks_come_last()
    {
        var elsewhere = CardWith(2, "Madeira", ["LPMA"], [Profile("lpma-b", "LPMA")], Gsx("LPMA", ["lpma-a", "lpma-b"]));
        var card = CardWith(1, "Schiphol", ["EHAM"], [Profile("lpma-a", "LPMA"), Profile("EHAM-x", "EHAM")], Gsx("EHAM", ["EHAM-x"]));

        var rows = Profiles(GsxSectionViewModel.Build(card, Board(card, elsewhere)));

        Assert.Equal(["EHAM-x", "lpma-a"], rows.Select(r => r.Name));
    }

    [Fact]
    public void Without_gsx_facts_only_the_cards_profiles_show()
    {
        var card = CardWith(1, "Schiphol", ["EHAM"], [Package("scenery"), Profile("EHAM-x", "EHAM"), Profile("EHAM-y", "EHAM")]);
        var empty = CardWith(2, "Plain", ["EHRD"], [Package("plain")]);

        var vm = GsxSectionViewModel.Build(card, Board(card, empty));

        Assert.Equal(["EHAM-x", "EHAM-y"], vm.Rows.Cast<GsxProfileRow>().Select(r => r.Name));

        var plain = GsxSectionViewModel.Build(empty, Board(card, empty));
        Assert.True(plain.IsVisible);
        Assert.Empty(plain.Rows);
        Assert.Equal("https://flightsim.to/miscellaneous/gsx-pro?q=ehrd", plain.SearchLink);
    }

    [Fact]
    public void The_search_button_searches_the_first_code()
    {
        var card = CardWith(1, "Gdansk", ["EPGD", "EPWA"], [Package("scenery")]);

        var vm = GsxSectionViewModel.Build(card, Board(card));

        Assert.Equal("https://flightsim.to/miscellaneous/gsx-pro?q=epgd", vm.SearchLink);
        Assert.Equal("Find GSX profiles for EPGD on flightsim.to", vm.SearchTip);
    }

    [Fact]
    public void A_card_without_a_code_has_no_search_button()
    {
        var card = CardWith(1, "Loose", [], [Package("scenery")]);

        var vm = GsxSectionViewModel.Build(card, Board(card));

        Assert.Null(vm.SearchLink);
        Assert.Null(vm.SearchTip);
        Assert.False(vm.IsVisible);
    }

    [Fact]
    public void A_card_with_a_code_and_no_gsx_folder_shows_heading_and_button_only()
    {
        var card = CardWith(1, "Schiphol", ["EHAM"], [Package("scenery")]);

        var vm = GsxSectionViewModel.Build(card, Board(card));

        Assert.Empty(vm.Rows);
        Assert.True(vm.IsVisible);
        Assert.NotNull(vm.SearchLink);
    }

    [Fact]
    public void The_no_profile_line_comes_first_among_its_code_rows()
    {
        var card = CardWith(1, "Bergen", ["ENSB"], [Profile("ensb-old", "ENSB", Presence.NotFound)], Gsx("ENSB", []));

        var vm = GsxSectionViewModel.Build(card, Board(card));

        var none = Assert.IsType<GsxNoProfileRow>(vm.Rows[0]);
        Assert.Equal("No GSX profile for ENSB.", none.Text);
        Assert.Equal(["ensb-old"], Profiles(vm).Select(r => r.Name));
    }

    [Fact]
    public void Profile_rows_show_who_made_them()
    {
        var other = CardWith(2, "Other EHAM", ["EHAM"], [Profile("EHAM-abc", "EHAM") with { Creator = "Y" }]);
        var card = CardWith(
            1,
            "Schiphol",
            ["EHAM"],
            [Profile("EHAM-xyz", "EHAM") with { Creator = "LukSid" }, Profile("EHAM-gone", "EHAM", Presence.NotFound)],
            Gsx("EHAM", ["EHAM-xyz", "EHAM-abc"]));

        var rows = Profiles(GsxSectionViewModel.Build(card, Board(card, other)));

        Assert.Equal(
            [("EHAM-xyz", "by LukSid"), ("EHAM-gone", null), ("EHAM-abc", "by Y")],
            rows.Select(r => (r.Name, r.By)));
    }

    [Fact]
    public void Own_profile_rows_show_without_a_code()
    {
        var card = CardWith(1, "Loose", [], [Profile("EHAM-x", "EHAM")]);

        var vm = GsxSectionViewModel.Build(card, Board(card));

        Assert.True(vm.IsVisible);
        Assert.Null(vm.SearchLink);
    }
}
