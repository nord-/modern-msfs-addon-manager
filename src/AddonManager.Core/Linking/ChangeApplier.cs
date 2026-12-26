using AddonManager.Core.Community;
using AddonManager.Core.Packages;
using AddonManager.Core.State;

namespace AddonManager.Core.Linking;

public sealed record ApplyResult(
    IReadOnlyList<PackageName> Applied,
    IReadOnlyList<Rejection> Rejected,
    IReadOnlyList<(PackageName Package, string Error)> Failed);

/// <summary>
/// The one apply path for every link change (rework spec section 5): read Community, plan, change the links. Nothing is stored,
/// since Community is read again at every scan and always wins. While the sim runs every change is refused with
/// <see cref="SimRunningException"/> before anything is touched.
/// </summary>
public sealed class ChangeApplier(ILinkFileSystem fs, ICommunitySource community, ISimProcessMonitor sim, string communityPath)
{
    /// <summary>Throws <see cref="SimRunningException"/> while the sim runs; every entry point starts with it.</summary>
    public void EnsureSimClosed()
    {
        if (sim.IsRunning)
            throw new SimRunningException();
    }

    public ApplyResult SetChoices(PackageIndex index, IReadOnlyDictionary<PackageName, bool> choices)
    {
        EnsureSimClosed();
        var current = CommunityClassifier.Classify(community.Read(), index);
        return Apply(LinkPlanner.Plan(choices, index, current, communityPath));
    }

    /// <summary>
    /// Points the Package's link at another of its copies and removes every other link to it, so exactly one is left.
    /// A Package that is off stays off: the choice is the link, nothing is stored.
    /// </summary>
    /// <remarks>Throws <see cref="ArgumentException"/> when <paramref name="copyPath"/> is no copy of the Package.</remarks>
    public ApplyResult UseCopy(PackageIndex index, PackageName package, string copyPath)
    {
        EnsureSimClosed();
        var copy = index.CopiesOf(package).FirstOrDefault(c => PathNormalizer.AreEqual(c.Path, copyPath))
                   ?? throw new ArgumentException($"'{copyPath}' is not a copy of {package.Value}.", nameof(copyPath));
        var links = CommunityLinks.LinksTo(CommunityClassifier.Classify(community.Read(), index), package);
        var already = links.FirstOrDefault(l => PathNormalizer.AreEqual(l.Entry.Target!, copy.Path));
        var keep = already ?? links.FirstOrDefault();

        var ops = links.Where(l => l != keep)
            .Select(l => new LinkOp(LinkOpKind.Remove, package, Path.Combine(communityPath, l.Entry.Name), null))
            .ToList();
        if (keep is not null && already is null)
            ops.Insert(0, new LinkOp(LinkOpKind.Repoint, package, Path.Combine(communityPath, keep.Entry.Name), copy.Path, keep.Entry.Target));

        return Apply(new LinkPlan(ops, [], []));
    }

    /// <summary>
    /// Re-points every Broken link whose name has a copy in a Library to that copy, also when another link already makes the
    /// Package on: Off removes every link to it, so a Broken link left behind would turn it back on at the next scan.
    /// </summary>
    public ApplyResult RepairBrokenLinks(PackageIndex index)
    {
        EnsureSimClosed();
        var current = CommunityClassifier.Classify(community.Read(), index);
        var ops = new List<LinkOp>();
        foreach (var broken in current.Where(e => e.Case == EntryCase.Broken && e.Package is not null))
        {
            var copy = PackageFacts.ActiveCopy(broken.Name, index, current) ?? broken.Package!;
            ops.Add(new LinkOp(LinkOpKind.Repoint, broken.Name, Path.Combine(communityPath, broken.Entry.Name), copy.Path, broken.Entry.Target));
        }

        return Apply(new LinkPlan(ops, [], []));
    }

    /// <summary>Removes the Broken link of that name; the folder it pointed to was already gone, so nothing of the user's is deleted.</summary>
    /// <remarks>Throws <see cref="SimRunningException"/> while the sim runs, and <see cref="InvalidOperationException"/> when no Broken entry has the name.</remarks>
    public ApplyResult RemoveBrokenLink(PackageIndex index, PackageName entryName)
    {
        EnsureSimClosed();
        var current = CommunityClassifier.Classify(community.Read(), index);
        var entry = current.FirstOrDefault(e => e.Case == EntryCase.Broken && e.Name == entryName)
                    ?? throw new InvalidOperationException($"'{entryName}' is not a Broken entry.");

        var op = new LinkOp(LinkOpKind.Remove, entryName, Path.Combine(communityPath, entry.Entry.Name), null);
        return Apply(new LinkPlan([op], [], []));
    }

    private ApplyResult Apply(LinkPlan plan)
    {
        // D2b: the index can still list a copy deleted since the last scan; never link to a folder that is gone.
        var gone = plan.Ops.Where(o => o.Kind != LinkOpKind.Remove && !fs.DirectoryExists(o.TargetPath!)).Select(o => o.Package).ToHashSet();
        if (gone.Count > 0)
        {
            plan = plan with
            {
                Ops = [.. plan.Ops.Where(o => !gone.Contains(o.Package))],
                Rejections = [.. plan.Rejections, .. gone.Select(g => new Rejection(g, RejectReason.TargetGone))],
            };
        }

        var applied = new List<PackageName>();
        var failed = new List<(PackageName, string)>();

        var notRepointed = new HashSet<PackageName>();

        foreach (var op in plan.Ops)
        {
            // The other links of a Package whose link could not be moved are all that still point where the user had it.
            if (op.Kind == LinkOpKind.Remove && notRepointed.Contains(op.Package))
                continue;
            try
            {
                Execute(op);
                if (!applied.Contains(op.Package))
                    applied.Add(op.Package);
            }
            catch (Exception ex)
            {
                // Any failure is reported and the other Packages still apply.
                failed.Add((op.Package, ex.Message));
                if (op.Kind == LinkOpKind.Repoint)
                    notRepointed.Add(op.Package);
            }
        }

        applied.AddRange(plan.NoOp);
        return new ApplyResult(applied, plan.Rejections, failed);
    }

    private void Execute(LinkOp op)
    {
        switch (op.Kind)
        {
            case LinkOpKind.Create:
                fs.CreateJunction(op.LinkPath, op.TargetPath!);
                break;
            case LinkOpKind.Remove:
                fs.RemoveLink(op.LinkPath);
                break;
            case LinkOpKind.Repoint:
                fs.RemoveLink(op.LinkPath);
                try
                {
                    fs.CreateJunction(op.LinkPath, op.TargetPath!);
                }
                catch (Exception ex)
                {
                    // E9: put the old link back, even one to a folder that is gone, then report the failure.
                    try
                    {
                        fs.CreateJunction(op.LinkPath, op.OldTarget!);
                    }
                    catch (Exception restoreEx)
                    {
                        throw new AggregateException($"Could not re-point '{op.LinkPath}' and could not restore its previous link.", ex, restoreEx);
                    }
                    throw;
                }
                break;
        }
    }
}
