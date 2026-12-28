using System.Windows.Media;
using AddonManager.App.Session;
using AddonManager.App.ViewModels;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using static AddonManager.App.Tests.ViewModels.Boards;

namespace AddonManager.App.Tests.ViewModels;

/// <summary>The saved filters of each menu section (#66).</summary>
public sealed class MainViewModelFilterTests
{
    private readonly FakeSession session = new();

    private MainViewModel Create()
    {
        var vm = new MainViewModel(session, a => a(),
            new DialogServices((_, _, _) => Task.FromResult(true), _ => Task.FromResult<ImageSource?>(null), () => null, _ => { }),
            _ => Task.FromResult(new Infrastructure.SimBriefResult(null, null)));
        Show(Board(
            Card(1, "Arlanda", codes: ["ESSA"]) with { Tags = ["sweden", "big"] },
            Card(2, "Bromma", codes: ["ESSB"]) with { Tags = ["sweden"] },
            Card(3, "Heathrow", codes: ["EGLL"]) with { Tags = ["big"] },
            Card(4, "Jet", Category.Aircraft, CardTab.Aircraft),
            Card(5, "Prop", Category.Aircraft, CardTab.Aircraft)));
        return vm;
    }

    private void Show(Board board)
    {
        session.Current = Ready(board);
        session.Raise(session.Current);
    }

    private static Task Enter(MainViewModel vm, string text)
    {
        vm.SearchText = text;
        return vm.AddFilterCommand.ExecuteAsync(null);
    }

    private static string[] Names(MainViewModel vm) => [.. vm.Cards.Select(c => c.Name)];

    [Fact]
    public async Task Enter_makes_the_text_a_filter_and_a_card_has_to_answer_all_of_them_and_the_text()
    {
        var vm = Create();

        await Enter(vm, " sweden ");
        Assert.Equal("", vm.SearchText);
        Assert.Equal(["sweden"], vm.ShownFilters);
        Assert.Equal(["Bromma", "Arlanda"], Names(vm).OrderDescending());

        await Enter(vm, "big");
        Assert.Equal(["Arlanda"], Names(vm));

        vm.SearchText = "brom";
        Assert.Empty(vm.Cards);
        Assert.Equal([["sweden"], ["sweden", "big"]], session.FiltersSet.Select(f => f.Filters));
        Assert.All(session.FiltersSet, f => Assert.Equal(Category.Scenery, f.Section));
    }

    [Fact]
    public async Task A_blank_text_and_one_that_is_a_filter_already_save_nothing()
    {
        var vm = Create();
        await Enter(vm, "sweden");

        await Enter(vm, "  ");
        await Enter(vm, "SWEDEN");

        Assert.Equal(["sweden"], vm.ShownFilters);
        Assert.Equal("", vm.SearchText);
        Assert.Single(session.FiltersSet);
    }

    [Fact]
    public async Task Each_section_has_its_own_filters_which_stay_on_a_new_board()
    {
        var vm = Create();
        await Enter(vm, "heath");
        vm.SelectedMenu = MenuSection.Aircraft;
        Assert.Empty(vm.ShownFilters);
        Assert.Equal(["Jet", "Prop"], Names(vm));
        await Enter(vm, "jet");

        Show(Board(Card(4, "Jet", Category.Aircraft, CardTab.Aircraft), Card(5, "Prop", Category.Aircraft, CardTab.Aircraft), Card(3, "Heathrow", codes: ["EGLL"])));

        Assert.Equal(["Jet"], Names(vm));
        vm.SelectedMenu = MenuSection.Scenery;
        Assert.Equal(["heath"], vm.ShownFilters);
    }

    [Fact]
    public async Task Removing_a_filter_brings_its_cards_back()
    {
        var vm = Create();
        await Enter(vm, "sweden");
        await Enter(vm, "big");

        await vm.RemoveFilterCommand.ExecuteAsync("sweden");

        Assert.Equal(["big"], vm.ShownFilters);
        Assert.Equal(2, vm.Cards.Count);
        Assert.Equal(["big"], session.FiltersSet[^1].Filters);
    }

    [Fact]
    public void Saved_filters_apply_from_the_first_board()
    {
        session.State.Filters = new Dictionary<Category, IReadOnlyList<string>> { [Category.Scenery] = ["heath"] };

        var vm = Create();

        Assert.Equal(["heath"], vm.ShownFilters);
        Assert.Equal(["Heathrow"], Names(vm));
    }

    [Fact]
    public async Task A_filter_that_could_not_be_saved_applies_and_the_message_is_shown()
    {
        var vm = Create();
        session.FiltersMessage = "userdata.db is locked";

        await Enter(vm, "heath");

        Assert.Equal(["Heathrow"], Names(vm));
        Assert.Equal(["userdata.db is locked"], vm.BannerLines);
    }

    [Fact]
    public async Task Saves_go_one_at_a_time_in_order()
    {
        var vm = Create();
        session.FiltersHold = new();
        var first = Enter(vm, "sweden");
        var second = vm.RemoveFilterCommand.ExecuteAsync("sweden");
        Assert.Single(session.FiltersSet);

        session.FiltersHold.SetResult(null);
        await first;
        await second;

        Assert.Equal([1, 0], session.FiltersSet.Select(f => f.Filters.Count));
    }
}
