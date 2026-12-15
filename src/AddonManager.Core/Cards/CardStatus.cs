using AddonManager.Core.Content;
using AddonManager.Core.Packages;

namespace AddonManager.Core.Cards;

/// <summary>The state of a card's switch (spec 6.3): on, off, mixed when some of its switchable Packages are on and some off. <c>Locked</c>: no Package of the card can be switched (a GSX profile, or one that is Not found or in no registered Library).</summary>
public enum CardState { On, Off, Mixed, Locked }

public enum WarningKind { DuplicateCopy, NotFound }

/// <summary>A warning about one Package of a card (spec 6.7).</summary>
public sealed record CardWarning(WarningKind Kind, PackageName Package);

/// <summary>Sim-managed content that belongs to a card but is never a Package of it: an official Airport, or an aircraft base, livery or add-on (spec 6.4, rule A6).</summary>
public sealed record BuiltInPart(PackageName Name, string DisplayName, AirportCode? Code, string? Container, AircraftRole Role)
{
    /// <summary>The manifest's creator.</summary>
    public string? Creator { get; init; }

    /// <summary>The manifest's package version.</summary>
    public string? Version { get; init; }
}

/// <summary>What the banner above the wall shows from the board (spec 10). <c>GsxFolderMissing</c>: the GSX folder does not exist while a profile is stored on a card (spec 8).</summary>
public sealed record Banner(bool GsxFolderMissing);
