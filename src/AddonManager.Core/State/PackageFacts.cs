using AddonManager.Core.Community;
using AddonManager.Core.Packages;

namespace AddonManager.Core.State;

/// <summary>Facts about one Package that combine the index and the current Community.</summary>
internal static class PackageFacts
{
    /// <summary>The copy Community links to, else the highest version.</summary>
    public static PackageCopy? ActiveCopy(PackageName name, PackageIndex index, IReadOnlyList<ClassifiedEntry> community)
        => ActiveCopySelector.Select(name, index, CommunityLinks.LinksTo(community, name).FirstOrDefault()?.Entry.Target);
}
