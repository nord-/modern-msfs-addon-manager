using System.Security.Cryptography;

namespace AddonManager.Infrastructure;

/// <summary>The app's own copies of the images the user chose for cards, so the original file can be moved or deleted.</summary>
public static class CardImages
{
    /// <summary>
    /// Copies <paramref name="source"/> into <paramref name="folder"/> and returns the copy's path. The name is the hash of the content, so the
    /// same image is kept once and a copy is never overwritten by another image.
    /// </summary>
    /// <remarks>shortcut: a copy no card uses any more is left in the folder, remove such copies when the folder's size is noticed.</remarks>
    public static string Keep(string folder, string source)
    {
        var content = File.ReadAllBytes(source);
        var target = Path.Combine(folder, Convert.ToHexString(SHA256.HashData(content)) + Path.GetExtension(source).ToLowerInvariant());
        if (File.Exists(target))
            return target;

        // Written beside it and renamed, so a copy that was cut short is never taken for the image.
        Directory.CreateDirectory(folder);
        var partial = target + ".tmp";
        File.WriteAllBytes(partial, content);
        File.Move(partial, target, overwrite: true);
        return target;
    }
}
