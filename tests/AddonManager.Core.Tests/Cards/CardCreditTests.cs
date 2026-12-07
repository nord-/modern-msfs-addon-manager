using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;

namespace AddonManager.Core.Tests.Cards;

public sealed class CardCreditTests
{
    private static CardPackage Pkg(string name, string? creator, string? version)
        => CardRecords.Package(name) with { Creator = creator, Version = version };

    private static CardPackage Profile(string name)
        => CardRecords.Package(name) with { Kind = PackageKind.GsxProfile };

    [Fact]
    public void Takes_the_first_package_of_the_card()
    {
        var card = CardRecords.Card(Pkg("a", "A", "1.0"), Pkg("b", "B", "2.0"));

        Assert.Equal(new CardCredit("A", "1.0"), CardCredit.Of(card));
    }

    [Fact]
    public void Skips_gsx_profiles()
    {
        var card = CardRecords.Card(Profile("LukSid") with { Creator = "Profile maker", Version = "9" }, Pkg("z", "Orbx", "3"));

        Assert.Equal(new CardCredit("Orbx", "3"), CardCredit.Of(card));
    }

    [Fact]
    public void Falls_back_to_the_first_built_in_part()
    {
        var part = new BuiltInPart(new PackageName("ensb"), "ENSB", null, null, AircraftRole.None) { Creator = "Microsoft", Version = "1.2.3" };
        var card = CardRecords.Card(Profile("ENSB-LukSid")) with { BuiltIns = [part] };

        Assert.Equal(new CardCredit("Microsoft", "1.2.3"), CardCredit.Of(card));
    }

    [Fact]
    public void Keeps_a_creator_without_a_version()
        => Assert.Equal(new CardCredit("A", null), CardCredit.Of(CardRecords.Card(Pkg("a", "A", null))));

    [Fact]
    public void Keeps_a_version_without_a_creator()
        => Assert.Equal(new CardCredit(null, "1.0"), CardCredit.Of(CardRecords.Card(Pkg("a", null, "1.0"))));

    [Fact]
    public void Blank_values_count_as_none()
        => Assert.Equal(new CardCredit(null, null), CardCredit.Of(CardRecords.Card(Pkg("a", "  ", " "))));

    [Fact]
    public void Nothing_to_pick_gives_neither()
        => Assert.Equal(new CardCredit(null, null), CardCredit.Of(CardRecords.Card(Profile("p"))));
}
