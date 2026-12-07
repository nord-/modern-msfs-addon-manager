using AddonManager.App.ViewModels;

namespace AddonManager.App.Tests.ViewModels;

public sealed class CreditLineTests
{
    [Theory]
    [InlineData("Drzewiecki Design", "1.6.0", "Drzewiecki Design", " · v1.6.0")]
    [InlineData(null, "1.6.0", null, "v1.6.0")]
    [InlineData("A", null, "A", null)]
    public void A_credit_keeps_the_creator_and_the_version_apart(string? creator, string? version, string? expectedCreator, string? expectedVersion)
        => Assert.Equal(new CreditLine(expectedCreator, expectedVersion), CreditLine.Of(creator, version));

    [Theory]
    [InlineData(" ", " ")]
    [InlineData(null, null)]
    public void Nothing_known_gives_no_credit(string? creator, string? version) => Assert.Null(CreditLine.Of(creator, version));
}
