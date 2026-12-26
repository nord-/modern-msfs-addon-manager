using AddonManager.Core.Cards;

namespace AddonManager.App.Session;

/// <summary>Names a card across the boards a card change publishes, by its id.</summary>
public sealed record CardRef(long Id)
{
    public static CardRef Of(Card card) => new(card.Id);

    /// <summary>The card on <paramref name="board"/> this reference names, or <c>null</c> when the card is gone.</summary>
    public Card? In(Board board) => board.Find(Id);
}
