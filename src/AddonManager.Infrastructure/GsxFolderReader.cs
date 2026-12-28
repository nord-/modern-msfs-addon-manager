using System.Text;
using AddonManager.Core.Gsx;

namespace AddonManager.Infrastructure;

/// <summary>
/// Lists the GSX profile folder (spec 12: "GSX folder access"). Read on every scan run and never cached (plan 4, D2). It also reads the
/// <c>creator</c>, <c>version</c> and <c>scenario</c> of each profile file, display only and never stored (rework spec section 6).
/// </summary>
public static class GsxFolderReader
{
    /// <summary>Reads the <c>.ini</c> and <c>.off</c> files at the top level of <paramref name="folder"/>; a folder that is missing or cannot be listed is <see cref="GsxFolderContent.Missing"/>.</summary>
    public static GsxFolderContent Read(string folder) => Read(folder, f => Directory.EnumerateFiles(f, "*.ini").Concat(Directory.EnumerateFiles(f, "*" + GsxFileName.OffExtension)));

    internal static GsxFolderContent Read(string folder, Func<string, IEnumerable<string>> listFiles) => Read(folder, listFiles, ReadGeneral);

    internal static GsxFolderContent Read(string folder, Func<string, IEnumerable<string>> listFiles, Func<string, (string? Creator, string? Version, string? Scenario)> readGeneral)
    {
        try
        {
            var names = listFiles(folder).Select(path => Path.GetFileName(path)).ToList();
            var content = GsxFolderContent.FromFiles(folder, names);
            return content with
            {
                Profiles = [.. content.Profiles.Select(p =>
                {
                    var (creator, version, scenario) = readGeneral(p.Path);
                    return p with { Creator = creator, Version = version, Scenario = scenario };
                })],
            };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // DirectoryNotFoundException is an IOException: a folder deleted between the check and the listing lands here too.
            return GsxFolderContent.Missing;
        }
    }

    /// <summary>UTF-8, else Windows-1252 (ANSI): profiles come from many editors, and ANSI text with accents is not valid UTF-8.</summary>
    internal static string Decode(byte[] file)
    {
        string With(Encoding encoding) => new StreamReader(new MemoryStream(file), encoding).ReadToEnd();
        try
        {
            return With(new UTF8Encoding(false, throwOnInvalidBytes: true));
        }
        catch (DecoderFallbackException)
        {
            return With(CodePagesEncodingProvider.Instance.GetEncoding(1252)!);
        }
    }

    /// <summary>
    /// The <c>creator</c>, <c>version</c> and <c>scenario</c> of the <c>[general]</c> section; each null when it is blank or missing, all three
    /// when the file cannot be read.
    /// </summary>
    internal static (string? Creator, string? Version, string? Scenario) ReadGeneral(string path)
    {
        try
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var inGeneral = false;
            foreach (var raw in Decode(File.ReadAllBytes(path)).Split('\n'))
            {
                var line = raw.Trim();
                if (line.StartsWith('['))
                {
                    // [general] is over: nothing after it counts.
                    if (inGeneral)
                        break;
                    inGeneral = line.Equals("[general]", StringComparison.OrdinalIgnoreCase);
                }
                else if (inGeneral && line.IndexOf('=') is > 0 and var eq && line[(eq + 1)..].Trim() is { Length: > 0 } value)
                {
                    values.TryAdd(line[..eq].TrimEnd(), value);
                }
            }

            return (values.GetValueOrDefault("creator"), values.GetValueOrDefault("version"), values.GetValueOrDefault("scenario"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return default;
        }
    }
}
