using AddonManager.App.Session;
using AddonManager.Core.Linking;
using AddonManager.Infrastructure;

namespace AddonManager.App.Tests.Session;

/// <summary>What the SimBrief flight needs of the session (#45): the saved name, and turning on several cards.</summary>
public sealed class AppSessionFlightTests : SessionHarness
{
    private readonly ToggleSim sim = new();

    /// <summary>A started session with the add-ons <c>a</c> and <c>b</c>, both off.</summary>
    private async Task<AppSession> TwoAsync(bool flakyStore = false)
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("a");
        machine.AddPackage("b");
        return await StartedAsync(NewSession(sim: sim, flakyStore: flakyStore), lib);
    }

    private static CardRef Ref(AppSession session, string package) => CardRef.Of(CardOf(session.Current, package));

    /// <summary>The names of the links in Community.</summary>
    private IEnumerable<string> Linked() => machine.ListCommunity().Select(line => line.Split(" -> ")[0]).Order();

    [Fact]
    public async Task The_simbrief_name_is_trimmed_saved_and_removed_also_while_msfs_runs()
    {
        var session = await TwoAsync();
        sim.Running = true;

        Assert.Null(await Bounded(session.SetSimBriefNameAsync(" some-pilot ")));
        Assert.Equal("some-pilot", session.State.SimBriefName);
        Assert.Equal("some-pilot", Reload().SimBriefName);

        Assert.Null(await Bounded(session.SetSimBriefNameAsync("  ")));
        Assert.Null(Reload().SimBriefName);
    }

    [Fact]
    public async Task A_failed_save_keeps_the_old_name()
    {
        var session = await TwoAsync(flakyStore: true);
        await Bounded(session.SetSimBriefNameAsync("some-pilot"));
        store!.ArmSaveFailure(new UserDataException("The disk said no.", "userdata.db"));

        Assert.Equal("The disk said no.", await Bounded(session.SetSimBriefNameAsync("other-pilot")));

        Assert.Equal("some-pilot", session.State.SimBriefName);
    }

    [Fact]
    public async Task Several_cards_are_turned_on_in_one_change()
    {
        var session = await TwoAsync();
        var before = Views().Count;

        Assert.Null(await Bounded(session.TurnOnCardsAsync([Ref(session, "a"), Ref(session, "b")])));

        Assert.Equal(["a", "b"], Linked());
        Assert.Single(Views().Skip(before));
    }

    [Fact]
    public async Task A_card_that_is_partly_on_is_turned_on_and_nothing_is_turned_off()
    {
        var session = await TwoAsync();
        await Bounded(session.TurnOnCardsAsync([Ref(session, "a")]));
        Assert.Null(await Bounded(session.MergeAsync(Ref(session, "b"), Ref(session, "a"))));

        Assert.Null(await Bounded(session.TurnOnCardsAsync([Ref(session, "a")])));

        Assert.Equal(["a", "b"], Linked());
    }

    [Fact]
    public async Task A_card_that_is_gone_is_skipped()
    {
        var session = await TwoAsync();

        Assert.Null(await Bounded(session.TurnOnCardsAsync([new CardRef(999), Ref(session, "a")])));

        Assert.Equal(["a"], Linked());
    }

    [Fact]
    public async Task Turning_on_is_refused_while_msfs_runs()
    {
        var session = await TwoAsync();
        sim.Running = true;

        Assert.Equal(SimRunningException.Text, await Bounded(session.TurnOnCardsAsync([Ref(session, "a")])));

        Assert.Empty(machine.ListCommunity());
    }
}
