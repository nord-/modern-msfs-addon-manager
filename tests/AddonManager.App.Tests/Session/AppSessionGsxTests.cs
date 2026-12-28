using AddonManager.App.Session;
using AddonManager.Core.Cards;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;
using AddonManager.Infrastructure;

namespace AddonManager.App.Tests.Session;

/// <summary>GSX in the session: turning it off and on (#36).</summary>
public sealed class AppSessionGsxTests : SessionHarness
{
    private readonly ToggleSim sim = new();

    /// <summary>A started session with one Airport, EHAM, on the card of <c>eham-x</c>.</summary>
    private async Task<AppSession> EhamAsync(bool flakyStore = false)
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("eham-x");
        var reader = new AppSessionTests.AirportReader(machine.Paths.OfficialPath, ("eham-x", "EHAM", "Schiphol"));
        return await StartedAsync(NewSession(reader: reader, sim: sim, flakyStore: flakyStore), lib);
    }

    [Fact]
    public async Task Turned_off_nothing_about_gsx_is_on_the_board_and_turned_on_again_it_is_back()
    {
        machine.WriteGsx("EHAM-Test.ini");
        var session = await EhamAsync();
        Assert.Equal(GsxMark.Installed, CardOf(session.Current, "eham-x").Gsx);
        // Allowed while MSFS runs: nothing on disk changes.
        sim.Running = true;
        var before = Views().Count;

        Assert.Null(await Bounded(session.ShowGsxAsync(false)));

        var off = CardOf(session.Current, "eham-x");
        Assert.False(session.Current.Board!.ShowsGsx);
        Assert.Equal((GsxMark.None, 0, 1), (off.Gsx, off.GsxAirports.Count, off.Packages.Count));
        Assert.False(Reload().ShowGsx);
        Assert.Single(Reload().Profiles);
        Assert.All(Views().Skip(before), v => Assert.Equal(SessionPhase.Ready, v.Phase));

        // A scan leaves it off.
        await Bounded(session.RescanAsync(true));
        Assert.Equal(GsxMark.None, CardOf(session.Current, "eham-x").Gsx);

        Assert.Null(await Bounded(session.ShowGsxAsync(true)));
        Assert.Equal(GsxMark.Installed, CardOf(session.Current, "eham-x").Gsx);
    }

    [Fact]
    public async Task Turned_off_a_missing_profile_dashes_no_ring()
    {
        var session = await EhamAsync();
        Assert.True(Assert.Single(session.Current.Board!.Rings).Dashed);

        await Bounded(session.ShowGsxAsync(false));

        Assert.False(Assert.Single(session.Current.Board!.Rings).Dashed);
    }

    [Fact]
    public async Task A_failed_save_leaves_gsx_as_it_was()
    {
        var session = await EhamAsync(flakyStore: true);
        store!.ArmSaveFailure(new UserDataException("The disk said no.", machine.DatabaseFile));

        Assert.Equal("The disk said no.", await Bounded(session.ShowGsxAsync(false)));

        Assert.True(session.State.ShowGsx);
        Assert.Equal(GsxMark.Missing, CardOf(session.Current, "eham-x").Gsx);
    }
}
