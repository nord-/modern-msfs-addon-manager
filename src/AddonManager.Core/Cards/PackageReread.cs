using AddonManager.Core.Content;
using AddonManager.Core.Packages;

namespace AddonManager.Core.Cards;

/// <summary>Some Packages read again without a scan (#47).</summary>
/// <param name="Looked">Every copy that was looked at.</param>
/// <param name="Found">Those whose folder is there, with the manifest as it is now.</param>
/// <param name="Content">What was read from the found copies.</param>
public sealed record PackageReread(IReadOnlyList<PackageCopy> Looked, IReadOnlyList<PackageCopy> Found, ContentScanResult Content);
