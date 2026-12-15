namespace AddonManager.Core.Content;

/// <summary>Reads a Package's content. Unreadable content gives an empty result; only cancellation and a Package that can't be accessed throw.</summary>
public interface IPackageContentReader
{
    /// <summary>The change marker, or null when <c>manifest.json</c> is gone. Throws <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/> when the Package can't be accessed.</summary>
    ChangeMarker? ReadMarker(string packagePath);

    /// <summary>The Package's content, or null when the folder vanished. Throws <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/> when the Package can't be accessed.</summary>
    PackageContent? Read(ScanTarget target, ChangeMarker marker);
}
