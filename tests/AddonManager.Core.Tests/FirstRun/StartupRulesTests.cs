using AddonManager.Core.FirstRun;
using AddonManager.Core.Packages;
using AddonManager.Core.State;

namespace AddonManager.Core.Tests.FirstRun;

public class StartupRulesTests
{
    [Fact]
    public void No_libraries_is_first_run()
        => Assert.True(StartupRules.IsFirstRun(new UserState()));

    [Fact]
    public void A_library_is_not_first_run()
    {
        var state = new UserState();
        state.Libraries.Add(new LibraryRoot(@"C:\Sim\Addons", LibraryRoot.AllSections));

        Assert.False(StartupRules.IsFirstRun(state));
    }
}
