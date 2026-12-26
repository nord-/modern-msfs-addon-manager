using AddonManager.Core.Packages;

namespace AddonManager.Core.Community;

/// <summary>A folder outside every Library that Community has links into, and how many.</summary>
public sealed record LinkedFolder(string Folder, int Count);

/// <summary>"Linked from other folders" (spec 2.2, 5 case 2).</summary>
public static class LinkedFolders
{
    // FSDT's Addon Manager owns its own links; its folder is never suggested (rule 21).
    private const string Fsdt = @"\FSDT Addon Manager\MSFS\";

    /// <summary>
    /// The folders that hold the targets of junctions pointing outside every one of <paramref name="libraries"/>, sorted by folder.
    /// Symlinks are not counted: they are never touched, so their add-ons could never be switched.
    /// </summary>
    public static IReadOnlyList<LinkedFolder> Of(IReadOnlyList<CommunityEntryInfo> community, IReadOnlyList<string> libraries)
        => [.. community
            .Where(e => e is { Kind: EntryKind.Junction, TargetExists: true, HasManifest: true, Target: not null }
                        && !libraries.Any(l => PathNormalizer.IsUnder(e.Target, l)))
            .Select(e => Path.GetDirectoryName(PathNormalizer.Normalize(e.Target!)))
            .OfType<string>()
            .Where(folder => !(folder + @"\").Contains(Fsdt, StringComparison.OrdinalIgnoreCase))
            .GroupBy(folder => folder, StringComparer.OrdinalIgnoreCase)
            .Select(g => new LinkedFolder(g.Key, g.Count()))
            .OrderBy(r => r.Folder, StringComparer.OrdinalIgnoreCase)];
}
