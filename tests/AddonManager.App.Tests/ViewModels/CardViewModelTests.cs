using AddonManager.App.ViewModels;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;
using static AddonManager.App.Tests.ViewModels.Boards;

namespace AddonManager.App.Tests.ViewModels;

public sealed class CardViewModelTests
{
    [Fact]
    public void A_single_code_card_shows_its_code_and_name()
    {
        var vm = new CardViewModel(Card(1, "Arlanda", codes: ["ESSA"]), null, true);

        Assert.Equal("ESSA", vm.Code);
        Assert.Equal("Arlanda", vm.Name);
        Assert.Null(vm.Subtitle);
    }

    [Fact]
    public void A_several_card_shows_several_and_its_codes()
    {
        var vm = new CardViewModel(Card(1, "Stockholm", codes: ["ESSA", "ESSB"]), "Pkg", true);

        Assert.Equal("(several)", vm.Code);
        Assert.Equal("ESSA, ESSB", vm.Details);
        Assert.Equal("Pkg", vm.Subtitle);
    }

    [Fact]
    public void Automation_name_is_the_code_and_name_or_just_the_name()
    {
        Assert.Equal("LOWI Innsbruck", new CardViewModel(Card(1, "Innsbruck", codes: ["LOWI"]), null, true).ToString());
        Assert.Equal("EPWA Chopin Airport", new CardViewModel(Card(1, "EPWA Chopin Airport", codes: ["EPWA"]), null, true).ToString());
        Assert.Equal("(several) Stockholm", new CardViewModel(Card(1, "Stockholm", codes: ["ESSA", "ESSB"]), null, true).ToString());
        Assert.Equal("Nothing", new CardViewModel(Card(1, "Nothing"), null, true).ToString());
    }

    [Fact]
    public void A_card_without_codes_has_no_code() => Assert.Null(new CardViewModel(Card(1, "Nothing"), null, true).Code);

    [Fact]
    public void Warnings_use_the_fixed_copy()
    {
        var warnings = new List<CardWarning>
        {
            new(WarningKind.TwoGsxProfiles, new PackageName("essa-a.ini")) { Code = Code("ESSA") },
            new(WarningKind.NotFound, new PackageName("gone")),
            new(WarningKind.DuplicatePackage, new PackageName("dup")),
            new(WarningKind.DuplicateCopy, new PackageName("copy")),
            new(WarningKind.LiveryWithoutAircraft, new PackageName("livery")),
        };
        var vm = new CardViewModel(Card(1, "Arlanda", codes: ["ESSA"], warnings: warnings), null, true);

        Assert.Equal(
            ["Two GSX profiles: ESSA", "Not found: gone", "Duplicate Package: dup", "Duplicate copy: copy", "Livery without aircraft: livery"],
            vm.Warnings);
    }

    [Fact]
    public void Warnings_summary_is_the_warning_itself_or_a_count()
    {
        CardViewModel Of(params string[] packages) => new(
            Card(1, "Arlanda", codes: ["ESSA"], warnings: [.. packages.Select(p => new CardWarning(WarningKind.NotFound, new PackageName(p)))]), null, true);

        Assert.Equal("", Of().WarningsSummary);
        Assert.Equal("Not found: a", Of("a").WarningsSummary);
        Assert.Equal("3 warnings", Of("a", "b", "c").WarningsSummary);
    }

    [Fact]
    public void Package_count_is_singular_for_one()
    {
        Assert.Equal("1 package", CardText.PackageCount(1));
        Assert.Equal("2 packages", CardText.PackageCount(2));
    }

    private static Card WithPackages(Card card, params CardPackage[] packages) => card with { Packages = packages };

    private static CardPackage Profile(string name) => Package(name) with { Kind = PackageKind.GsxProfile };

    private static BuiltInPart BuiltIn() => new(new PackageName("official"), "Official", null, null, AircraftRole.None);

    [Fact]
    public void Shows_the_creator_and_the_version_on_the_dimmed_line()
    {
        var card = Card(1, "Arlanda", codes: ["ESSA"], packages: ["a", "b", "c"]);
        card = WithPackages(card, Package("a") with { Creator = "Drzewiecki Design", Version = "2.1.0" }, card.Packages[1], card.Packages[2]);

        var vm = new CardViewModel(card, null, true);

        Assert.Equal("Drzewiecki Design", vm.Creator);
        Assert.Equal("v2.1.0 · 3 packages", vm.Details);
    }

    [Fact]
    public void A_version_that_starts_with_v_gets_no_second_one()
    {
        Assert.Equal("v1.0", CardText.Version("v1.0"));
        Assert.Equal("V2", CardText.Version("V2"));
        Assert.Equal("v3.0", CardText.Version(" 3.0 "));
        Assert.Null(CardText.Version(" "));
        Assert.Null(CardText.Version(null));
    }

    [Fact]
    public void Blank_creator_and_version_show_nothing()
    {
        var card = Card(1, "Arlanda", codes: ["ESSA"]);
        var vm = new CardViewModel(WithPackages(card, Package("Arlanda") with { Creator = "  ", Version = " " }), null, true);

        Assert.Null(vm.Creator);
        Assert.Null(vm.Details);
    }

    [Fact]
    public void Gsx_profiles_are_not_counted_as_packages()
    {
        var card = WithPackages(Card(1, "Arlanda", codes: ["ESSA"]), Package("a"), Profile("p1.ini"), Profile("p2.ini"));

        Assert.Null(new CardViewModel(card, null, true).Details);
    }

    [Fact]
    public void The_dimmed_line_holds_designators_on_aircraft_and_codes_on_a_several_card()
    {
        var aircraft = new CardViewModel(Card(1, "A320", Category.Aircraft, CardTab.Aircraft, designators: ["A320", "A20N"]), null, false);
        var several = new CardViewModel(Card(2, "Stockholm", codes: ["ESSA", "ESSB"]), null, true);
        var scenery = new CardViewModel(Card(3, "Arlanda", codes: ["ESSA"], designators: ["A320"]), null, true);

        Assert.Equal("A320, A20N", aircraft.Details);
        Assert.Equal("ESSA, ESSB", several.Details);
        Assert.Null(scenery.Details);
    }

    [Fact]
    public void Marketplace_only_on_a_card_of_built_in_parts_and_gsx_profiles()
    {
        var card = Card(1, "Arlanda", codes: ["ESSA"]);

        Assert.True(new CardViewModel(WithPackages(card with { BuiltIns = [BuiltIn()] }, Profile("p.ini")), null, true).IsMarketplace);
        Assert.False(new CardViewModel(card with { BuiltIns = [BuiltIn()] }, null, true).IsMarketplace);
        Assert.False(new CardViewModel(WithPackages(card, Profile("p.ini")), null, true).IsMarketplace);
    }

    [Fact]
    public void The_gsx_pill_shows_the_mark_on_airports_only()
    {
        var installed = Card(1, "Arlanda", codes: ["ESSA"]) with { Gsx = GsxMark.Installed };

        Assert.Equal(GsxMark.Installed, new CardViewModel(installed, null, showGsx: true).GsxPill);
        Assert.Null(new CardViewModel(installed, null, showGsx: false).GsxPill);
        Assert.Null(new CardViewModel(installed with { Gsx = GsxMark.None }, null, showGsx: true).GsxPill);
    }

    [Fact]
    public void No_switch_when_nothing_can_be_switched()
    {
        var card = Card(1, "A", packages: ["a", "b"]);
        var vm = new CardViewModel(WithPackages(card, Package("a") with { CanSwitch = false, On = true }, Package("b") with { CanSwitch = false }), null, false);

        Assert.False(vm.HasSwitch);
        Assert.False(vm.SwitchOn);
    }

    [Fact]
    public void The_switch_is_on_when_any_package_is_on()
    {
        var card = Card(1, "A", packages: ["a", "b"]);
        var vm = new CardViewModel(WithPackages(card, Package("a") with { On = true }, Package("b") with { On = false }), null, false);

        Assert.True(vm.HasSwitch);
        Assert.True(vm.SwitchOn);
    }

    [Fact]
    public async Task The_toggle_command_hands_the_card_to_its_owner()
    {
        CardViewModel? handed = null;
        var vm = new CardViewModel(Card(1, "A"), null, false, c =>
        {
            handed = c;
            return Task.CompletedTask;
        });

        await vm.ToggleCommand.ExecuteAsync(null);
        await new CardViewModel(Card(2, "B"), null, false).ToggleCommand.ExecuteAsync(null);

        Assert.Same(vm, handed);
    }

    [Fact]
    public void Refresh_switch_raises_switch_on_even_when_unchanged()
    {
        var vm = new CardViewModel(Card(1, "A"), null, false);
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.RefreshSwitch();

        Assert.Equal([nameof(CardViewModel.SwitchOn)], changed);
    }
    [Fact]
    public void Update_refreshes_every_property_and_raises_changes()
    {
        var vm = new CardViewModel(Card(1, "Arlanda", codes: ["ESSA"], image: "a.png"), null, true);
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.Update(Card(1, "Renamed", codes: ["ESSA"], image: "b.png", state: CardState.Off), "sub", true);

        Assert.Equal("Renamed", vm.Name);
        Assert.Equal("sub", vm.Subtitle);
        Assert.Equal("b.png", vm.ImagePath);
        Assert.Equal(CardState.Off, vm.Light);
        Assert.Contains(nameof(CardViewModel.Name), changed);
        Assert.Contains(nameof(CardViewModel.Light), changed);
        Assert.DoesNotContain(nameof(CardViewModel.Code), changed);
    }

    [Theory]
    [InlineData("EPWA", "EPWA Chopin Airport", "Chopin Airport")]
    [InlineData("EPWA", "epwa - Warsaw", "Warsaw")]
    [InlineData("EPWA", "Chopin Airport", "Chopin Airport")]
    [InlineData("EPWA", "EPWA", "EPWA")]
    [InlineData("ESS", "ESSA Arlanda", "ESSA Arlanda")]
    [InlineData(null, "EPWA Chopin Airport", "EPWA Chopin Airport")]
    public void The_title_drops_the_code_the_card_already_shows(string? code, string name, string title)
        => Assert.Equal(title, CardViewModel.TitleOf(code, name));

    [Fact]
    public void Only_stored_cards_can_be_dragged_and_they_carry_their_section()
    {
        var stored = new CardViewModel(Card(1, "Arlanda", codes: ["ESSA"]), null, true);
        var provisional = new CardViewModel(Card(null, "pkg", Category.Aircraft, CardTab.Aircraft), null, false);

        Assert.True(stored.CanDrag);
        Assert.Equal(Category.Scenery, stored.Section);
        Assert.False(provisional.CanDrag);
        Assert.Equal(Category.Aircraft, provisional.Section);
    }
}
