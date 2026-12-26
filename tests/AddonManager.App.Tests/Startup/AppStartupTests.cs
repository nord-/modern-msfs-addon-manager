using AddonManager.App.Startup;
using AddonManager.Infrastructure;

namespace AddonManager.App.Tests.Startup;

public class AppStartupTests
{
    [Fact]
    public void The_data_dir_argument_picks_the_database()
    {
        Assert.Equal(Path.Combine(@"C:\scratch\data", "userdata.db"), AppStartup.DatabaseFile(["--data-dir", @"C:\scratch\data"]));
    }

    [Fact]
    public void Without_arguments_the_app_database_is_used()
    {
        Assert.Equal(AppPaths.DatabaseFile, AppStartup.DatabaseFile([]));
        Assert.Equal(AppPaths.DatabaseFile, AppStartup.DatabaseFile(["--data-dir"]));
    }
}
