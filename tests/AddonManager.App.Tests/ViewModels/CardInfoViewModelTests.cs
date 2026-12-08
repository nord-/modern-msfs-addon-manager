using AddonManager.App.Session;
using AddonManager.App.ViewModels;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using static AddonManager.App.Tests.ViewModels.Boards;

namespace AddonManager.App.Tests.ViewModels;

public sealed class CardInfoViewModelTests
{
    private static readonly IReadOnlyDictionary<AirportCode, Airport> NoAirports = new Dictionary<AirportCode, Airport>();

    private static Airport AirportNamed(string code, string? name) => new(Code(code), name, null, true);

    private static CardPackage WithCodes(string name, params string[] codes) => Package(name) with { Codes = [.. codes.Select(Code)] };

    [Fact]
    public void Airport_names_come_from_the_analysis_then_from_remembered_records()
    {
        var gone = WithCodes("OrbX EHAM 1.3", "EHAM", "EHRD") with
        {
            Presence = Presence.NotFound,
            Airports = [new AirportRecord(Code("EHAM"), "Remembered Schiphol", null), new AirportRecord(Code("EHRD"), " ", null), new AirportRecord(Code("EHRD"), "Rotterdam The Hague", null)],
        };
        var card = Card(1, "Schiphol", codes: ["EHAM", "EHRD", "EHLE"]) with { Packages = [gone] };
        var airports = new Dictionary<AirportCode, Airport>
        {
            [Code("EHAM")] = AirportNamed("EHAM", "Amsterdam Schiphol"),
            [Code("EHRD")] = AirportNamed("EHRD", " "),
        };

        var vm = CardInfoViewModel.Build(card, Board(card), airports);

        Assert.Equal(["EHAM Amsterdam Schiphol", "EHRD Rotterdam The Hague", "EHLE"], vm.Airports.Select(a => a.Title));
        Assert.Null(vm.Airports[2].Name);
    }

    [Fact]
    public void A_code_only_a_package_has_gets_a_row_after_the_cards_codes()
    {
        var card = Card(1, "Schiphol", codes: ["EHRD", "EHAM"]) with { Packages = [WithCodes("a", "LPMA", "EHAM"), WithCodes("b", "EGLL")] };

        var vm = CardInfoViewModel.Build(card, Board(card), NoAirports);

        Assert.Equal(["EHRD", "EHAM", "EGLL", "LPMA"], vm.Airports.Select(a => a.Code));
    }

    [Fact]
    public void Other_cards_at_the_same_airport_are_listed()
    {
        var card = Card(1, "Schiphol", codes: ["EHAM", "EHRD"]) with { Packages = [Package("a")] };
        var other = Card(2, "Other EHAM", codes: ["EHAM"], packages: ["other"]);
        var provisional = Card(null, "loose", codes: [], packages: ["loose"]) with { Packages = [WithCodes("loose", "EHAM")] };

        var vm = CardInfoViewModel.Build(card, Board(card, other, provisional), NoAirports);

        var eham = vm.Airports[0];
        Assert.Equal([new OtherCard("loose", CardRef.Of(provisional)), new OtherCard("Other EHAM", CardRef.Of(other))], eham.OtherCards);
        Assert.Empty(vm.Airports[1].OtherCards);
    }

    [Fact]
    public void Built_ins_are_listed()
    {
        BuiltInPart builtIn = new(new PackageName("asobo-airport-eham"), "Amsterdam Schiphol", Code("EHAM"), null, AircraftRole.None);
        var card = Card(1, "Schiphol", builtIns: [builtIn]);
        var plain = Card(2, "Plain");

        var vm = CardInfoViewModel.Build(card, Board(card, plain), NoAirports);

        Assert.Equal([new BuiltInRow("Amsterdam Schiphol", "asobo-airport-eham", null)], vm.BuiltIns);
    }

    [Fact]
    public void A_built_in_row_has_its_folder_name_and_credit()
    {
        BuiltInPart builtIn = new(new PackageName("microsoft-airport-essa"), "Kiruna", Code("ESNQ"), null, AircraftRole.None) { Creator = "Microsoft", Version = "1.2.3" };
        var card = Card(1, "Kiruna", builtIns: [builtIn]);

        var vm = CardInfoViewModel.Build(card, Board(card), NoAirports);

        Assert.Equal(new BuiltInRow("Kiruna", "microsoft-airport-essa", new CreditLine("Microsoft", " · v1.2.3")), Assert.Single(vm.BuiltIns));
    }
}
