using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Sim2020.Bgl;

namespace AddonManager.Sim2020.Content;

/// <summary>
/// Reads the facts of one Package folder: its change marker, BGL airport records, aircraft containers and thumbnail. Read-only.
/// Bad content gives an empty result; cancellation and an <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/>
/// when the Package itself can't be accessed propagate, so the scanner can keep the old content.
/// </summary>
public sealed class PackageContentReader(AirportNames airportNames) : IPackageContentReader
{
    private const string ManifestFile = "manifest.json";
    private const string LayoutFile = "layout.json";
    private const string AirplanesPrefix = @"SimObjects\Airplanes\";

    public ChangeMarker? ReadMarker(string packagePath)
    {
        if (!PackageExists(packagePath))
            return null;

        // Only a missing file counts as missing: an access error must propagate, or the scanner would drop cached content as vanished.
        if (Stat(Path.Combine(packagePath, ManifestFile)) is not { } manifest)
        {
            PackageExists(packagePath);
            return null;
        }

        var layout = Stat(Path.Combine(packagePath, LayoutFile));
        return new ChangeMarker(manifest.Ticks, manifest.Size, layout?.Ticks, layout?.Size);
    }

    public PackageContent? Read(ScanTarget target, ChangeMarker marker)
    {
        if (!PackageExists(target.Path))
            return null;

        List<string> files;
        try
        {
            files = [.. LayoutReader.ListFiles(target.Path).Order(StringComparer.OrdinalIgnoreCase)];
        }
        catch (DirectoryNotFoundException)
        {
            // Vanished between the existence check and the listing: null when the folder is gone, an error when it is unreachable.
            if (PackageExists(target.Path))
                throw;
            return null;
        }

        var bgls = ReadBgls(target.Path, files);
        var airplanes = ReadAirplanes(target.Path, files);

        return new PackageContent(
            target.Name,
            PathNormalizer.Normalize(target.Path),
            target.Source,
            marker,
            target.Manifest,
            files.Any(IsBgl),
            bgls.Unreadable,
            bgls.Airports,
            airplanes.IsAirTraffic,
            airplanes.Configs,
            airplanes.Folders,
            airplanes.EncryptedFolders,
            ThumbnailOf(target.Path, files, target.Source));
    }

    /// <summary>False (vanished) when the folder is gone but its parent is there; throws when the parent is gone too, because then the folder is unreachable, not deleted.</summary>
    private static bool PackageExists(string packagePath)
    {
        if (Directory.Exists(packagePath))
            return true;

        var parent = Path.GetDirectoryName(PathNormalizer.Normalize(packagePath));
        if (parent is null || !Directory.Exists(parent))
            throw new DirectoryNotFoundException($"The parent of '{packagePath}' does not exist.");
        return false;
    }

    private static (long Ticks, long Size)? Stat(string path)
    {
        try
        {
            var info = new FileInfo(path);
            var size = info.Length;
            return (info.LastWriteTimeUtc.Ticks, size);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static bool IsBgl(string file) => file.EndsWith(".bgl", StringComparison.OrdinalIgnoreCase);

    private (int Unreadable, List<AirportRecord> Airports) ReadBgls(string packagePath, List<string> files)
    {
        var airports = new List<AirportRecord>();
        var unreadable = 0;
        foreach (var file in files.Where(IsBgl))
        {
            BglScan scan;
            try
            {
                scan = BglContentReader.Read(Path.Combine(packagePath, file));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                unreadable++;
                continue;
            }

            if (!scan.Readable)
            {
                unreadable++;
                continue;
            }

            airports.AddRange(scan.Airports.Select(a => a with { Name = airportNames.Resolve(a.Name, a.Code) }));
        }

        return (unreadable, airports);
    }

    private static (bool IsAirTraffic, List<AircraftConfig> Configs, List<string> Folders, List<string> EncryptedFolders) ReadAirplanes(
        string packagePath, List<string> files)
    {
        var folders = new List<string>();
        var cfgFolders = new List<(string Folder, string File)>();
        foreach (var file in files.Where(f => f.StartsWith(AirplanesPrefix, StringComparison.OrdinalIgnoreCase)))
        {
            var parts = file[AirplanesPrefix.Length..].Split('\\');
            if (parts.Length < 2)
                continue;
            if (!folders.Contains(parts[0], StringComparer.OrdinalIgnoreCase))
                folders.Add(parts[0]);
            if (parts.Length == 2 && parts[1].Equals("aircraft.cfg", StringComparison.OrdinalIgnoreCase))
                cfgFolders.Add((parts[0], file));
        }

        var configs = new List<AircraftConfig>();
        var airTraffic = false;
        foreach (var (folder, file) in cfgFolders)
        {
            if (AircraftCfgReader.Read(Path.Combine(packagePath, file)) is not { } facts)
                continue;
            if (facts.IsAirTraffic)
            {
                airTraffic = true;
                configs.Clear();
                break;
            }

            configs.Add(new AircraftConfig(folder, facts.BaseContainer, facts.TypeDesignator));
        }

        var encrypted = files.Any(f => f.EndsWith(".fsarchive", StringComparison.OrdinalIgnoreCase))
            ? folders.Where(f => !cfgFolders.Any(c => c.Folder.Equals(f, StringComparison.OrdinalIgnoreCase))).ToList()
            : [];
        return (airTraffic, configs, folders, encrypted);
    }

    private static string? ThumbnailOf(string packagePath, List<string> files, PackageSource source)
    {
        var thumbnail = files.FirstOrDefault(f =>
        {
            var parts = f.Split('\\');
            return parts.Length == 3
                && parts[0].Equals("ContentInfo", StringComparison.OrdinalIgnoreCase)
                && parts[2].Equals("Thumbnail.jpg", StringComparison.OrdinalIgnoreCase);
        });
        // Most of the sim's own aircraft have only the picture of their paint, "texture" being the standard one (#71).
        if (thumbnail is null && source == PackageSource.SimManaged)
        {
            thumbnail = files.Where(f => f.StartsWith(AirplanesPrefix, StringComparison.OrdinalIgnoreCase)
                    && f.Split('\\') is [_, _, _, var folder, var file]
                    && folder.StartsWith("texture", StringComparison.OrdinalIgnoreCase)
                    && file.Equals("thumbnail.jpg", StringComparison.OrdinalIgnoreCase))
                .MinBy(f => f.Split('\\')[3].Length);
        }

        return thumbnail is null ? null : Path.Combine(PathNormalizer.Normalize(packagePath), thumbnail);
    }
}
