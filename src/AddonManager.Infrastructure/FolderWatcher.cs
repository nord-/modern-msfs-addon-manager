using AddonManager.Core.Packages;

namespace AddonManager.Infrastructure;

/// <param name="Lost">Windows dropped changes, or a watched folder went away.</param>
public sealed record FolderChanges(IReadOnlyCollection<string> Paths, bool Gsx, bool Lost);

/// <summary>
/// Watches the Libraries, with subfolders, and the top of the GSX folder (#80). Changes are gathered until nothing has changed for
/// <paramref name="quiet"/>. <paramref name="changed"/> runs on a timer thread, so it must not throw, block or call
/// <see cref="Dispose"/>'s owner synchronously; after <see cref="Dispose"/> returns it is not called.
/// </summary>
public sealed class FolderWatcher(TimeSpan quiet, Action<FolderChanges> changed) : IDisposable
{
    private const int BufferSize = 65536;

    private readonly object gate = new();
    private readonly object raiseGate = new();
    // By folder; a Library is watched with its subfolders, the GSX folder without.
    private readonly Dictionary<(string Folder, bool Gsx), FileSystemWatcher> watchers = [];
    private readonly HashSet<string> paths = new(StringComparer.OrdinalIgnoreCase);
    private Timer? timer;
    private bool gsx;
    private bool lost;
    private bool disposed;

    /// <summary>Watches exactly these folders from now on. One already watched is left running; one that does not exist is left out.</summary>
    public void Watch(IReadOnlyList<string> libraries, string? gsxFolder)
    {
        List<(string Folder, bool Gsx)> wanted = [.. libraries.Select(l => (PathNormalizer.Normalize(l), false))];
        if (gsxFolder is not null)
            wanted.Add((PathNormalizer.Normalize(gsxFolder), true));

        lock (gate)
        {
            if (disposed)
                return;
            timer ??= new Timer(_ => OnQuiet(), null, Timeout.Infinite, Timeout.Infinite);

            foreach (var key in watchers.Keys.ToList())
            {
                if (!wanted.Contains(key) || !Directory.Exists(key.Folder))
                    Drop(key);
            }

            foreach (var key in wanted.Where(k => !watchers.ContainsKey(k) && Directory.Exists(k.Folder)))
                Add(key);
        }
    }

    // Caller holds gate. A folder that cannot be watched is left out: F5 still works.
    private void Add((string Folder, bool Gsx) key)
    {
        FileSystemWatcher? watcher = null;
        try
        {
            watcher = new FileSystemWatcher(key.Folder)
            {
                IncludeSubdirectories = !key.Gsx,
                NotifyFilter = NotifyFilters.DirectoryName | NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
                InternalBufferSize = BufferSize,
            };
            watcher.Created += (_, e) => On(key.Gsx, e.FullPath);
            watcher.Deleted += (_, e) => On(key.Gsx, e.FullPath);
            watcher.Renamed += (_, e) => On(key.Gsx, e.OldFullPath, e.FullPath);
            // Windows also reports the folder something was added to or removed from, which would be a scan of all below it.
            watcher.Changed += (_, e) =>
            {
                if (!Directory.Exists(e.FullPath))
                    On(key.Gsx, e.FullPath);
            };
            watcher.Error += (sender, e) => OnError(key, (FileSystemWatcher)sender, e.GetException());
            watcher.EnableRaisingEvents = true;
            watchers[key] = watcher;
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException)
        {
            watcher?.Dispose();
        }
    }

    // Caller holds gate.
    private void Drop((string Folder, bool Gsx) key)
    {
        if (watchers.Remove(key, out var watcher))
            watcher.Dispose();
    }

    private void On(bool fromGsx, params string[] changedPaths)
    {
        lock (gate)
        {
            if (disposed)
                return;
            if (fromGsx)
                gsx = true;
            else
                paths.UnionWith(changedPaths);
            Rearm();
        }
    }

    private void OnError((string Folder, bool Gsx) key, FileSystemWatcher sender, Exception error)
    {
        lock (gate)
        {
            if (disposed)
                return;
            lost = true;
            // A full buffer drops events and goes on; after anything else the watcher is dead.
            if (error is not InternalBufferOverflowException && watchers.GetValueOrDefault(key) == sender)
                Drop(key);
            Rearm();
        }
    }

    // Caller holds gate.
    private void Rearm() => timer!.Change(quiet, Timeout.InfiniteTimeSpan);

    private void OnQuiet()
    {
        lock (raiseGate)
        {
            FolderChanges changes;
            lock (gate)
            {
                if (disposed || (paths.Count == 0 && !gsx && !lost))
                    return;
                changes = new FolderChanges([.. paths], gsx, lost);
                paths.Clear();
                gsx = lost = false;
            }

            changed(changes);
        }
    }

    public void Dispose()
    {
        // Waits for a call in progress.
        lock (raiseGate)
        {
            lock (gate)
            {
                disposed = true;
                foreach (var key in watchers.Keys.ToList())
                    Drop(key);
                timer?.Dispose();
            }
        }
    }
}
