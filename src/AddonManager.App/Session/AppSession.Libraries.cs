using AddonManager.Core.Cards;
using AddonManager.Core.Community;
using AddonManager.Core.Linking;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using AddonManager.Infrastructure;

namespace AddonManager.App.Session;

public sealed partial class AppSession
{
    public string? LibraryRefusal(string folder)
    {
        if (Paths is null)
            return null;

        try
        {
            using var entries = Directory.EnumerateFileSystemEntries(folder).GetEnumerator();
            entries.MoveNext();
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return $"The folder can't be read: {folder}";
        }
    }

    public Task<string?> AddLibraryAsync(string path) => Task.Run(() =>
    {
        if (disposed || !IsReady)
            return null;
        if (IsSimRunning)
            return SimRunningException.Text;
        // A folder that is already listed is ignored even when its drive or share is down, so the readability check is not made for it.
        if (Current.Libraries.Any(l => PathNormalizer.AreEqual(l.Path, path)))
            return null;
        // Made before the lock: the check can block for a long time on a share that is down.
        if (LibraryRefusal(path) is { } refusal)
            return refusal;

        return AddAndScan(path);
    });

    public Task<string?> RemoveLibraryAsync(string path) => Task.Run(() => Remove(path));

    public IReadOnlyList<LinkedFolder> LinkedFolders(IReadOnlyList<string> libraries)
    {
        if (Paths is not { } paths)
            return [];

        try
        {
            // A folder that overlaps the sim is skipped by the scan (rule 16), so adding it would only hide the row.
            string[] sim = paths.OfficialPath is { } official ? [paths.CommunityPath, official] : [paths.CommunityPath];
            // Nor does such a Library hide what lies in it: the scan shows none of it.
            string[] counted = [.. libraries.Where(l => !LibraryRoots.OverlapsSim(l, sim))];
            return [.. Core.Community.LinkedFolders.Of(services!.ReadCommunity(), counted)
                .Where(row => !LibraryRoots.OverlapsSim(row.Folder, sim))];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>
    /// Saves the new Library and requests a run, which does the rest at its discovery and completion and shows Scanning until then. Only the
    /// list edit and the save run under the lock; a failed save restores the list as it was and starts no run.
    /// </summary>
    private string? AddAndScan(string path)
    {
        lock (gate)
        {
            if (disposed || !IsReady)
                return null;

            var state = State;
            var before = state.Libraries.ToList();
            try
            {
                services!.Links!.Libraries.Add(state, path);
            }
            catch (UserDataException e)
            {
                state.Libraries = before;
                return e.Message;
            }

            if (LibraryRoots.SameList(before, state.Libraries))
                return null;
            librariesView = [.. state.Libraries];
        }

        // The run's Scanning view carries the new list.
        _ = RunAsync(false);
        return null;
    }

    /// <summary>
    /// Saves the list without the Library and rebuilds the wall from the latest scan, without a new one (spec 3.1). The list's own save joins
    /// the transaction of the rebuild.
    /// </summary>
    private string? Remove(string path)
    {
        if (IsReady && IsSimRunning)
            return SimRunningException.Text;

        return Resettle((state, input) =>
        {
            var before = state.Libraries.ToList();
            services!.Links!.Libraries.Remove(state, path);
            return LibraryRoots.SameList(before, state.Libraries) ? null : input.WithLibraries([.. state.Libraries]);
        });
    }

    public Task<string?> SetSimBriefNameAsync(string? name) => Task.Run(() => Resettle((state, input) =>
    {
        state.SimBriefName = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        return input;
    }));

    /// <summary>
    /// Rebuilds the wall without a scan: <paramref name="change"/> edits the state and returns the input to show, or <c>null</c> for nothing
    /// to do. The change, the settled cards and the forgotten Packages are one transaction, and nothing changes when it fails.
    /// </summary>
    /// <param name="save">False when <paramref name="change"/> leaves the state alone, so only what the settle changes is saved.</param>
    /// <param name="wanted">Asked before the file is locked; false does nothing.</param>
    private string? Resettle(Func<UserState, BoardInput, BoardInput?> change, bool save = true, Func<BoardInput, bool>? wanted = null)
    {
        SessionView? raise;
        lock (gate)
        {
            if (disposed || !IsReady || latestInput is null || wanted?.Invoke(latestInput) == false)
                return null;

            var state = State;
            // The settle forgets Packages in memory before the last save, so a failure has to bring them back.
            var (libraries, packages, profiles, cards) = (state.Libraries.ToList(), state.Packages.ToList(), state.Profiles.ToList(), state.Cards.ToList());
            var (nextCardId, showGsx, simBriefName) = (state.NextCardId, state.ShowGsx, state.SimBriefName);
            BoardInput next;
            try
            {
                // Opened first, so a locked file refuses before the state changes.
                using var scope = services!.Store.BeginChange();
                if (change(state, latestInput) is not { } changed)
                    return null;
                next = changed;
                if (Settlement.Apply(state, Reanalyzed(next), DateTimeOffset.UtcNow) || save || unsaved)
                    services.Store.Save(state);
            }
            catch (UserDataException e)
            {
                state.Libraries = libraries;
                state.Packages = new(packages);
                state.Profiles = new(profiles);
                state.Cards = cards;
                state.NextCardId = nextCardId;
                state.ShowGsx = showGsx;
                state.SimBriefName = simBriefName;
                return e.Message;
            }

            unsaved = false;
            latestInput = next;
            if (!LibraryRoots.SameList(librariesView, state.Libraries))
                librariesView = [.. state.Libraries];
            raise = Publish(view with { Board = BuildBoard(next) });
        }

        Raise(raise);
        return null;
    }

    /// <summary>
    /// Settings is only shown in Ready, but a click can still arrive after a change started a scan and before the window hides Settings: such
    /// a change does nothing. Caller holds the lock, or reads the phase once.
    /// </summary>
    private bool IsReady => Current.Phase == SessionPhase.Ready;
}
