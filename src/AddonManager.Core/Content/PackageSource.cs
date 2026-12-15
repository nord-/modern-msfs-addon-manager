namespace AddonManager.Core.Content;

/// <summary>Where a Package lives. <c>Community</c> means a real folder or another tool's link in Community; <c>GsxFolder</c> a GSX profile file.</summary>
public enum PackageSource
{
    Library,
    Community,
    SimManaged,
    GsxFolder,
}
