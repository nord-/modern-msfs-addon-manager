using AddonManager.Core.Community;
using AddonManager.Core.Content;
using static AddonManager.Core.Tests.Content.ContentBuilder;

namespace AddonManager.Core.Tests.Cards;

public class BoardInputTests
{
    private readonly World world = new();

    public BoardInputTests()
    {
        world.Library(@"C:\Lib");
        world.AddOn("a", "EHAM");
        world.AddOn("b", "EHRD");
        world.Group(Category.Scenery, "a");
    }

    [Fact]
    public void The_analysis_is_reused_for_the_same_contents_and_card_links()
    {
        var input = world.Input();
        var first = input.Reanalyze(world.State);

        var again = first.Reanalyze(world.State, first);
        world.State.Cards[0].Name = "Home";
        var renamed = first.Reanalyze(world.State, again);
        var linked = (first with { Community = [] }).Reanalyze(world.State, renamed);

        Assert.Same(first.Analysis, again.Analysis);
        Assert.Same(first.Analysis, renamed.Analysis);
        Assert.Same(first.Analysis, linked.Analysis);
        Assert.Same(first.OwnLinks, linked.OwnLinks);
    }

    [Fact]
    public void A_changed_code_on_a_card_analyses_again()
    {
        var input = world.Input();
        var first = input.Reanalyze(world.State);
        world.State.Cards[0].Codes.Add(Code("EHGG"));

        var second = input.Reanalyze(world.State, first);

        Assert.NotSame(first.Analysis, second.Analysis);
        Assert.Contains(second.Analysis.AirportLinks, l => l.Code == Code("EHGG"));
        // The Packages' own links do not come from the cards.
        Assert.Same(first.OwnLinks, second.OwnLinks);
    }

    [Fact]
    public void A_removed_package_analyses_again()
    {
        var input = world.Input();
        var first = input.Reanalyze(world.State);

        var second = (input with { Contents = [.. input.Contents.Where(c => c.Name.Value != "b")] }).Reanalyze(world.State, first);

        Assert.NotSame(first.Analysis, second.Analysis);
        Assert.DoesNotContain(second.Analysis.AirportLinks, l => l.Code == Code("EHRD"));
        Assert.DoesNotContain(second.OwnLinks, l => l.Code == Code("EHRD"));
    }
}
