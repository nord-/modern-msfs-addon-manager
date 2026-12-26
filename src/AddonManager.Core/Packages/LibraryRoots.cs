namespace AddonManager.Core.Packages;

/// <summary>Resolves which registered Libraries contain a path; Libraries may be nested (spec 3.1).</summary>
public static class LibraryRoots
{
    /// <summary>The innermost Library containing <paramref name="path"/>, reachable or not; null when none does.</summary>
    public static LibraryRoot? Innermost(IReadOnlyList<LibraryRoot> libraries, string path)
        => libraries
            .Where(lib => PathNormalizer.IsUnder(path, lib.Path))
            .MaxBy(lib => PathNormalizer.Normalize(lib.Path).Length);

    /// <summary>True when <paramref name="folder"/> is, holds or lies inside one of the sim's folders (spec 3.2, rule 16).</summary>
    public static bool OverlapsSim(string folder, IReadOnlyList<string> simFolders)
        => simFolders.Any(sim => PathNormalizer.IsUnder(folder, sim) || PathNormalizer.IsUnder(sim, folder));

    /// <summary>True when both lists have the same Libraries (paths compared as folders, so case and a trailing backslash do not matter) in the same order.</summary>
    public static bool SameList(IReadOnlyList<LibraryRoot> a, IReadOnlyList<LibraryRoot> b)
        => a.Count == b.Count && a.Zip(b).All(pair => PathNormalizer.AreEqual(pair.First.Path, pair.Second.Path));
}
