using AddonManager.Core.Packages;

namespace AddonManager.Infrastructure;

/// <param name="Folders">The Package folders to look at.</param>
/// <param name="Everything">A folder that gives no Package was added, moved or removed, so everything has to be scanned as well.</param>
public sealed record ChangedFolders(IReadOnlyList<string> Folders, bool Everything);

/// <summary>Which Package folders a set of changed paths belongs to (#80).</summary>
public static class ChangedPackages
{
    /// <summary>The Package folders the changed paths belong to. A file outside every Package gives nothing.</summary>
    public static ChangedFolders FoldersOf(IEnumerable<string> paths, PackageIndex index)
    {
        var known = index.AllCopies.Select(c => PathNormalizer.Normalize(c.Path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var everything = false;
        foreach (var path in paths.Select(p => PathNormalizer.Normalize(p)))
        {
            if (LibraryRoots.Innermost(index.Libraries, path) is not { } library)
                continue;

            var root = PathNormalizer.Normalize(library.Path);
            var above = AtAndAbove(path, root).ToList();
            // From the root down, as a scan walks: the first Package wins, and nothing is found in a folder the scan skips.
            var walked = above.AsEnumerable().Reverse()
                .TakeWhile(f => PathNormalizer.AreEqual(f, root) || !LibraryScanner.IsSkipped(f))
                .ToList();
            var scanned = walked.Find(f => File.Exists(Path.Combine(f, "manifest.json")));
            // A known one is looked at too, so it is found gone.
            var held = above.Find(known.Contains);
            if (scanned is not null)
                folders.Add(scanned);
            if (held is not null)
                folders.Add(held);
            if (scanned is null && ((walked.Count == above.Count && Directory.Exists(path))
                || (held is null && known.Any(k => PathNormalizer.IsUnder(k, path)))))
            {
                everything = true;
                folders.UnionWith(known.Where(k => PathNormalizer.IsUnder(k, path)));
            }
        }

        return new ChangedFolders([.. folders.Order(StringComparer.OrdinalIgnoreCase)], everything);
    }

    /// <summary>The path and the folders above it, nearest first, up to the Library root.</summary>
    private static IEnumerable<string> AtAndAbove(string path, string root)
    {
        for (var folder = path; folder is not null && PathNormalizer.IsUnder(folder, root); folder = Path.GetDirectoryName(folder))
            yield return folder;
    }
}
