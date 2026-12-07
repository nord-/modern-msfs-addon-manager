using AddonManager.Core.Cards;

namespace AddonManager.App.ViewModels;

/// <summary>The fixed copy of the wall's cards (plan 5a, D12).</summary>
public static class CardText
{
    public static string PackageCount(int n) => n == 1 ? "1 package" : $"{n} packages";

    /// <summary>The page's summary line; the libraries are left out when none is registered for the section.</summary>
    public static string Summary(int addOns, int libraries, int on)
    {
        var cards = addOns == 1 ? "1 add-on" : $"{addOns} add-ons";
        var where = libraries == 0 ? "" : libraries == 1 ? " in 1 library" : $" in {libraries} libraries";
        return $"{cards}{where}, {on} on";
    }

    /// <summary>The version as the card shows it: trimmed, with one leading "v"; <c>null</c> when blank.</summary>
    public static string? Version(string? version)
    {
        var trimmed = version?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return null;
        return trimmed[0] is 'v' or 'V' ? trimmed : "v" + trimmed;
    }

    /// <summary>The warning, then ": " and the Package name, or the ICAO code for two GSX profiles.</summary>
    public static string Warning(CardWarning w) => w.Kind switch
    {
        WarningKind.DuplicatePackage => $"Duplicate Package: {w.Package.Value}",
        WarningKind.DuplicateCopy => $"Duplicate copy: {w.Package.Value}",
        WarningKind.LiveryWithoutAircraft => $"Livery without aircraft: {w.Package.Value}",
        WarningKind.NotFound => $"Not found: {w.Package.Value}",
        _ => $"Two GSX profiles: {w.Code?.Value ?? w.Package.Value}",
    };
}
