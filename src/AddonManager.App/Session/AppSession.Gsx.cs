using AddonManager.Core.Linking;
using AddonManager.Infrastructure;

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

    public Task<string?> ImportGsxAsync(IReadOnlyList<string> files) => Task.Run(() =>
    {
        if (!IsReady || services?.Scans is not { } scans)
            return null;

        var drop = GsxImporter.Read(files);
        if (drop.Files.Count == 0)
            return drop.Message;
        if (IsSimRunning)
            return SimRunningException.Text;
        if (!State.ShowGsx)
            return "GSX is turned off. Turn it on in Settings to add a GSX profile.";
        if (!Directory.Exists(gsxFolder))
            return $"The GSX profile was not added: there is no GSX folder at {gsxFolder}.";

        var message = drop.Message;
        try
        {
            GsxImporter.Write(gsxFolder, drop.Files);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            message = $"The GSX profile could not be added completely: {e.Message} Drop it again.";
        }

        // Also after a failure: the files before it are there.
        var gsx = scans.ReadGsx(true);
        // GSX may have been turned off while the files were copied.
        return Resettle((state, input) => input.WithGsx(state.ShowGsx ? gsx : scans.ReadGsx(false)), save: false) ?? message;
    });
}
