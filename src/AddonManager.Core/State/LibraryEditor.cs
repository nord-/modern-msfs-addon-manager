using AddonManager.Core.Packages;

namespace AddonManager.Core.State;

/// <summary>Edits the stored list of Libraries; nothing in Community is touched.</summary>
public sealed class LibraryEditor(IUserStateStore store)
{
    /// <summary>Adds a Library folder last, stored normalised; a known folder changes nothing and saves nothing.</summary>
    public void Add(UserState state, string path)
    {
        using var change = store.BeginChange();
        if (state.Libraries.Any(l => PathNormalizer.AreEqual(l.Path, path)))
            return;

        state.Libraries.Add(new LibraryRoot(PathNormalizer.Normalize(path)));
        store.Save(state);
    }

    /// <summary>Drops a Library folder from the list; an unknown folder changes nothing and saves nothing.</summary>
    public void Remove(UserState state, string path)
    {
        using var change = store.BeginChange();
        if (state.Libraries.RemoveAll(l => PathNormalizer.AreEqual(l.Path, path)) == 0)
            return;

        store.Save(state);
    }
}
