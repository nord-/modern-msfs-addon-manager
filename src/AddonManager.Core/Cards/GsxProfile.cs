using AddonManager.Core.Content;
using AddonManager.Core.Packages;

namespace AddonManager.Core.Cards;

/// <summary>One profile Package: an <c>.ini</c> file in the GSX folder, or an <c>.off</c> one when turned off (spec 6).</summary>
/// <param name="Name">The file name without its extension, which is also the display name (spec 8).</param>
/// <param name="Code">The ICAO code the file name yields.</param>
/// <param name="Path">The file's path.</param>
public sealed record GsxProfile(PackageName Name, AirportCode Code, string Path)
{
    /// <summary>The file is <c>.off</c>: listed, but not counted as a profile of the Airport.</summary>
    public bool Off { get; init; }

    /// <summary>The <c>creator</c> in the <c>[general]</c> section of the file (<see cref="Path"/>); null when there is none. Display only, never stored.</summary>
    public string? Creator { get; init; }

    /// <summary>The <c>version</c> of the same section; as <see cref="Creator"/>.</summary>
    public string? Version { get; init; }

    /// <summary>The <c>scenario</c> of the same section, the scenery the profile is made for; as <see cref="Creator"/>.</summary>
    public string? Scenario { get; init; }
}
