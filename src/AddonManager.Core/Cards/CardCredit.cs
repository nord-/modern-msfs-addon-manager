using AddonManager.Core.Packages;

namespace AddonManager.Core.Cards;

/// <summary>
/// Who made a card's scenery or aircraft and which version it is (spec 5.2). It is the first Package of the card by folder name,
/// else the first built-in part. GSX profiles are skipped because the line names who made the scenery, not the profile.
/// A blank creator or version counts as none.
/// </summary>
public sealed record CardCredit(string? Creator, string? Version)
{
    public static CardCredit Of(Card card)
    {
        var package = card.Packages.FirstOrDefault(p => p.Kind != PackageKind.GsxProfile);
        if (package is not null)
        {
            return Clean(package.Creator, package.Version);
        }

        var part = card.BuiltIns.FirstOrDefault();
        return part is null ? new CardCredit(null, null) : Clean(part.Creator, part.Version);
    }

    private static CardCredit Clean(string? creator, string? version) => new(Trimmed(creator), Trimmed(version));

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
