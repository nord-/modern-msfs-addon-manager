using System.Windows.Media;
using AddonManager.App.Session;
using AddonManager.App.ViewModels;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Linking;
using static AddonManager.App.Tests.ViewModels.Boards;

namespace AddonManager.App.Tests.ViewModels;

/// <summary>"Enable all" and "Disable all" for the cards the wall shows (#67).</summary>
public sealed class MainViewModelSwitchAllTests
{
    private readonly FakeSession session = new();
    private readonly List<string> prompts = [];
    private bool answer = true;

    private MainViewModel Create(params Card[] cards)
    {
        var vm = new MainViewModel(session, a => a(),
            new DialogServices((_, text, _) =>
            {
                prompts.Add(text);
                return Task.FromResult(answer);
            }, _ => Task.FromResult<ImageSource?>(null), () => null, _ => { }),
            _ => Task.FromResult(new Infrastructure.SimBriefResult(null, null)));
        session.Current = Ready(Board(cards));
        session.Raise(session.Current);
        return vm;
    }

    private static Card With(long id, string name, params (bool On, bool CanSwitch)[] packages) => Card(id, name, codes: ["ESSA"]) with
    {
        Packages = [.. packages.Select((p, i) => Package($"{name}-{i}") with { On = p.On, CanSwitch = p.CanSwitch })],
    };

    private static readonly Card On = With(1, "On", (true, true));
    private static readonly Card Off = With(2, "Off", (false, true));
    private static readonly Card Partly = With(3, "Partly", (true, true), (false, true));
    private static readonly Card Locked = With(4, "Locked", (false, false));

    [Fact]
    public async Task Only_the_cards_that_change_are_counted_and_sent()
    {
        var vm = Create(On, Off, Partly, Locked, Card(5, "Jet", Category.Aircraft, CardTab.Aircraft), Card(6, "Land", tab: CardTab.Landscapes));

        await vm.EnableAllCommand.ExecuteAsync(null);
        await vm.DisableAllCommand.ExecuteAsync(null);

        Assert.Equal(["Enable 2 add-ons?", "Disable 2 add-ons?"], prompts);
        Assert.Equal([2, 3], Assert.Single(session.TurnedOn).Select(c => c.Id).Order());
        Assert.Equal([1, 3], Assert.Single(session.TurnedOff).Select(c => c.Id).Order());
    }

    [Fact]
    public async Task Filters_and_the_search_text_narrow_what_is_changed()
    {
        var vm = Create(On, Partly);
        vm.SearchText = "partly";

        await vm.DisableAllCommand.ExecuteAsync(null);

        Assert.Equal(["Disable 1 add-on?"], prompts);
        Assert.Equal([3], Assert.Single(session.TurnedOff).Select(c => c.Id));
    }

    [Fact]
    public void A_button_with_nothing_to_change_is_disabled()
    {
        var vm = Create(On, Locked);
        Assert.False(vm.EnableAllCommand.CanExecute(null));
        Assert.True(vm.DisableAllCommand.CanExecute(null));

        vm.SearchText = "nothing";
        Assert.False(vm.DisableAllCommand.CanExecute(null));

        vm.SearchText = "";
        vm.SelectedMenu = MenuSection.Settings;
        Assert.False(vm.DisableAllCommand.CanExecute(null));
    }

    [Fact]
    public async Task No_changes_nothing()
    {
        var vm = Create(On);
        answer = false;

        await vm.DisableAllCommand.ExecuteAsync(null);

        Assert.Empty(session.TurnedOff);
    }

    [Fact]
    public async Task While_msfs_runs_it_is_refused_without_a_question()
    {
        var vm = Create(On);
        session.IsSimRunning = true;

        await vm.DisableAllCommand.ExecuteAsync(null);

        Assert.Empty(prompts);
        Assert.Empty(session.TurnedOff);
        Assert.Equal([SimRunningException.Text], vm.BannerLines);
    }

    [Fact]
    public async Task A_refusal_is_shown()
    {
        var vm = Create(On);
        session.TurnOnMessage = "2 packages could not be changed: denied";

        await vm.DisableAllCommand.ExecuteAsync(null);

        Assert.Equal(["2 packages could not be changed: denied"], vm.BannerLines);
    }
}
