using AddonManager.App.Session;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;

namespace AddonManager.App.ViewModels;

/// <summary>Another card the dialog can switch to.</summary>
public sealed record OtherCard(string Name, CardRef Ref);

/// <summary>
/// One GSX profile row of the card dialog (spec 6). <c>Key</c> is set only for the card's own profile Packages; <c>OnCard</c> names the card
/// an active profile sits on when it is not this card.
/// </summary>
public sealed record GsxProfileRow(string Name, PackageKey? Key, bool Dimmed, string? Label, OtherCard? OnCard, bool CanRemove, string? Creator = null)
    : IRemovableRow
{
    /// <summary>"by {creator}", or <c>null</c> when the creator is unknown.</summary>
    public string? By => string.IsNullOrWhiteSpace(Creator) ? null : $"by {Creator.Trim()}";
}

/// <summary>The line for an ICAO code with no active profile.</summary>
public sealed record GsxNoProfileRow(AirportCode Code)
{
    public string Text => $"No GSX profile for {Code.Value}.";
}

/// <summary>
/// The GSX section of the card dialog (spec 6). <c>Rows</c> holds <see cref="GsxProfileRow"/> and <see cref="GsxNoProfileRow"/>; <c>SearchLink</c>
/// and <c>SearchTip</c> are the one search button for the card's first code, or <c>null</c> when it has no code.
/// </summary>
public sealed record GsxSectionViewModel(IReadOnlyList<object> Rows, string? SearchLink, string? SearchTip)
{
    private const string NotFoundLabel = "Not found";

    public bool IsVisible => SearchLink is not null || Rows.Count > 0;

    public static GsxSectionViewModel Build(Card card, Board board)
    {
        var self = CardRef.Of(card);
        var profiles = card.Packages.Where(p => p.Kind == PackageKind.GsxProfile).ToList();
        var rows = new List<object>();

        foreach (var code in card.Codes)
        {
            var gsx = card.GsxAirports.FirstOrDefault(a => a.Code == code);
            var group = profiles.Where(p => p.Codes.Contains(code)).Select(OwnRow).ToList();

            foreach (var name in gsx?.Profiles.Select(p => p.Name) ?? [])
            {
                if (board.CardOf(new PackageKey(PackageKind.GsxProfile, name)) is { } other && CardRef.Of(other) != self)
                {
                    var package = other.Packages.First(p => p.Kind == PackageKind.GsxProfile && p.Name == name);
                    group.Add(new GsxProfileRow(package.DisplayName, null, false, null, new OtherCard(other.Name, CardRef.Of(other)), false, package.Creator));
                }
            }

            if (gsx is { Profiles.Count: 0 })
                rows.Add(new GsxNoProfileRow(code));
            rows.AddRange(group);
        }

        // Profiles of codes the card lacks come last.
        rows.AddRange(profiles.Where(p => !p.Codes.Any(card.Codes.Contains)).Select(OwnRow));

        var searchCode = card.Codes.Count > 0 ? card.Codes[0] : (AirportCode?)null;
        return new GsxSectionViewModel(
            rows,
            searchCode is { } first ? GsxStatus.SearchLink(first) : null,
            searchCode is { } tipCode ? $"Find GSX profiles for {tipCode.Value} on flightsim.to" : null);
    }

    /// <summary>A profile Package of the card. Not seen: dimmed; only Not found is labelled and keeps its Remove button.</summary>
    private static GsxProfileRow OwnRow(CardPackage profile)
    {
        var notFound = profile.Presence == Presence.NotFound;
        return new GsxProfileRow(
            profile.DisplayName,
            new PackageKey(profile.Kind, profile.Name),
            profile.Presence != Presence.Found,
            notFound ? NotFoundLabel : null,
            null,
            notFound && profile.Removable,
            profile.Creator);
    }
}
