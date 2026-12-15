using AddonManager.Core.Content;
using AddonManager.Core.Packages;

namespace AddonManager.Core.State;

/// <summary>Edits the stored list of Libraries; nothing in Community is touched.</summary>
public sealed class LibraryEditor(IUserStateStore store)
{
    /// <summary>
    /// Registers a Library folder for one menu section after first run (spec 6.1 "Registering a Library later") as a list edit only. A new
    /// path is added last, stored normalised; a known path keeps its position (the order decides which Duplicate copy is active) and gains
    /// the section; a section that is already registered changes nothing and saves nothing. Nothing is adopted and no link is touched.
    /// </summary>
    /// <remarks>Placing Packages on cards belongs to the next run: its completion settles the cards.</remarks>
    public void RegisterLibrary(UserState state, string path, Category section)
    {
        using var change = store.BeginChange();
        var known = state.Libraries.FindIndex(l => PathNormalizer.AreEqual(l.Path, path));
        if (known < 0)
            state.Libraries.Add(new LibraryRoot(PathNormalizer.Normalize(path), [section]));
        else if (!state.Libraries[known].IsRegisteredFor(section))
            state.Libraries[known] = state.Libraries[known] with { Sections = [.. state.Libraries[known].Sections, section] };
        else
            return;

        store.Save(state);
    }

    /// <summary>
    /// Removes one menu section from a Library folder (spec 6.1 "Removing a Library"); the folder is dropped from the stored list when
    /// no section is left, and its links classify as Other from then on. Cards and the user data of its Packages stay, and
    /// nothing in Community changes. A path or section that isn't registered changes nothing.
    /// </summary>
    /// <remarks>Only the list changes: what the removal means for the Packages (cards) is worked out by the next run's completion.</remarks>
    public void UnregisterLibrary(UserState state, string path, Category section)
    {
        using var change = store.BeginChange();
        var at = state.Libraries.FindIndex(l => PathNormalizer.AreEqual(l.Path, path));
        if (at < 0 || !state.Libraries[at].IsRegisteredFor(section))
            return;

        var left = state.Libraries[at].Sections.Where(s => s != section).ToList();
        if (left.Count == 0)
            state.Libraries.RemoveAt(at);
        else
            state.Libraries[at] = state.Libraries[at] with { Sections = left };

        store.Save(state);
    }
}
