using AddonManager.App.ViewModels;
using AddonManager.Core.Cards;
using AddonManager.Core.Packages;
using static AddonManager.App.Tests.ViewModels.Boards;

namespace AddonManager.App.Tests.ViewModels;

public sealed class AirportDialogViewModelTests
{
    private static readonly AirportRing Lfcs = Ring("LFCS", "Léognan", null,
        new BuiltInPart(new PackageName("asobo-airport-lfcs"), "Léognan", Code("LFCS")) { Creator = "Asobo", Version = "1.0.0" })
        with { Dashed = true };

    private static AirportDialogViewModel Create(Action<string>? openLink = null, AirportRing? ring = null)
        => new(ring ?? Lfcs, new DialogServices((_, _, _) => Task.FromResult(false), _ => Task.FromResult<System.Windows.Media.ImageSource?>(null), () => null, openLink ?? (_ => { })));

    [Fact]
    public void It_shows_the_marketplace_packages_and_the_gsx_section()
    {
        var vm = Create();

        Assert.Equal(("LFCS", "Léognan"), (vm.Code, vm.Name));
        Assert.Equal("Asobo · v1.0.0 · built in", Assert.Single(vm.BuiltIns).Detail);
        Assert.Equal("No GSX profile for LFCS.", Assert.IsType<GsxNoProfileRow>(Assert.Single(vm.Gsx.Rows)).Text);
        Assert.Empty(vm.Rows);
        Assert.False(vm.CanSplit);
        Assert.False(vm.OnlyOneCanBeOn);
    }

    [Theory]
    [InlineData("C152", "C152")]
    [InlineData(null, null)]
    public void A_built_in_aircraft_shows_its_package_and_no_gsx(string? type, string? code)
    {
        var part = new BuiltInPart(new PackageName("asobo-aircraft-c152"), "Cessna 152", null) { Creator = "Asobo", Version = "1.0.0", Path = @"C:\Official\c152" };
        var vm = new AirportDialogViewModel(Card(-1, "Cessna 152", Core.Content.Category.Aircraft, CardTab.Aircraft, packages: [], designators: type is null ? [] : [type], builtIns: [part]));

        Assert.Equal((code, "Cessna 152"), (vm.Code, vm.Name));
        Assert.Equal(new BuiltInRow("Cessna 152", "Asobo · v1.0.0 · built in", @"C:\Official\c152"), Assert.Single(vm.BuiltIns));
        Assert.False(vm.Gsx.IsVisible);
    }

    [Fact]
    public void Without_a_gsx_folder_no_profile_is_called_missing()
    {
        var vm = Create(ring: Lfcs with { Dashed = false });

        Assert.Empty(vm.Gsx.Rows);
        Assert.True(vm.Gsx.IsVisible);
    }

    [Fact]
    public void With_gsx_turned_off_there_is_no_gsx_section()
        => Assert.False(new AirportDialogViewModel(Lfcs, new DialogServices((_, _, _) => Task.FromResult(false), _ => Task.FromResult<System.Windows.Media.ImageSource?>(null), () => null, _ => { }), showGsx: false).Gsx.IsVisible);

    [Fact]
    public void The_search_button_opens_flightsim()
    {
        var opened = new List<string>();

        Create(opened.Add).SearchCommand.Execute(null);
        Create(_ => throw new InvalidOperationException()).SearchCommand.Execute(null);

        Assert.Equal(["https://flightsim.to/miscellaneous/gsx-pro?q=lfcs"], opened);
    }
}
