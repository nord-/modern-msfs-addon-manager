using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;

namespace AddonManager.Core.Tests.Cards;

/// <summary>Builders for <see cref="Card"/> and <see cref="CardPackage"/> records, for tests that need no scan.</summary>
public static class CardRecords
{
    /// <summary>A found, switchable Package that is on.</summary>
    public static CardPackage Package(string name) => new(
        PackageKind.Folder, new PackageName(name), name, @"C:\Lib\" + name, null, null, PackageSource.Library, Presence.Found, LockReason.None,
        null, AircraftRole.None, [], [], [], true, true, null, [], false);

    /// <summary>A card of the given Packages.</summary>
    public static Card Card(params CardPackage[] packages) => new(
        1, null, Category.Scenery, CardTab.Airports, "Card", null, [], [], null, packages, [], [], CardState.On, false, [], []);
}
