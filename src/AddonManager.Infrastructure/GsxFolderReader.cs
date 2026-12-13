using AddonManager.Core.Gsx;

namespace AddonManager.Infrastructure;

/// <summary>
/// Lists the GSX profile folder (spec 12: "GSX folder access"). Read on every scan run and never cached (plan 4, D2). It also reads the
/// <c>creator</c> of each profile file, display only and never stored (spec 5.3).
/// </summary>
public static class GsxFolderReader
{
    /// <summary>Reads the <c>.ini</c> files at the top level of <paramref name="folder"/>; a folder that is missing or cannot be listed is <see cref="GsxFolderContent.Missing"/>.</summary>
    public static GsxFolderContent Read(string folder) => Read(folder, f => Directory.EnumerateFiles(f, "*.ini"));

    internal static GsxFolderContent Read(string folder, Func<string, IEnumerable<string>> listFiles) => Read(folder, listFiles, ReadCreator);

    internal static GsxFolderContent Read(string folder, Func<string, IEnumerable<string>> listFiles, Func<string, string?> readCreator)
    {
        try
        {
            var names = listFiles(folder).Select(path => Path.GetFileName(path)).ToList();
            var content = GsxFolderContent.FromFiles(folder, names);
            return content with { Profiles = [.. content.Profiles.Select(p => p with { Creator = readCreator(p.Path) })] };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // DirectoryNotFoundException is an IOException: a folder deleted between the check and the listing lands here too.
            return GsxFolderContent.Missing;
        }
    }

    /// <summary>The value of <c>creator</c> in the <c>[general]</c> section; null when it is blank, missing or the file cannot be read.</summary>
    internal static string? ReadCreator(string path)
    {
        try
        {
            var inGeneral = false;
            foreach (var raw in File.ReadLines(path))
            {
                var line = raw.Trim();
                if (line.StartsWith('['))
                {
                    // [general] is over: nothing after it can hold the creator.
                    if (inGeneral)
                        return null;
                    inGeneral = line.Equals("[general]", StringComparison.OrdinalIgnoreCase);
                }
                else if (inGeneral && line.IndexOf('=') is > 0 and var eq && line[..eq].TrimEnd().Equals("creator", StringComparison.OrdinalIgnoreCase))
                {
                    return line[(eq + 1)..].Trim() is { Length: > 0 } value ? value : null;
                }
            }

            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
