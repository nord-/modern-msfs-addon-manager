using AddonManager.Core.Content;
using AddonManager.Infrastructure;

namespace AddonManager.App.Tests.Session;

/// <summary>Saving the filters of a menu section (#66).</summary>
public sealed class AppSessionFilterTests : SessionHarness
{
    [Fact]
    public async Task Filters_are_saved_per_section_without_a_new_board()
    {
        var session = await StartedAsync(NewSession(), machine.AddLibrary());
        var before = Views().Count;

        Assert.Null(await Bounded(session.SetFiltersAsync(Category.Scenery, ["sweden"])));
        Assert.Null(await Bounded(session.SetFiltersAsync(Category.Aircraft, ["jet", "a320"])));

        var saved = Reload().Filters;
        Assert.Equal(["sweden"], saved[Category.Scenery]);
        Assert.Equal(["jet", "a320"], saved[Category.Aircraft]);
        Assert.Equal(before, Views().Count);
    }

    [Fact]
    public async Task Showing_built_in_airports_is_saved_without_a_new_board()
    {
        var session = await StartedAsync(NewSession(), machine.AddLibrary());
        var before = Views().Count;
        Assert.False(Reload().ShowBuiltInAirports);

        Assert.Null(await Bounded(session.ShowBuiltInAirportsAsync(true)));

        Assert.True(Reload().ShowBuiltInAirports);
        Assert.Equal(before, Views().Count);
    }

    [Fact]
    public async Task A_failed_save_keeps_the_old_filters()
    {
        var session = await StartedAsync(NewSession(flakyStore: true), machine.AddLibrary());
        await Bounded(session.SetFiltersAsync(Category.Scenery, ["sweden"]));
        store!.ArmSaveFailure(new UserDataException("The disk said no.", "userdata.db"));

        Assert.Equal("The disk said no.", await Bounded(session.SetFiltersAsync(Category.Scenery, [])));

        Assert.Equal(["sweden"], session.State.Filters[Category.Scenery]);
    }
}
