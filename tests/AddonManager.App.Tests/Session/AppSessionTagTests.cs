using AddonManager.App.Session;

namespace AddonManager.App.Tests.Session;

/// <summary>Removing a tag from every card (#69).</summary>
public sealed class AppSessionTagTests : SessionHarness
{
    [Fact]
    public async Task A_tag_is_removed_from_every_card_also_while_msfs_runs_and_stays_away()
    {
        var sim = new ToggleSim();
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        machine.AddPackage("b");
        var session = await StartedAsync(NewSession(sim: sim), lib);
        foreach (var name in new[] { "a", "b" })
            await Bounded(session.AddTagAsync(CardRef.Of(CardOf(session.Current, name)), "favourite"));
        sim.Running = true;

        Assert.Null(await Bounded(session.RemoveTagEverywhereAsync("Favourite")));

        Assert.DoesNotContain("favourite", session.Current.Board!.Cards.SelectMany(c => c.Tags));
        Assert.All(Reload().Cards, c => Assert.Empty(c.AddedTags));
    }
}
