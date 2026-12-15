using AddonManager.Core.Cards;

namespace AddonManager.Core.State;

/// <summary>The user's stored data for one Package.</summary>
public sealed record PackageState
{
    /// <summary>The card the Package is on; <c>null</c> while it has none (rule R2).</summary>
    public long? CardId { get; init; }

    /// <summary>The facts last seen, so a Not found Package keeps its card (spec 11).</summary>
    public PackageMemo? Memo { get; init; }
}
