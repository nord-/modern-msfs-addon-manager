namespace AddonManager.Core.Content;

/// <summary>Derives a Package's <see cref="Category"/> from its <c>content_type</c> and what its content holds.</summary>
public static class CategoryRules
{
    /// <summary>The category for discovery, before content is read. A <c>null</c> <paramref name="hasBgl"/> means unknown and keeps Scenery.</summary>
    public static Category Provisional(string? contentType, bool? hasBgl)
    {
        if (IsType(contentType, "SCENERY"))
        {
            return hasBgl == false ? Category.Other : Category.Scenery;
        }

        return IsAircraftType(contentType) || IsInstruments(contentType) ? Category.Aircraft : Category.Other;
    }

    /// <summary>
    /// The menu section of a Package, from its manifest <c>content_type</c> alone and computed at every read (rework spec 3.2):
    /// <c>SCENERY</c> gives Scenery, <c>AIRCRAFT</c>, <c>LIVERY</c> and <c>INSTRUMENTS</c> give Aircraft, everything else gives Other.
    /// Whether BGL files are there and whether the Package is air traffic do not decide it.
    /// </summary>
    public static Category Final(string? contentType) => Provisional(contentType, null);

    /// <summary>True for <c>INSTRUMENTS</c>: shown under Aircraft, but never part of Livery or attachment matching.</summary>
    public static bool IsInstruments(string? contentType) => IsType(contentType, "INSTRUMENTS");

    /// <summary>True for <c>AIRCRAFT</c> only.</summary>
    public static bool IsAircraft(string? contentType) => IsType(contentType, "AIRCRAFT");

    /// <summary>True for <c>AIRCRAFT</c> and <c>LIVERY</c>.</summary>
    public static bool IsAircraftType(string? contentType) => IsAircraft(contentType) || IsType(contentType, "LIVERY");

    private static bool IsType(string? contentType, string expected) => string.Equals(contentType?.Trim(), expected, StringComparison.OrdinalIgnoreCase);
}
