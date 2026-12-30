using AddonManager.Core.Content;
using AddonManager.Core.Packages;

namespace AddonManager.Core.Cards;

/// <summary>The state of a card's switch (spec 6.3): on, off, mixed when some of its switchable Packages are on and some off. <c>Locked</c>: no Package of the card can be switched (a GSX profile, or one that is Not found).</summary>
public enum CardState { On, Off, Mixed, Locked }

/// <summary>Sim-managed content that belongs to a card but is never a Package of it: an official Airport, or a built-in aircraft.</summary>
public sealed record BuiltInPart(PackageName Name, string DisplayName, AirportCode? Code)
{
    /// <summary>The manifest's creator.</summary>
    public string? Creator { get; init; }

    /// <summary>The manifest's package version.</summary>
    public string? Version { get; init; }

    /// <summary>The Package folder in Official.</summary>
    public string? Path { get; init; }
}
