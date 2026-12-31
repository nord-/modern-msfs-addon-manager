using AddonManager.App.Session;
using AddonManager.Core.Cards;
using AddonManager.Core.Gsx;
using AddonManager.Core.Linking;
using AddonManager.Core.Packages;
using AddonManager.Infrastructure;

namespace AddonManager.App.Tests.Session;

/// <summary>GSX in the session: turning it off and on (#36).</summary>
public sealed class AppSessionGsxTests : SessionHarness
{
    private readonly ToggleSim sim = new();

    /// <summary>A started session with one Airport, EHAM, on the card of <c>eham-x</c>.</summary>
    private async Task<AppSession> EhamAsync(bool flakyStore = false, bool gateCache = false)
    {
        var lib = machine.AddLibrary();
        machine.AddPackage("eham-x");
        var reader = new AppSessionTests.AirportReader(machine.Paths.OfficialPath, ("eham-x", "EHAM", "Schiphol"));
        return await StartedAsync(NewSession(reader: reader, sim: sim, flakyStore: flakyStore, gateCache: gateCache), lib);
    }

    [Fact]
    public async Task Showing_gsx_cannot_be_changed_during_a_scan()
    {
        var session = await EhamAsync(gateCache: true);
        gatedCache!.Close();
        var scan = session.RescanAsync(true);
        await Until(() => gatedCache.Waiting > 0);

        Assert.Null(await Bounded(session.ShowGsxAsync(false)));

        Assert.True(session.State.ShowGsx);
        gatedCache.Open();
        await Bounded(scan);
    }

    [Fact]
    public async Task A_gsx_profile_turned_off_during_a_scan_stays_off_on_the_wall()
    {
        machine.WriteGsx("EHAM-Test.ini");
        var session = await EhamAsync(gateCache: true);
        gatedCache!.Close();
        var scan = session.RescanAsync(true);
        await Until(() => gatedCache.Waiting > 0);

        Assert.Null(await Bounded(session.SetGsxProfileAsync(Path.Combine(machine.Gsx, "EHAM-Test.ini"), false)));

        gatedCache.Open();
        await Bounded(scan);
        var profile = Assert.Single(session.Current.Board!.Cards.SelectMany(c => c.Packages), p => p.Kind == PackageKind.GsxProfile);
        Assert.False(profile.On);
    }

    [Fact]
    public async Task Turned_off_a_tag_of_a_profile_card_is_still_on_the_board_and_can_be_removed()
    {
        machine.WriteGsx("EHAM-Test.ini");
        var session = await EhamAsync();
        // Its Library goes, and the card is left with the profile alone.
        Assert.Null(await Bounded(session.RemoveLibraryAsync(session.State.Libraries[0].Path)));
        var profileCard = Assert.Single(session.Current.Board!.Cards);
        Assert.All(profileCard.Packages, p => Assert.Equal(PackageKind.GsxProfile, p.Kind));
        Assert.Null(await Bounded(session.AddTagAsync(CardRef.Of(profileCard), "night")));

        Assert.Null(await Bounded(session.ShowGsxAsync(false)));
        Assert.Equal([["night"]], session.Current.Board!.HiddenTags);

        Assert.Null(await Bounded(session.RemoveTagEverywhereAsync("night")));
        Assert.Empty(session.Current.Board!.HiddenTags);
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

    private string DroppedProfile(string name = "eham-new.ini")
    {
        var path = Path.Combine(machine.Root, name);
        File.WriteAllText(path, "[general]\ncreator = Me\n[gate 1]\nparkingsystem = Marshaller\n");
        return path;
    }

    [Fact]
    public async Task A_dropped_profile_is_copied_and_shows_on_its_card_at_once_and_a_later_one_replaces_it()
    {
        var session = await EhamAsync();
        machine.WriteGsx("eham-new.ini");

        Assert.Null(await Bounded(session.ImportGsxAsync([DroppedProfile()])));

        Assert.Equal(GsxMark.Installed, CardOf(session.Current, "eham-x").Gsx);
        Assert.Equal("Me", Assert.Single(CardOf(session.Current, "eham-x").GsxAirports[0].Profiles).Creator);
        Assert.Contains("creator = Me", File.ReadAllText(Path.Combine(machine.Gsx, "eham-new.ini")));
        Assert.True(File.Exists(DroppedProfile()));
    }

    [Fact]
    public async Task A_drop_is_refused_while_msfs_runs_with_gsx_off_and_without_a_gsx_folder_and_copies_nothing()
    {
        var session = await EhamAsync();
        var profile = DroppedProfile();

        sim.Running = true;
        Assert.Equal(SimRunningException.Text, await Bounded(session.ImportGsxAsync([profile])));
        Assert.Equal(GsxImporter.NotGsxText, await Bounded(session.ImportGsxAsync([machine.Community])));
        sim.Running = false;

        await Bounded(session.ShowGsxAsync(false));
        Assert.StartsWith("GSX is turned off.", await Bounded(session.ImportGsxAsync([profile])));
        await Bounded(session.ShowGsxAsync(true));
        Assert.Empty(machine.ListGsx());

        Directory.Delete(machine.Gsx);
        Assert.Contains("there is no GSX folder", await Bounded(session.ImportGsxAsync([profile])));
        Assert.False(Directory.Exists(machine.Gsx));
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

    [Fact]
    public async Task A_profile_turned_off_is_still_listed_but_not_counted_and_can_be_turned_on_again()
    {
        machine.WriteGsx("EHAM-Test.ini");
        var session = await EhamAsync();
        var ini = Path.Combine(machine.Gsx, "EHAM-Test.ini");
        var off = Path.Combine(machine.Gsx, "EHAM-Test.off");

        Assert.Null(await Bounded(session.SetGsxProfileAsync(ini, false)));

        var card = CardOf(session.Current, "eham-x");
        Assert.Equal((false, true), (File.Exists(ini), File.Exists(off)));
        Assert.Equal(GsxMark.Missing, card.Gsx);
        Assert.True(Assert.Single(card.GsxAirports[0].Profiles).Off);
        Assert.True(Assert.Single(session.Current.Board!.Rings).Dashed);

        sim.Running = true;
        Assert.Equal(SimRunningException.Text, await Bounded(session.SetGsxProfileAsync(off, true)));
        Assert.True(File.Exists(off));
        sim.Running = false;

        Assert.Null(await Bounded(session.SetGsxProfileAsync(off, true)));
        Assert.Equal(GsxMark.Installed, CardOf(session.Current, "eham-x").Gsx);
    }

    [Fact]
    public async Task A_switch_that_cannot_be_stored_leaves_the_file_as_it_was()
    {
        machine.WriteGsx("EHAM-Test.ini");
        var session = await EhamAsync(flakyStore: true);
        var ini = Path.Combine(machine.Gsx, "EHAM-Test.ini");
        var off = Path.Combine(machine.Gsx, "EHAM-Test.off");

        store!.FailBeginCall = store.BeginCalls + 1;
        Assert.NotNull(await Bounded(session.SetGsxProfileAsync(ini, false)));
        Assert.Equal((true, false), (File.Exists(ini), File.Exists(off)));

        // A profile that came in from outside makes the switch save, and the save fails after the rename.
        machine.WriteGsx("EHAM-Other.ini");
        store.ArmSaveFailure(new UserDataException("The disk said no.", machine.DatabaseFile));
        Assert.Equal("The disk said no.", await Bounded(session.SetGsxProfileAsync(ini, false)));
        Assert.Equal((true, false), (File.Exists(ini), File.Exists(off)));
    }

    [Fact]
    public async Task A_switch_never_overwrites_a_file_and_a_dropped_profile_replaces_one_that_is_off()
    {
        machine.WriteGsx("eham-new.ini");
        var session = await EhamAsync();
        var ini = Path.Combine(machine.Gsx, "eham-new.ini");
        var off = Path.Combine(machine.Gsx, "eham-new.off");
        File.WriteAllText(off, "kept");

        Assert.Contains("already in the GSX folder", await Bounded(session.SetGsxProfileAsync(ini, false)));
        Assert.Equal("kept", File.ReadAllText(off));
        Assert.True(File.Exists(ini));

        Assert.Null(await Bounded(session.ImportGsxAsync([DroppedProfile()])));
        Assert.False(File.Exists(off));
    }
}
