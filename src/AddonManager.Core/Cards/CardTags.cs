using AddonManager.Core.Packages;

namespace AddonManager.Core.Cards;

/// <summary>The tags of a card (#50): the folders between the Library and its Packages, with what the user added and removed.</summary>
public static class CardTags
{
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    /// <summary>The folder name that says nothing about what is in it.</summary>
    private const string Skipped = "Community";

    internal static IReadOnlyList<string> Of(CardRecord record, IEnumerable<PackageSummary> packages)
        => [.. Folders(packages.Select(p => (p.Library, p.Path)))
            .Where(f => !record.RemovedTags.Contains(f))
            .Concat(record.AddedTags)
            .Distinct(Names)
            .Order(Names)];

    /// <summary>The tags the folders give, before what the user added and removed.</summary>
    internal static IEnumerable<string> Folders(IEnumerable<(LibraryRoot? Library, string Path)> packages)
        => packages
            .Where(p => p.Library is not null)
            .SelectMany(p => FoldersBetween(p.Library!.Path, p.Path))
            .Where(f => !Names.Equals(f, Skipped));

    /// <summary><c>C:\Lib</c> and <c>C:\Lib\scenery\europe\essa-x</c> give <c>scenery</c> and <c>europe</c>.</summary>
    private static IEnumerable<string> FoldersBetween(string library, string package)
        => Path.GetRelativePath(PathNormalizer.Normalize(library), PathNormalizer.Normalize(package)).Split(Path.DirectorySeparatorChar)[..^1];
}
