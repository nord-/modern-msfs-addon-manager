using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.State;

namespace AddonManager.Core.Cards;

/// <summary>
/// The GSX profile Packages (spec 8), next to <see cref="PackageCatalog"/> for folder Packages. A profile is a locked Scenery Package with
/// one ICAO code. Pure: reads <see cref="UserState"/> and <see cref="BoardInput"/> and changes nothing.
/// </summary>
public static class ProfileCatalog
{
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    /// <summary>
    /// A summary for every profile file that is a Package (its Airport is known, or it is already on a card), sorted by name. A profile exists only while its <c>.ini</c> or <c>.off</c> file does: one whose
    /// file is gone is on no card and in no dialog, whether or not the GSX folder is there (Rickard 2026-12-14); its stored row is left as it is.
    /// A profile that is on a card stays a Package, whether or not its ICAO code is known. A file whose Airport the
    /// analysis does not know is not a Package: it is looked at again on every call, since a later scan can make the Airport known.
    /// </summary>
    public static IReadOnlyList<PackageSummary> Build(UserState state, BoardInput input)
    {
        var present = new Dictionary<PackageName, GsxProfile>();
        foreach (var profile in input.Profiles.OrderBy(p => p.Name.Value, Names).ThenBy(p => p.Path, Names))
        {
            if (IsKept(profile, state, input))
            {
                present.TryAdd(profile.Name, profile);
            }
        }

        return [.. present.Values.Select(Make).OrderBy(s => s.Name.Value, Names)];
    }

    /// <summary>The summaries of Packages of both kinds by key; a key with no summary is left out.</summary>
    internal static List<PackageSummary> Resolve(
        IEnumerable<PackageKey> keys,
        IReadOnlyDictionary<PackageName, PackageSummary> folders,
        IReadOnlyList<PackageSummary> profiles)
    {
        var byName = profiles.ToDictionary(p => p.Name);
        return [.. keys
            .Select(k => k.Kind == PackageKind.Folder ? folders.GetValueOrDefault(k.Name) : byName.GetValueOrDefault(k.Name))
            .OfType<PackageSummary>()];
    }

    /// <summary>The facts <see cref="CardPlacer.Place"/> stores for a Found profile.</summary>
    internal static PackageMemo MemoOf(PackageSummary profile)
        => new(profile.Path, PackageSource.GsxFolder, profile.DisplayName, null, null, null, [.. profile.OwnCodes], []);

    /// <summary>A profile already on a card stays a Package even when its Airport is no longer known.</summary>
    private static bool IsKept(GsxProfile profile, UserState state, BoardInput input)
        => IsPackage(profile, input.Analysis) || state.CardOf(new PackageKey(PackageKind.GsxProfile, profile.Name)) is not null;

    private static bool IsPackage(GsxProfile profile, ContentAnalysis analysis)
        => profile.Code != default && analysis.Airports.ContainsKey(profile.Code);

    private static PackageSummary Make(GsxProfile profile)
    {
        IReadOnlyList<AirportCode> codes = profile.Code == default ? [] : [profile.Code];
        return new PackageSummary(
            profile.Name,
            profile.Name.Value,
            profile.Path,
            PackageSource.GsxFolder,
            Presence.Found,
            LockReason.GsxProfile,
            true,
            Category.Scenery,
            null,
            profile.Version,
            null,
            codes,
            codes,
            null,
            null,
            [],
            [],
            [])
        {
            Kind = PackageKind.GsxProfile,
            Creator = profile.Creator,
            Scenario = profile.Scenario,
            Off = profile.Off,
        };
    }
}
