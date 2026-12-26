using AddonManager.App.Session;
using AddonManager.App.Tests.ViewModels;

namespace AddonManager.App.Tests.Session;

public sealed class CardRefTests
{
    [Fact]
    public void A_stored_card_is_found_by_its_id()
    {
        var stored = Boards.Card(7, "a");
        var reference = CardRef.Of(stored);

        Assert.Equal(new CardRef(7), reference);
        Assert.Same(stored, reference.In(Boards.Board(Boards.Card(8, "b"), stored)));
        Assert.Null(reference.In(Boards.Board(Boards.Card(8, "b"))));
    }
}
