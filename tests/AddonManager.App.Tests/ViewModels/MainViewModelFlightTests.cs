using System.Windows.Media;
using AddonManager.App.Session;
using AddonManager.App.ViewModels;
using AddonManager.Core.Cards;
using AddonManager.Core.Packages;
using AddonManager.Infrastructure;
using AddonManager.Sim2020;
using static AddonManager.App.Tests.ViewModels.Boards;
using static AddonManager.App.Tests.ViewModels.FlightBoards;

namespace AddonManager.App.Tests.ViewModels;

public sealed class MainViewModelFlightTests
{
    private readonly FakeSession session = new();
    private readonly List<string> asked = [];
    private readonly List<string> opened = [];
    private Action<string>? onOpen;
    private Task<SimBriefResult> answer = Task.FromResult(new SimBriefResult(Plan(), null));

    public MainViewModelFlightTests() => session.State.SimBriefName = "some-pilot";

    private MainViewModel Create(Board? board = null)
    {
        var vm = new MainViewModel(session, a => a(),
            new DialogServices((_, _, _) => Task.FromResult(true), _ => Task.FromResult<ImageSource?>(null), () => null, link =>
            {
                opened.Add(link);
                onOpen?.Invoke(link);
            }),
            name =>
            {
                asked.Add(name);
                return answer;
            });
        Show(Ready(board ?? Board()));
        return vm;
    }

    private void Show(SessionView view)
    {
        session.Current = view;
        session.Raise(view);
    }

    private void Answer(SimBriefResult result) => answer = Task.FromResult(result);

    /// <summary>ESSA's add-on on card 1 and its one profile, both off.</summary>
    private static Board AllOff() => Board(Card(1, "ESSA Arlanda", codes: ["ESSA"], image: @"C:\essa.png"))
        .With(Facts("ESSA", addOns: [1], card: 1, profiles: Profile(@"C:\GSX\essa.off", off: true)));

    private static readonly SimPaths Steam = new(null, @"C:\P", @"C:\P\Community", @"C:\P\Official\Steam");

    [Fact]
    public void Start_msfs_opens_the_start_link()
    {
        session.Paths = Steam;
        var vm = Create();

        vm.StartSimCommand.Execute(null);

        Assert.Equal([Steam.StartLink], opened);
        Assert.Empty(vm.BannerLines);
    }

    [Fact]
    public async Task Start_msfs_waits_for_a_change_under_way()
    {
        session.Paths = Steam;
        var change = new TaskCompletionSource();
        session.ChangesDone = change.Task;
        var vm = Create();

        var start = vm.StartSimCommand.ExecuteAsync(null);
        Assert.Empty(opened);

        change.SetResult();
        await start;
        Assert.Equal([Steam.StartLink], opened);
    }

    [Fact]
    public void Start_msfs_while_it_runs_says_so()
    {
        session.Paths = Steam;
        session.IsSimRunning = true;
        var vm = Create();

        vm.StartSimCommand.Execute(null);

        Assert.Empty(opened);
        Assert.Equal([MainViewModel.SimAlreadyRunsText], vm.BannerLines);
    }

    [Fact]
    public void A_start_that_fails_is_shown()
    {
        session.Paths = Steam;
        onOpen = _ => throw new InvalidOperationException("no Steam");
        var vm = Create();

        vm.StartSimCommand.Execute(null);

        Assert.Equal(["MSFS could not be started: no Steam"], vm.BannerLines);
    }

    [Fact]
    public async Task Without_a_name_nothing_is_asked()
    {
        session.State.SimBriefName = null;
        var vm = Create();

        await vm.GetFlightCommand.ExecuteAsync(null);

        Assert.Empty(asked);
        Assert.Equal([MainViewModel.NoSimBriefNameText], vm.BannerLines);
    }

    [Fact]
    public async Task A_flight_is_shown_and_replaces_the_last_one()
    {
        var vm = Create();

        await vm.GetFlightCommand.ExecuteAsync(null);
        Assert.Equal("ESSA → EKCH", vm.FlightPanel?.Route);

        Answer(new(Plan("LFPG", "EGLL"), null));
        await vm.GetFlightCommand.ExecuteAsync(null);

        Assert.Equal("LFPG → EGLL", vm.FlightPanel?.Route);
        Assert.Equal(["some-pilot", "some-pilot"], asked);
    }

    [Fact]
    public async Task A_failed_request_keeps_the_flight_and_the_next_attempt_clears_the_message()
    {
        var vm = Create();
        await vm.GetFlightCommand.ExecuteAsync(null);
        var panel = vm.FlightPanel;

        Answer(new(null, "SimBrief could not be reached."));
        await vm.GetFlightCommand.ExecuteAsync(null);
        Assert.Same(panel, vm.FlightPanel);
        Assert.Equal(["SimBrief could not be reached."], vm.BannerLines);

        Answer(new(Plan(), null));
        await vm.GetFlightCommand.ExecuteAsync(null);
        Assert.Empty(vm.BannerLines);
    }

    [Fact]
    public async Task A_new_board_updates_the_rows_without_a_new_request()
    {
        var vm = Create(AllOff());
        await vm.GetFlightCommand.ExecuteAsync(null);
        var panel = vm.FlightPanel!;
        Assert.Equal("Off", panel.Rows[0].Status);

        Show(Ready(Board().With(Facts("ESSA", addOns: [1], on: true))));

        Assert.Same(panel, vm.FlightPanel);
        Assert.Equal("On", panel.Rows[0].Status);
        Assert.Single(asked);
    }

    [Fact]
    public async Task An_answer_during_a_scan_is_kept()
    {
        var pending = new TaskCompletionSource<SimBriefResult>();
        answer = pending.Task;
        var vm = Create(AllOff());
        var request = vm.GetFlightCommand.ExecuteAsync(null);
        Assert.False(vm.GetFlightCommand.CanExecute(null));

        Show(new(SessionPhase.Scanning, session.Current.Board, null, null));
        pending.SetResult(new(Plan(), null));
        await request;
        Show(Ready(Board().With(Facts("ESSA", addOns: [1], on: true))));

        Assert.Equal("On", vm.FlightPanel!.Rows[0].Status);
    }

    [Fact]
    public async Task Turning_on_sends_the_cards_and_then_the_profiles()
    {
        var vm = Create(AllOff());
        await vm.GetFlightCommand.ExecuteAsync(null);

        await vm.TurnOnFlightCommand.ExecuteAsync(null);

        Assert.Equal([new CardRef(1)], Assert.Single(session.TurnedOn));
        Assert.Equal([(@"C:\GSX\essa.off", true)], session.ProfilesSet);
    }

    [Fact]
    public async Task The_first_refusal_stops_and_is_shown()
    {
        session.TurnOnMessage = "MSFS is running.";
        var vm = Create(AllOff());
        await vm.GetFlightCommand.ExecuteAsync(null);

        await vm.TurnOnFlightCommand.ExecuteAsync(null);

        Assert.Empty(session.ProfilesSet);
        Assert.Equal(["MSFS is running."], vm.BannerLines);
    }

    [Fact]
    public async Task Without_cards_only_the_profiles_are_sent()
    {
        var vm = Create(Board().With(Facts("ESSA", profiles: Profile(@"C:\GSX\essa.off", off: true))));
        await vm.GetFlightCommand.ExecuteAsync(null);

        await vm.TurnOnFlightCommand.ExecuteAsync(null);

        Assert.Empty(session.TurnedOn);
        Assert.Single(session.ProfilesSet);
    }

    [Fact]
    public async Task Close_removes_the_flight()
    {
        var vm = Create();
        await vm.GetFlightCommand.ExecuteAsync(null);

        vm.CloseFlightCommand.Execute(null);

        Assert.Null(vm.FlightPanel);
    }

    [Theory]
    //          ring   ring's card  card   opens card  opens airport
    [InlineData(true,  true,        true,  true,       false)]
    [InlineData(true,  false,       false, false,      true)]
    [InlineData(false, false,       true,  true,       false)]
    [InlineData(false, false,       false, false,      false)]
    public async Task A_row_opens_what_the_ring_opens(bool ring, bool ringCard, bool card, bool opensCard, bool opensAirport)
    {
        var board = Board(Card(1, "ESSA Arlanda", codes: ["ESSA"]));
        if (card)
            board = board.With(Facts("ESSA", addOns: [1], card: 1));
        if (ring)
            board = board with { Rings = [Ring("ESSA", cardId: ringCard ? 1 : null)] };
        var vm = Create(board);
        await vm.GetFlightCommand.ExecuteAsync(null);

        vm.OpenFlightRowCommand.Execute(vm.FlightPanel!.Rows[0]);

        Assert.Equal((opensCard, opensAirport), (vm.CardDialog is not null, vm.AirportDialog is not null));
    }

    [Fact]
    public async Task The_aircraft_row_opens_its_card_and_nothing_opens_over_a_dialog()
    {
        var jet = Card(2, "Jet") with
        {
            Packages = [Package("jet") with { Aircraft = new(Core.Content.AircraftPlaceKind.Container, "jet"), TypeDesignators = ["A20N"] }],
        };
        Answer(new(Plan(type: "A20N"), null));
        var vm = Create(Board(jet) with { Rings = [Ring("ESSA")] });
        await vm.GetFlightCommand.ExecuteAsync(null);

        vm.OpenFlightRowCommand.Execute(vm.FlightPanel!.Rows[^1]);
        var dialog = vm.CardDialog;
        Assert.NotNull(dialog);

        vm.OpenFlightRowCommand.Execute(vm.FlightPanel.Rows[0]);
        Assert.Same(dialog, vm.CardDialog);
        Assert.Null(vm.AirportDialog);
    }

    [Fact]
    public async Task The_aircraft_row_of_a_built_in_aircraft_opens_the_read_only_dialog()
    {
        var part = new BuiltInPart(new PackageName("asobo-a20n"), "Neo", null);
        var card = Card(-1, "Neo", Core.Content.Category.Aircraft, CardTab.Aircraft, packages: [], builtIns: [part]);
        Answer(new(Plan(type: "A20N"), null));
        var vm = Create(Board(card) with { BuiltInAircraft = [new BuiltInAircraft(part, ["A20N"])] });
        await vm.GetFlightCommand.ExecuteAsync(null);

        vm.OpenFlightRowCommand.Execute(vm.FlightPanel!.Rows[^1]);

        Assert.Null(vm.CardDialog);
        Assert.Equal("Neo", vm.AirportDialog?.Name);
    }

    [Fact]
    public async Task A_link_opens_in_the_browser()
    {
        var vm = Create();
        await vm.GetFlightCommand.ExecuteAsync(null);

        vm.OpenFlightLinkCommand.Execute(vm.FlightPanel!.BriefingLink);

        Assert.Equal(["https://dispatch.simbrief.com/briefing/123456789"], opened);
    }
}
