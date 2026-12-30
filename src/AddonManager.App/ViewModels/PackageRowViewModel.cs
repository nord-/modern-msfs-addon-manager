using AddonManager.Core.Cards;
using AddonManager.Core.Packages;

namespace AddonManager.App.ViewModels;

/// <summary>A built-in part of a card: its display name and "creator · version · built in", and its folder.</summary>
public sealed record BuiltInRow(string DisplayName, string Detail, string? FolderPath = null)
{
    public static BuiltInRow Of(BuiltInPart part)
        => new(part.DisplayName, CardText.Join(part.Creator, CardText.Version(part.Version), "built in"), part.Path);
}

/// <summary>
/// One row of the card dialog's "Packages" section: a Package, or one copy of a Package with several copies (<c>copy</c>).
/// </summary>
public sealed class PackageRowViewModel(CardPackage package, PackageCopy? copy)
{
    /// <summary>The same row as a new object, so its bindings are read again.</summary>
    public PackageRowViewModel Copy() => new(package, copy);

    private readonly bool inUse = copy is not null && PathNormalizer.AreEqual(copy.Path, package.Path);

    public PackageKey Key { get; } = new(package.Kind, package.Name);

    public string Title { get; } = package.Presence == Presence.NotFound ? $"{package.DisplayName} · Not found" : package.DisplayName;

    public string Detail { get; } = package.Presence == Presence.NotFound
        ? package.Path
        : copy is null
            ? CardText.Join(package.Creator, CardText.Version(package.Version))
            : CardText.Join(copy.Manifest.Creator, CardText.Version(copy.Manifest.PackageVersion));

    /// <summary>The folder the row links to (#72); null when it is not found, where <see cref="Detail"/> says where it was.</summary>
    public string? FolderPath { get; } = package.Presence == Presence.NotFound ? null : copy?.Path ?? package.Path;

    public bool InUse => inUse;

    /// <summary>The Package's own switch, on one row when it has several copies.</summary>
    public bool CanSwitch { get; } = package.CanSwitch && (copy is null || PathNormalizer.AreEqual(copy.Path, package.Path));

    public bool On { get; } = package.On;

    /// <summary>Another copy can take over only while the Package is on.</summary>
    public bool CanUse => copy is not null && !inUse && package.On;

    public string? CopyPath { get; } = copy?.Path;

    /// <summary>Split moves the whole Package, so only one of its rows offers it.</summary>
    public bool CanSplit => copy is null || inUse;

    public bool CanRemove { get; } = package.Removable;
}
