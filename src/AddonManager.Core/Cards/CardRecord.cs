using AddonManager.Core.Content;

namespace AddonManager.Core.Cards;

/// <summary>
/// A stored card (spec 6.5, 11): its place on the wall, the ICAO codes it covers and the user's name and image. The Packages on a
/// card are not listed here; each Package points at its card through <c>PackageState.CardId</c> (rules R1, R2).
/// </summary>
public sealed class CardRecord
{
    /// <summary>From <c>UserState.NextCardId</c>; never reused, so a smaller id is an older card.</summary>
    public required long Id { get; init; }

    public required DateTimeOffset Created { get; init; }

    public Category Section { get; set; }

    /// <summary>ICAO codes, used only while the card is in Scenery. Distinct, sorted by <c>Value</c> (ordinal).</summary>
    public List<AirportCode> Codes { get; set; } = [];

    /// <summary>The user's name; <c>null</c> lets the board compute one (rule R6).</summary>
    public string? Name { get; set; }

    /// <summary>The user's image; <c>null</c> lets the board take the first thumbnail (rule R6).</summary>
    public string? ImagePath { get; set; }

    /// <summary>Puts <paramref name="code"/> into <see cref="Codes"/> in order.</summary>
    public void AddCode(AirportCode code)
    {
        if (!Codes.Contains(code))
        {
            Codes.Add(code);
            Codes.Sort((a, b) => string.CompareOrdinal(a.Value, b.Value));
        }
    }

    public void RemoveCode(AirportCode code) => Codes.Remove(code);

    public CardRecord Clone() => new()
    {
        Id = Id,
        Created = Created,
        Section = Section,
        Codes = [.. Codes],
        Name = Name,
        ImagePath = ImagePath,
    };
}
