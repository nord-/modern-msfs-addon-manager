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
    private static readonly CardTab[] Aircraft = [CardTab.Aircraft];
    private static readonly CardTab[] Other = [CardTab.Other];

    /// <summary>The tabs of a section, in display order.</summary>
    public static IReadOnlyList<CardTab> Of(Category section) => section switch
    {
        Category.Scenery => Scenery,
        Category.Aircraft => Aircraft,
        _ => Other,
    };

    /// <summary>The tab of a card: computed from its section and number of ICAO codes, never stored (spec 4).</summary>
    public static CardTab For(Category section, int codeCount) => section switch
    {
        Category.Scenery => codeCount > 0 ? CardTab.Airports : CardTab.Landscapes,
        Category.Aircraft => CardTab.Aircraft,
        _ => CardTab.Other,
    };
}
