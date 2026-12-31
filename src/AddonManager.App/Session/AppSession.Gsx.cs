using AddonManager.Core.Linking;
using AddonManager.Infrastructure;

namespace AddonManager.App.Session;

public sealed partial class AppSession
{
    // One change of the GSX folder or of what is read from it at a time, held over the change, the read and the publish. Taken before the gate.
    private readonly object gsxGate = new();

    // Here since it takes both locks, in their order.
    public Task ChangesDoneAsync() => Task.Run(() =>
    {
        lock (gsxGate)
        {
            lock (gate)
            {
            }
        }
    });

    public Task<string?> ShowGsxAsync(bool show) => Task.Run(() =>
    {
        if (services?.Scans is not { } scans)
            return null;

        string? message;
        lock (gsxGate)
        {
            // Read before the state lock, as every read of the disk that needs no state.
            var gsx = scans.ReadGsx(show);
            message = Resettle((state, input) =>
            {
                // The run in progress was started with the setting as it was.
                if (run is not null)
                    return null;

                state.ShowGsx = show;
                return input.WithGsx(gsx);
            });
        }

        Rewatch();
        return message;
    });

    public Task<string?> SetGsxProfileAsync(string path, bool on) => Task.Run(() =>
    {
        if (services?.Scans is not { } scans)
            return null;

        lock (gsxGate)
        {
            // Only a file the board was built from is renamed.
            if (!IsReady || latestInput?.Profiles.Any(p => p.Path == path) != true)
                return null;
            if (IsSimRunning)
                return SimRunningException.Text;

            string? refused = null;
            var renamed = false;
            // Renamed inside the change, so a locked database refuses before the file does.
            var failed = Resettle(
                (_, input) =>
                {
                    refused = GsxImporter.SetOn(path, on);
                    renamed = refused is null;
                    // Read also after a refusal: the folder may not be what the board shows.
                    return input.WithGsx(scans.ReadGsx(State.ShowGsx));
                },
                save: false);
            // A failed save publishes nothing, so the file goes back to what the board shows.
            if (failed is not null && renamed)
                GsxImporter.SetOn(GsxImporter.PathWhen(path, on), !on);
            return failed ?? refused;
        }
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

        lock (gsxGate)
        {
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
        }
    });
}
