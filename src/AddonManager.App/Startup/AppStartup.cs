using AddonManager.Infrastructure;

namespace AddonManager.App.Startup;

/// <summary>Startup decisions that need no window: which database to open.</summary>
public static class AppStartup
{
    private const string DataDirOption = "--data-dir";

    /// <summary><c>--data-dir &lt;folder&gt;</c> gives <c>&lt;folder&gt;\userdata.db</c>; otherwise the app's own database (D10).</summary>
    public static string DatabaseFile(string[] args)
    {
        var at = Array.FindIndex(args, a => string.Equals(a, DataDirOption, StringComparison.OrdinalIgnoreCase));
        return at >= 0 && at + 1 < args.Length
            ? Path.Combine(args[at + 1], Path.GetFileName(AppPaths.DatabaseFile))
            : AppPaths.DatabaseFile;
    }
}
