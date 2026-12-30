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

    private static Card WithPackages(Card card, params CardPackage[] packages) => card with { Packages = packages };

    private static CardPackage Profile(string name) => Package(name) with { Kind = PackageKind.GsxProfile };

    [Fact]
    public void The_pills_are_the_tags_then_marketplace_then_gsx()
    {
        var card = WithPackages(Card(1, "Arlanda", codes: ["ESSA"]), Profile("p.ini")) with
        {
            BuiltIns = [BuiltIn()], Gsx = GsxMark.Installed, Tags = ["europe", "scenery"],
        };
        var vm = new CardViewModel(card, null, true);
        var pills = vm.Pills;

        Assert.Equal([new Pill("europe", "Tag"), new Pill("scenery", "Tag"), new Pill("MARKETPLACE", "Marketplace"), new Pill("GSX", "Installed")], pills);

        vm.Update(card, null, true);
        Assert.Same(pills, vm.Pills);
    }

    private static BuiltInPart BuiltIn() => new(new PackageName("official"), "Official", null);

    [Fact]
    public void Shows_the_creator_and_the_version_on_the_credit_line()
    {
        var card = Card(1, "Arlanda", codes: ["ESSA"], packages: ["a", "b", "c"]);
        card = WithPackages(card, Package("a") with { Creator = "Drzewiecki Design", Version = "2.1.0" }, card.Packages[1], card.Packages[2]);

        var vm = new CardViewModel(card, null, true);

        Assert.Equal(new CreditLine("Drzewiecki Design", " · v2.1.0"), vm.Credit);
    }

    [Fact]
    public void Update_raises_a_credit_change_only_when_the_creator_or_the_version_changes()
    {
        Card Of(string version) => WithPackages(Card(1, "Arlanda", codes: ["ESSA"]), Package("a") with { Creator = "Acme", Version = version });
        var vm = new CardViewModel(Of("1.0"), null, true);
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.Update(Of("1.0"), null, true);
        Assert.DoesNotContain(nameof(CardViewModel.Credit), changed);

        vm.Update(Of("2.0"), null, true);
        Assert.Contains(nameof(CardViewModel.Credit), changed);
        Assert.Equal("Acme · v2.0", vm.Credit!.Text);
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

        Assert.Null(vm.Credit);
    }

    [Fact]
    public void The_creator_and_the_version_are_each_shown_alone_when_the_other_is_missing()
    {
        var card = Card(1, "Arlanda", codes: ["ESSA"]);

        Assert.Equal(new CreditLine("Acme", null), new CardViewModel(WithPackages(card, Package("Arlanda") with { Creator = "Acme", Version = " " }), null, true).Credit);
        Assert.Equal(new CreditLine(null, "v1.2"), new CardViewModel(WithPackages(card, Package("Arlanda") with { Creator = " ", Version = "1.2" }), null, true).Credit);
    }

    [Fact]
    public void Marketplace_is_amber_only_while_an_add_on_that_replaces_the_airport_is_on()
    {
        var replacing = Package("Arlanda") with { Replaces = [Code("ESSA")], On = true };
        var card = Card(1, "Arlanda", codes: ["ESSA"]) with { BuiltIns = [BuiltIn() with { Code = Code("ESSA") }] };

        string KindWith(CardPackage package) => Assert.Single(new CardViewModel(WithPackages(card, package), null, true).Pills).Kind;

        Assert.Equal("MarketplaceReplaced", KindWith(replacing));
        Assert.Equal("Marketplace", KindWith(replacing with { On = false }));
        Assert.Equal("Marketplace", KindWith(replacing with { Replaces = [] }));
    }

    [Fact]
    public void A_conflict_names_the_airport_and_the_packages()
    {
        var card = Card(1, "Arlanda", codes: ["ESSA"]);

        Assert.Null(new CardViewModel(card, null, true).Conflict);
        Assert.Equal("ESSA is replaced by a and b. Turn all but one off.",
            new CardViewModel(card with { Conflicts = [new AirportConflict(Code("ESSA"), ["a", "b"])] }, null, true).Conflict);
    }

    [Fact]
    public void Marketplace_on_every_card_with_a_built_in_part_also_beside_an_add_on()
    {
        var card = Card(1, "Arlanda", codes: ["ESSA"]);

        Assert.True(new CardViewModel(WithPackages(card with { BuiltIns = [BuiltIn()] }, Profile("p.ini")), null, true).IsMarketplace);
        Assert.True(new CardViewModel(card with { BuiltIns = [BuiltIn()] }, null, true).IsMarketplace);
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

        vm.Update(Card(1, "Renamed", codes: ["ESSA"], image: "b.png"), "sub", true);

        Assert.Equal("Renamed", vm.Name);
        Assert.Equal("sub", vm.Subtitle);
        Assert.Equal("b.png", vm.ImagePath);
        Assert.Contains(nameof(CardViewModel.Name), changed);
        Assert.Contains(nameof(CardViewModel.ImagePath), changed);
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
    public void An_aircraft_card_shows_its_first_designator_as_its_code()
    {
        var card = Card(1, "Cessna", Category.Aircraft, CardTab.Aircraft, designators: ["C152", "C172"]);

        Assert.Equal("C152", new CardViewModel(card, null, false).Code);
    }

    [Fact]
    public void A_card_with_two_copies_of_a_package_has_duplicates()
    {
        var copy = new PackageCopy(new PackageName("a"), @"C:\Lib\a", new LibraryRoot(@"C:\Lib"), new Manifest(null, null, null, null, []));
        var card = Card(1, "a") with { Packages = [Package("a") with { Copies = [copy, copy with { Path = @"D:\Lib\a" }] }] };

        Assert.True(new CardViewModel(card, null, false).HasDuplicates);
        Assert.False(new CardViewModel(Card(1, "a"), null, false).HasDuplicates);
    }

    [Fact]
    public void A_card_is_not_found_only_when_every_package_is()
    {
        var gone = Package("a") with { Presence = Presence.NotFound, CanSwitch = false };

        Assert.True(new CardViewModel(Card(1, "a") with { Packages = [gone] }, null, false).IsNotFound);
        Assert.False(new CardViewModel(Card(1, "a") with { Packages = [gone, Package("b")] }, null, false).IsNotFound);
    }
}
