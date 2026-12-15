using AddonManager.Core.State;

namespace AddonManager.Core.FirstRun;

/// <summary>What the app does at startup, decided from the stored state (decisions D3 and D13).</summary>
public static class StartupRules
{
    /// <summary>First run: no Library is registered (rework spec 2.2).</summary>
    public static bool IsFirstRun(UserState state) => state.Libraries.Count == 0;
}
