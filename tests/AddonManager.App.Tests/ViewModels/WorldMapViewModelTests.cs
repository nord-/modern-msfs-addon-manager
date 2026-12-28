using AddonManager.App.ViewModels;
using AddonManager.Core.Cards;
using static AddonManager.App.Tests.ViewModels.Boards;

namespace AddonManager.App.Tests.ViewModels;

public sealed class WorldMapViewModelTests
{
    private readonly List<AirportRing> opened = [];
    private readonly List<string> centred = [];
    private readonly WorldMapViewModel vm;

    private static readonly AirportRing[] Rings =
    [
        Ring("BIAR", "Akureyri"), Ring("EGLC", "London City"), Ring("EGLL", "London Heathrow"),
        Ring("EHAM", "Schiphol"), Ring("LFBZ", "Biarritz"),
    ];

    public WorldMapViewModelTests()
    {
        vm = new WorldMapViewModel(opened.Add);
        vm.CenterRequested += code => centred.Add(code.Value);
        vm.Update(Rings);
    }

    private string[] Matches => [.. vm.Matches.Select(r => r.Code.Value)];

    [Fact]
    public void The_search_finds_codes_and_names()
    {
        vm.SearchText = "london";

        Assert.Equal(["EGLC", "EGLL"], Matches);
        Assert.True(vm.MatchesOpen);
        Assert.Empty(centred);

        vm.SearchText = "ham";

        Assert.Equal(["EHAM"], Matches);
    }

    [Fact]
    public void Codes_that_start_with_the_text_come_first()
    {
        vm.SearchText = "bi";

        Assert.Equal(["BIAR", "LFBZ"], Matches);
    }

    [Fact]
    public void A_single_match_is_centred_at_once_and_closes_the_list()
    {
        vm.SearchText = "schip";

        Assert.Equal(["EHAM"], centred);
        Assert.False(vm.MatchesOpen);
    }

    [Fact]
    public void An_exact_code_is_centred_although_a_name_holds_it_too()
    {
        vm.SearchText = " biar ";

        Assert.Equal(["BIAR"], centred);
        Assert.Equal(["BIAR", "LFBZ"], Matches);
    }

    [Fact]
    public void An_empty_text_shows_no_list()
    {
        vm.SearchText = "london";

        vm.SearchText = "  ";

        Assert.Empty(vm.Matches);
        Assert.False(vm.MatchesOpen);
    }

    [Fact]
    public void Choosing_a_match_centres_it_and_opens_no_dialog()
    {
        vm.SearchText = "london";
        vm.MoveSelection(1);

        vm.Choose(vm.SelectedMatch);

        Assert.Equal(["EGLL"], centred);
        Assert.False(vm.MatchesOpen);
        Assert.Empty(opened);
    }

    [Fact]
    public void Choosing_nothing_does_nothing()
    {
        vm.SearchText = "london";

        vm.Choose(null);

        Assert.Empty(centred);
        Assert.True(vm.MatchesOpen);
    }

    [Fact]
    public void Closing_the_list_says_whether_it_was_open()
    {
        vm.SearchText = "london";

        Assert.True(vm.CloseMatches());
        Assert.False(vm.CloseMatches());
    }

    [Fact]
    public void A_new_board_refreshes_the_matches_without_moving_the_map()
    {
        vm.SearchText = "schip";
        AirportRing[] updated = [Ring("EHAM", "Schiphol") with { Color = RingColor.Green }];

        vm.Update(updated);

        Assert.Same(updated[0], vm.Matches[0]);
        Assert.Single(centred);
        Assert.False(vm.MatchesOpen);
    }

    [Fact]
    public void A_click_opens_the_ring()
    {
        vm.Click("EHAM");

        Assert.Equal([Rings[3]], opened);
    }

    [Theory]
    [InlineData("XXXX")]
    [InlineData("")]
    [InlineData("not a code")]
    public void A_click_on_a_code_without_a_ring_does_nothing(string code)
    {
        vm.Click(code);

        Assert.Empty(opened);
    }
}
