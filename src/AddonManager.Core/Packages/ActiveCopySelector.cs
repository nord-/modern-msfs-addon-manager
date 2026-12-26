namespace AddonManager.Core.Packages;

/// <summary>Picks the one copy of a Package that may be linked (rework spec section 4).</summary>
public static class ActiveCopySelector
{
    /// <summary>The copy Community links to, else the first of <see cref="PackageIndex.CopiesOf"/>: the highest version.</summary>
    public static PackageCopy? Select(PackageName name, PackageIndex index, string? communityTarget)
    {
        var copies = index.CopiesOf(name);
        return copies.FirstOrDefault(c => communityTarget is not null && PathNormalizer.AreEqual(c.Path, communityTarget))
               ?? copies.FirstOrDefault();
    }
}
