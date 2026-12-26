using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using static AddonManager.Core.Tests.Content.ContentBuilder;

namespace AddonManager.Core.Tests.Cards;

public sealed class CardRecordTests
{
    private static CardRecord NewCard() => new() { Id = 1, Created = World.Now, Section = Category.Scenery };

    [Fact]
    public void AddCode_keeps_codes_distinct_and_sorted_and_RemoveCode_only_removes()
    {
        var card = NewCard();
        card.AddCode(Code("EHRD"));
        card.AddCode(Code("EHAM"));
        card.AddCode(Code("eham"));
        Assert.Equal([Code("EHAM"), Code("EHRD")], card.Codes);

        card.RemoveCode(Code("EHRD"));
        card.RemoveCode(Code("ESSA"));

        Assert.Equal([Code("EHAM")], card.Codes);
    }

    [Fact]
    public void Clone_is_independent()
    {
        var card = NewCard();
        card.AddCode(Code("EHAM"));
        card.Name = "Mine";

        var copy = card.Clone();
        copy.AddCode(Code("EHRD"));
        copy.Name = "Other";

        Assert.Equal([Code("EHAM")], card.Codes);
        Assert.Equal("Mine", card.Name);
        Assert.Equal((card.Id, card.Created, card.Section), (copy.Id, copy.Created, copy.Section));
    }
}
