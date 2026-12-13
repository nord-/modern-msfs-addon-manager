using AddonManager.Core.Gsx;

namespace AddonManager.Core.Tests;

public sealed class ContentFixtureLoaderTests
{
    private const string GsxFolder = @"C:\Users\user\AppData\Roaming\Virtuali\GSX\MSFS";

    [Fact]
    public void Loads_the_gsx_folder()
    {
        var gsx = ContentFixtureLoader.LoadGsx("gsx-sample");

        Assert.True(gsx.Found);
        Assert.Equal(["LPMA"], gsx.Profiles.Select(p => p.Name.Value));
        Assert.StartsWith(GsxFolder, gsx.Profiles[0].Path);
    }

    [Fact]
    public void A_fixture_without_gsx_folder_loads_as_missing()
        => Assert.Equal(GsxFolderContent.Missing, ContentFixtureLoader.LoadGsx("gsx-none"));
}
