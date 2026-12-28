using AddonManager.Core.Cards;
using AddonManager.Core.Packages;

namespace AddonManager.Core.Gsx;

/// <summary>What one read of the GSX folder found: its <c>.ini</c> and <c>.off</c> profiles. It is never cached (plan 4, D2).</summary>
/// <param name="Found">False when the folder does not exist or cannot be listed.</param>
public sealed record GsxFolderContent(bool Found, IReadOnlyList<GsxProfile> Profiles)
{
    public static readonly GsxFolderContent Missing = new(false, []);

    /// <summary>The pure part of reading the folder: every <c>.ini</c> and <c>.off</c> whose name yields an Airport code is a profile; other files are ignored (spec 6).</summary>
    public static GsxFolderContent FromFiles(string folder, IEnumerable<string> fileNames)
    {
        var profiles = new List<GsxProfile>();
        foreach (var file in fileNames)
        {
            if (GsxFileName.TryParse(file, out var code) && code != default)
            {
                profiles.Add(new GsxProfile(new PackageName(Path.GetFileNameWithoutExtension(file)), code, Path.Combine(folder, file))
                {
                    Off = Path.GetExtension(file).Equals(GsxFileName.OffExtension, StringComparison.OrdinalIgnoreCase),
                });
            }
        }

        return new GsxFolderContent(
            true,
            [.. profiles.OrderBy(p => p.Name.Value, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Path, StringComparer.OrdinalIgnoreCase)]);
    }
}
