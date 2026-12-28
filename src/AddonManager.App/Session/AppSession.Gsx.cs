namespace AddonManager.App.Session;

public sealed partial class AppSession
{
    public Task<string?> ShowGsxAsync(bool show) => Task.Run(() =>
    {
        if (services?.Scans is not { } scans)
            return null;

        // Read before the lock, as every read of the disk that needs no state.
        var gsx = scans.ReadGsx(show);
        return Resettle((state, input) =>
        {
            state.ShowGsx = show;
            return input.WithGsx(gsx);
        });
    });
}
