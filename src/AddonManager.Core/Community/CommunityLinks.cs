using AddonManager.Core.Packages;

namespace AddonManager.Core.Community;

/// <summary>Reads the links to a Package out of the classified Community; a Package is on when Community links to it (rule 59).</summary>
public static class CommunityLinks
{
    /// <summary>The Linked entries that point to a copy of <paramref name="package"/>, ordered by entry name.</summary>
    public static IReadOnlyList<ClassifiedEntry> LinksTo(IReadOnlyList<ClassifiedEntry> community, PackageName package)
        => [.. community
            .Where(e => e.Case == EntryCase.Linked && e.Package!.Name == package)
            .OrderBy(e => e.Entry.Name, StringComparer.OrdinalIgnoreCase)];

    public static bool IsOn(IReadOnlyList<ClassifiedEntry> community, PackageName package)
        => LinksTo(community, package).Count > 0;
}
