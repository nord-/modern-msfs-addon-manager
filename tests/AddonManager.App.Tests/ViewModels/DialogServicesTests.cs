using System.Windows.Media;
using AddonManager.App.ViewModels;

namespace AddonManager.App.Tests.ViewModels;

public class DialogServicesTests
{
    private static readonly ImageSource Mine = new DrawingImage(), Automatic = new DrawingImage();

    private static readonly DialogServices Services = new(
        (_, _, _) => Task.FromResult(true),
        path => path switch
        {
            "mine" => Task.FromResult<ImageSource?>(Mine),
            "automatic" => Task.FromResult<ImageSource?>(Automatic),
            "broken" => throw new IOException(),
            _ => Task.FromResult<ImageSource?>(null),
        },
        () => null,
        _ => { });

    [Fact]
    public async Task A_chosen_image_that_cannot_be_loaded_gives_way_to_the_automatic_one()
    {
        Assert.Same(Mine, await Services.LoadCardImageAsync("mine", "automatic"));
        Assert.Same(Automatic, await Services.LoadCardImageAsync("gone", "automatic"));
        Assert.Same(Automatic, await Services.LoadCardImageAsync("broken", "automatic"));
        Assert.Null(await Services.LoadCardImageAsync("gone", "broken"));
        Assert.Null(await Services.LoadCardImageAsync("gone", null));
    }
}
