using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Flights;
using AddonManager.Core.Packages;
using static AddonManager.App.Tests.ViewModels.Boards;

namespace AddonManager.App.Tests.ViewModels;

/// <summary>Flights and the board facts a flight is checked against.</summary>
internal static class FlightBoards
{
    public static Flight Plan(string from = "ESSA", string to = "EKCH", string? type = null, string? name = "FBW A32NX",
        int? distance = 295, DateTimeOffset? made = null, string? briefing = "123456789")
        => new(
            new FlightAirport(Code(from), "ARLANDA", new GeoPoint(59, 17)),
            new FlightAirport(Code(to), "KASTRUP", new GeoPoint(55, 12)),
            distance, type, name, made, briefing);

    public static AirportFacts Facts(string code, long[]? addOns = null, bool on = false, long? card = null, bool marketplace = false,
        params CardPackage[] profiles)
        => new(Code(code), null, null,
            marketplace ? [new BuiltInPart(new PackageName("asobo-airport"), "Arlanda", Code(code))] : [],
            addOns ?? [], on, profiles, card);

    public static CardPackage Profile(string path, bool off = false)
        => new(PackageKind.GsxProfile, new PackageName(path), path, path, null, null, PackageSource.Library, Presence.Found, LockReason.None,
            null, [], [], !off, false, false) { Off = off };

    public static Board With(this Board board, params AirportFacts[] airports)
        => board with { Airports = airports.ToDictionary(a => a.Code) };
}
