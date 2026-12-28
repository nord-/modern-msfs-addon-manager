using System.Collections.Concurrent;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AddonManager.Core.Packages;

namespace AddonManager.App.Thumbnails;

/// <summary>
/// Loads card thumbnails on a background thread, decoded to card width and frozen so the UI thread can use them. Loaded images are
/// kept by normalised path; a failure (missing, locked or undecodable file) is not kept, so the thumbnail is tried again on the next board.
/// A kept image is checked against the disk on every load, off the UI thread, and forgotten when its file is gone.
/// </summary>
public sealed class ThumbnailCache
{
    private const int DecodeWidth = 320;

    private readonly ConcurrentDictionary<string, (ImageSource Image, (DateTime, long) Stamp)> loaded = new(StringComparer.OrdinalIgnoreCase);

    public Task<ImageSource?> LoadAsync(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return Task.FromResult<ImageSource?>(null);

        var key = PathNormalizer.Normalize(path);
        return Task.Run(() =>
        {
            // Checked here, never on the UI thread: a sleeping network share can block the file system for seconds.
            var stamp = Stamp(path);
            if (loaded.TryGetValue(key, out var cached) && cached.Stamp == stamp)
                return cached.Image;
            if (stamp is null || Read(path) is not { } image)
            {
                loaded.TryRemove(key, out _);
                return null;
            }

            // Two loads of one path that overlap end on the same instance.
            return loaded.AddOrUpdate(key, (image, stamp.Value), (_, old) => old.Stamp == stamp ? old : (image, stamp.Value)).Image;
        });
    }

    /// <summary>When the file was written and how big it is; <c>null</c> when it cannot be seen.</summary>
    private static (DateTime, long)? Stamp(string path)
    {
        try
        {
            var file = new FileInfo(path);
            return file.Exists ? (file.LastWriteTimeUtc, file.Length) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static ImageSource? Read(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var image = new BitmapImage();
            image.BeginInit();
            image.DecodePixelWidth = DecodeWidth;
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception)
        {
            // Missing, locked or not an image: the card shows its placeholder and the next board tries again.
            return null;
        }
    }
}
