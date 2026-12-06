using AddonManager.Core.Cards;
using AddonManager.Core.Community;
using AddonManager.Core.Content;
using AddonManager.Core.Linking;
using AddonManager.Core.Packages;
using AddonManager.Core.State;

namespace AddonManager.Core.Sync;

/// <param name="Flushed">The result of applying the pending set, <c>Deferred</c> while the sim runs, or <c>null</c> when there was nothing pending. Only data from older versions can be pending: no change is made while the sim runs any more.</param>
/// <param name="Repaired">The result of re-pointing the links to moved add-ons (decision D10: of Packages that are on, and of Packages that are off but still linked, which Community turns on), or <c>null</c> when none was attempted. Failed or rejected re-points are tried again at the next discovery.</param>
/// <param name="RepairsWaiting">Links to moved add-ons were left alone because the sim runs; the next discovery re-points them.</param>
public sealed record StartupOutcome(bool FirstRun, ApplyResult? Flushed, ApplyResult? Repaired = null, bool RepairsWaiting = false);

/// <summary>
/// The sync check at every discovery (spec 7.2 and 12): Community always wins, so every change made outside the app is adopted without
/// asking. It does not watch the sim any more, so <see cref="OnSimExited"/> is only kept for flushing a pending set stored by older versions.
/// </summary>
public sealed class SyncCoordinator(ChangeApplier applier, ICommunitySource community, IUserStateStore store)
{
    /// <summary>
    /// Adopts Community: the stored choices follow it (also while the sim runs, since only the user data changes), the snapshot is
    /// accepted, a pending set from older data is flushed, and the links to moved add-ons are re-pointed (decision D10), which waits while
    /// the sim runs.
    /// </summary>
    public StartupOutcome Start(UserState state, PackageIndex index, Board board)
    {
        using var change = store.BeginChange();
        var current = CommunityClassifier.Classify(community.Read(), index);

        if (state.Snapshot is null)
        {
            Reconciler.Adopt(state, current, index);
            applier.AcceptSnapshot(state);
            var (adoptedRepair, adoptedWaiting) = Repair(state, index, Reconciler.StaleRepairs(state, current, index));
            return new StartupOutcome(true, null, adoptedRepair, adoptedWaiting);
        }

        // Diff skips the repair set and pending Packages, so the re-points below never overlap and the pending set is left alone.
        var repairs = new Dictionary<PackageName, DesiredLink>(Reconciler.StaleRepairs(state, current, index));
        var rows = Reconciler.Diff(state, current, index, NotFoundNames(board), NotShownNames(board));
        foreach (var (name, link) in Reconciler.KeepCommunity(state, rows))
            repairs[name] = link;
        applier.AcceptSnapshot(state);

        var flushed = state.Pending.Count > 0 ? applier.FlushPending(state, index) : null;
        var (repaired, waiting) = Repair(state, index, repairs);
        return new StartupOutcome(false, flushed, repaired, waiting);
    }

    /// <summary>
    /// Re-points the links to moved add-ons (decision D10). While the sim runs nothing is touched and the repair waits; a sim that starts
    /// between the check and the call gives the same answer. A rejected or failed repair is in the result and tried again next time.
    /// </summary>
    private (ApplyResult? Repaired, bool Waiting) Repair(UserState state, PackageIndex index, IReadOnlyDictionary<PackageName, DesiredLink> repairs)
    {
        if (repairs.Count == 0)
            return (null, false);
        if (applier.IsSimRunning)
            return (null, true);

        try
        {
            return (applier.ApplyLinks(state, index, repairs), false);
        }
        catch (SimRunningException)
        {
            return (null, true);
        }
    }

    /// <summary>
    /// Registers a Library folder for one menu section after first run (spec 6.1 "Registering a Library later") as a list edit only. A new
    /// path is added last, stored normalised; a known path keeps its position (the order decides which Duplicate copy is active) and gains
    /// the section; a section that is already registered changes nothing and saves nothing. Nothing is adopted, no snapshot entry is
    /// accepted and no link is touched.
    /// </summary>
    /// <remarks>
    /// Adoption, placing Packages on cards and the repair of Stale links belong to the next run: its discovery walks the new list and
    /// <see cref="Start"/> adopts Community from it, and its completion settles the cards.
    /// </remarks>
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
    /// no section is left, and its Managed entries classify as External from then on. Cards and the user data of its Packages stay, and
    /// nothing in Community changes. A path or section that isn't registered changes nothing.
    /// </summary>
    /// <remarks>Only the list changes: what the removal means for the Packages (External entries, locks, Not shown) is worked out by the next run's discovery and completion.</remarks>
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

    /// <summary>The folder Packages the board shows as Not found: their snapshot entries are compared too, but never self-checked.</summary>
    private static HashSet<PackageName> NotFoundNames(Board board)
        => [.. board.Cards.SelectMany(c => c.Packages).Where(p => p.Kind == PackageKind.Folder && p.Presence == Presence.NotFound).Select(p => p.Name)];

    /// <summary>The folder Packages the board shows as Not shown: the app never re-points their stale links (spec 7.4).</summary>
    private static HashSet<PackageName> NotShownNames(Board board) => [.. board.NotShown.Select(p => p.Name)];

    public ApplyResult OnSimExited(UserState state, PackageIndex index) => applier.FlushPending(state, index);
}
