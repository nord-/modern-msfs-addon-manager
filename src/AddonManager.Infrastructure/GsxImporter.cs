using System.IO.Compression;
using AddonManager.Core.Gsx;

namespace AddonManager.Infrastructure;

/// <summary>A file to put in the GSX folder.</summary>
public sealed record GsxFile(string Name, byte[] Content);

/// <param name="Files">What to copy; empty when the drop is refused.</param>
/// <param name="Message">Why the drop is refused, or which dropped files are left out; else null.</param>
public sealed record GsxDrop(IReadOnlyList<GsxFile> Files, string? Message);

/// <summary>
/// The app's one writer to the GSX folder: copies dropped GSX profiles there (#49) and turns one off and on (#53). A profile is its <c>.ini</c> and the <c>.py</c> files beside
/// it, loose or in a zip. Everything is read and checked before anything is written.
/// </summary>
public static class GsxImporter
{
    public const string NotGsxText =
        "This is not a GSX profile. To add an add-on, put its folder in one of your Libraries and press F5, or add its folder as a Library in Settings.";

    // The largest real profile seen is under 1 MB. A zip comes from the internet, so it does not decide how much is unpacked.
    private const int MaxBytes = 20 * 1024 * 1024;
    private const int MaxTotalBytes = 100 * 1024 * 1024;
    private const int MaxFiles = 200;

    /// <summary>What one drop may unpack, over all its files.</summary>
    private sealed class Budget
    {
        public long Bytes;
        public int Files;
    }

    private sealed record Source(string Folder, string Name, Func<Stream> Open);

    /// <summary>Picks the GSX files among dropped files and zips. Never throws for a file that cannot be read; that is a message.</summary>
    public static GsxDrop Read(IReadOnlyList<string> dropped)
    {
        try
        {
            var budget = new Budget();
            var files = new List<GsxFile>();
            var left = new List<string>();
            var zips = dropped.Where(p => HasExtension(p, ".zip")).ToList();
            var loose = dropped.Except(zips).ToList();

            // The dropped files belong together, whichever folders they come from.
            files.AddRange(Pick(loose.Where(p => !Directory.Exists(p)).Select(p => new Source("", Path.GetFileName(p), () => File.OpenRead(p))), budget));
            foreach (var zip in zips)
            {
                using var archive = ZipFile.OpenRead(zip);
                var picked = Pick(archive.Entries.Select(e => new Source(e.FullName[..^e.Name.Length], e.Name, e.Open)), budget);
                files.AddRange(picked);
                if (picked.Count == 0)
                    left.Add(Path.GetFileName(zip));
            }

            if (files.Count == 0)
                return Refused(NotGsxText);
            if (files.GroupBy(f => f.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } same)
                return Refused($"There is more than one {same.Key}. Drop only the one you want; from a zip, unpack it first.");
            if (files.FirstOrDefault(f => GsxFileName.TryParse(f.Name, out var code) && code == default) is { } nameless)
                return Refused($"{nameless.Name} was not added: a GSX profile's name must start with the airport's ICAO code, as in essa-name.ini.");

            left.AddRange(loose.Select(p => Path.GetFileName(p)).Except(files.Select(f => f.Name), StringComparer.OrdinalIgnoreCase));
            return new GsxDrop(files, left.Count == 0 ? null : $"Not part of a GSX profile, so not added: {string.Join(", ", left)}.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException)
        {
            return Refused($"The file can't be read: {e.Message}");
        }
    }

    /// <summary>Writes the files to the GSX folder, over any of the same name (Rickard, 2026-12-28). Throws the I/O error of the first that fails.</summary>
    public static void Write(string folder, IReadOnlyList<GsxFile> files)
    {
        var staged = new List<(string Temp, string Target)>();
        try
        {
            // All written beside their targets before the first is moved, so a full disk leaves the old profile whole.
            foreach (var file in files)
            {
                var target = Path.Combine(folder, file.Name);
                // A name of its own, so no other drop and no file that is already there is touched.
                var temp = $"{target}.{Guid.NewGuid():N}.tmp";
                using var to = new FileStream(temp, FileMode.CreateNew);
                staged.Add((temp, target));
                to.Write(file.Content);
            }

            foreach (var (temp, target) in staged)
                File.Move(temp, target, overwrite: true);

            // A new profile replaces one that was turned off, so it is not listed twice. Last, so a file that cannot be deleted leaves no half profile.
            foreach (var (_, target) in staged.Where(s => HasExtension(s.Target, ".ini")))
                File.Delete(Path.ChangeExtension(target, GsxFileName.OffExtension));
        }
        finally
        {
            foreach (var (temp, _) in staged)
                File.Delete(temp);
        }
    }

    /// <summary>
    /// Turns the profile at <paramref name="path"/> on (<c>.ini</c>) or off (<c>.off</c>) by renaming it (#53). Never overwrites: returns why
    /// the file was not renamed, or <c>null</c>.
    /// </summary>
    public static string? SetOn(string path, bool on)
    {
        var target = PathWhen(path, on);
        var name = Path.GetFileName(path);
        try
        {
            if (File.Exists(target))
                return $"{name} was not changed: {Path.GetFileName(target)} is already in the GSX folder.";
            File.Move(path, target);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"{name} was not changed: {e.Message}";
        }
    }

    /// <summary>The path of the profile at <paramref name="path"/> when it is on or off.</summary>
    public static string PathWhen(string path, bool on) => Path.ChangeExtension(path, on ? ".ini" : GsxFileName.OffExtension);

    /// <summary>The profiles among some files and the scripts beside them; a scenery zip can hold hundreds of other files.</summary>
    private static List<GsxFile> Pick(IEnumerable<Source> sources, Budget budget)
    {
        // A name with a character Windows does not allow could name something else than a file in the folder.
        var candidates = sources.Where(s => s.Name.Length > 0 && s.Name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0).ToLookup(s => Path.GetExtension(s.Name).ToLowerInvariant());
        var profiles = candidates[".ini"]
            .Select(s => (s.Folder, File: Load(s, budget)))
            .Where(s => GsxProfileText.IsProfile(GsxFolderReader.Decode(s.File.Content)))
            .ToList();
        var folders = profiles.Select(p => p.Folder).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. profiles.Select(p => p.File), .. candidates[".py"].Where(s => folders.Contains(s.Folder)).Select(s => Load(s, budget))];
    }

    private static GsxFile Load(Source source, Budget budget)
    {
        if (++budget.Files > MaxFiles)
            throw new InvalidDataException("There are too many files for a GSX profile.");
        using var from = source.Open();
        using var to = new MemoryStream();
        var buffer = new byte[81920];
        for (int read; (read = from.Read(buffer)) > 0;)
        {
            to.Write(buffer, 0, read);
            budget.Bytes += read;
            if (to.Length > MaxBytes || budget.Bytes > MaxTotalBytes)
                throw new InvalidDataException($"{source.Name} is too big for a GSX profile.");
        }

        return new GsxFile(source.Name, to.ToArray());
    }

    private static bool HasExtension(string path, string extension) => Path.GetExtension(path).Equals(extension, StringComparison.OrdinalIgnoreCase);

    private static GsxDrop Refused(string message) => new([], message);
}
