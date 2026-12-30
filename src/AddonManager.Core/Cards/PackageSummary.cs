using AddonManager.Core.Content;
using AddonManager.Core.Packages;

namespace AddonManager.Core.Cards;

/// <summary>
/// <c>NotFound</c>: the Package's folder is gone, whatever the reason (a deleted folder, a Library whose drive is not connected, a folder that cannot be read); it keeps its card until the user removes it (spec 4.4).
/// </summary>
public enum Presence { Found, NotFound }

/// <summary><c>GsxProfile</c>: switching profiles is Later, so a profile is locked and never counted.</summary>
public enum LockReason { None, GsxProfile }

/// <summary>Everything the board, placement and editor need to know about one Package (spec 6.1 to 6.4).</summary>
/// <param name="Path">The active copy, or the last known path.</param>
/// <param name="Codes">The Package's real Airport links as the card shows them (manual links added), sorted.</param>
/// <param name="OwnCodes">The ICAO codes the Package's own content gives it (BGL records and name or title tokens), whatever its card says; what the memo stores.</param>
/// <param name="Copies">Every Library copy path, for the Duplicate copy choice.</param>
/// <param name="Airports">The records (name and position) of the Airports among <paramref name="Codes"/>, sorted by ICAO code; an ICAO code with neither is absent.</param>
/// <param name="Section">The section the manifest's <c>content_type</c> gives, computed at every read and never stored (spec 3.2); the remembered content type for a Not found Package.</param>
/// <param name="TypeDesignators">The distinct ICAO type designators of the Package's <c>aircraft.cfg</c> files, sorted; the memo's for a Package whose content isn't read.</param>
public sealed record PackageSummary(
    PackageName Name,
    string DisplayName,
    string Path,
    PackageSource Source,
    Presence Presence,
    LockReason Lock,
    bool HasContent,
    Category Section,
    string? ContentType,
    string? Version,
    string? ThumbnailPath,
    IReadOnlyList<AirportCode> Codes,
    IReadOnlyList<AirportCode> OwnCodes,
    AircraftPlace? Aircraft,
    LibraryRoot? Library,
    IReadOnlyList<PackageCopy> Copies,
    IReadOnlyList<AirportRecord> Airports,
    IReadOnlyList<string> TypeDesignators)
{
    /// <summary>What the Package is; a GSX profile comes from <see cref="ProfileCatalog"/>.</summary>
    public PackageKind Kind { get; init; } = PackageKind.Folder;

    /// <summary>The manifest's creator; null for a Package whose content is not read.</summary>
    public string? Creator { get; init; }

    /// <summary>The ICAO codes of the airports it replaces (<see cref="AirportRecord.Replaces"/>); empty for a Package whose content is not read.</summary>
    public IReadOnlyList<AirportCode> Replaces { get; init; } = [];

    /// <summary>The scenery a GSX profile says it is made for; null for other Packages.</summary>
    public string? Scenario { get; init; }

    /// <summary>A GSX profile that is turned off.</summary>
    public bool Off { get; init; }

    /// <summary>The Package's identity across kinds.</summary>
    public PackageKey Key => new(Kind, Name);

    /// <summary>A Library Package or a GSX profile; only those get a card.</summary>
    public bool IsEligible => Source is PackageSource.Library or PackageSource.GsxFolder;
}

/// <summary>The facts last seen for a Package, kept so a Not found Package still shows them (spec 11).</summary>
public sealed record PackageMemo(
    string Path,
    PackageSource Source,
    string DisplayName,
    string? ContentType,
    string? Version,
    string? ThumbnailPath,
    List<AirportCode> Codes,
    List<AirportRecord> Airports)
{
    /// <summary>What an Aircraft Package is grouped by; null for one with a card of its own, and in a memo from before plan 4.</summary>
    public AircraftPlace? Aircraft { get; init; }

    /// <summary>The ICAO type designators from its <c>aircraft.cfg</c> files, sorted.</summary>
    public List<string> TypeDesignators { get; init; } = [];

    /// <summary>Field-by-field equality; record equality would compare the lists by reference.</summary>
    public bool SameAs(PackageMemo? other)
        => other is not null
           && string.Equals(Path, other.Path, StringComparison.OrdinalIgnoreCase)
           && Source == other.Source
           && DisplayName == other.DisplayName
           && ContentType == other.ContentType
           && Version == other.Version
           && ThumbnailPath == other.ThumbnailPath
           && Codes.SequenceEqual(other.Codes)
           && Aircraft == other.Aircraft
           && Airports.SequenceEqual(other.Airports)
           && TypeDesignators.SequenceEqual(other.TypeDesignators);
}
