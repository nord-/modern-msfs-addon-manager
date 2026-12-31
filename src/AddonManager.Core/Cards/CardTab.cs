using AddonManager.Core.Content;

namespace AddonManager.Core.Cards;

public enum CardTab
{
    Airports,
    Landscapes,
    Aircraft,
    Other,
}

public static class CardTabs
{
    private static readonly CardTab[] Scenery = [CardTab.Airports, CardTab.Landscapes];
    private static readonly CardTab[] Aircraft = [CardTab.Aircraft, CardTab.Other];
    private static readonly CardTab[] Other = [CardTab.Other];

    /// <summary>The tabs of a section, in display order.</summary>
    public static IReadOnlyList<CardTab> Of(Category section) => section switch
    {
        Category.Scenery => Scenery,
        Category.Aircraft => Aircraft,
        _ => Other,
    };

    /// <summary>
    /// The tab of a card: computed from its section, whether it has an ICAO code and whether it has an aircraft, never stored (spec 4).
    /// </summary>
    public static CardTab For(Category section, bool hasCode, bool hasAircraft) => section switch
    {
        Category.Scenery => hasCode ? CardTab.Airports : CardTab.Landscapes,
        Category.Aircraft => hasAircraft ? CardTab.Aircraft : CardTab.Other,
        _ => CardTab.Other,
    };
}
