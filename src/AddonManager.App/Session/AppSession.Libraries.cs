using AddonManager.Core.Content;
using AddonManager.Core.FirstRun;
using AddonManager.Core.Packages;
using AddonManager.Core.Sync;
using AddonManager.Infrastructure;

namespace AddonManager.App.Session;

public sealed partial class AppSession
{
    public string? LibraryRefusal(string folder)
    {
        if (Paths is not { } paths)
            return null;

        try
        {
            if (FirstRunLibraries.Refusal(folder, paths.CommunityPath, paths.PackagesPath) is { } refusal)
                return refusal;

            using var entries = Directory.EnumerateFileSystemEntries(folder).GetEnumerator();
            entries.MoveNext();
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return $"The folder can't be read: {folder}";
        }
    }

    public Task<string?> AddLibraryAsync(string path, Category section) => Task.Run(() =>
    {
        if (disposed)
            return null;
        RequireReady();
        // A folder that is already listed is ignored even when its drive or share is down, so the readability check is not made for it.
        if (Current.Libraries.Any(l => PathNormalizer.AreEqual(l.Path, path) && l.IsRegisteredFor(section)))
            return null;
        // Made before the lock: the check can block for a long time on a share that is down.
        if (LibraryRefusal(path) is { } refusal)
            return refusal;

        return EditLibraries(sync => sync.RegisterLibrary(State, path, section));
    });

    public Task<string?> RemoveLibraryAsync(string path, Category section)
        => Task.Run(() => disposed ? null : EditLibraries(sync => sync.UnregisterLibrary(State, path, section)));

    /// <summary>
    /// Saves a change of the Library list and requests a run, which does the rest at its discovery and completion. Only the list edit, the
    /// save and the publish run under the lock; a failed save restores the list as it was and starts no run.
    /// </summary>
    private string? EditLibraries(Action<SyncCoordinator> edit)
    {
        SessionView? raise = null;
        bool changed;
        lock (gate)
        {
            if (disposed)
                return null;
            RequireReady();

            var state = State;
            var before = state.Libraries.ToList();
            try
            {
                edit(services!.Links!.Sync);
            }
            catch (UserDataException e)
            {
                state.Libraries = before;
                return e.Message;
            }

            changed = !LibraryRoots.SameList(before, state.Libraries);
            if (changed)
            {
                librariesView = [.. state.Libraries];
                RefreshCoverage();
                librariesChanging = true;
                // The board is not republished: it and the index still describe the old list until the next discovery.
                raise = Publish(view);
            }
        }

        Raise(raise);
        if (changed)
            _ = RunAsync(false);
        return null;
    }

    /// <summary>Settings is only reachable in Ready, so another phase is a programming error. Caller holds the lock, or reads the phase once.</summary>
    private void RequireReady()
    {
        if (Current.Phase != SessionPhase.Ready)
            throw new InvalidOperationException("Libraries can only be changed when the app is ready.");
    }
}
