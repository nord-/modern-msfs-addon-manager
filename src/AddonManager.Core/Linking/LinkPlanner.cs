using AddonManager.Core.Community;
using AddonManager.Core.Packages;
using AddonManager.Core.State;

namespace AddonManager.Core.Linking;

public enum LinkOpKind { Create, Remove, Repoint }

/// <param name="OldTarget">For a <see cref="LinkOpKind.Repoint"/>: where the link pointed, so a failed re-point can put it back.</param>
public sealed record LinkOp(LinkOpKind Kind, PackageName Package, string LinkPath, string? TargetPath, string? OldTarget = null);

public enum RejectReason { NotInLibrary, TargetGone }

public sealed record Rejection(PackageName Package, RejectReason Reason);

public sealed record LinkPlan(IReadOnlyList<LinkOp> Ops, IReadOnlyList<Rejection> Rejections, IReadOnlyList<PackageName> NoOp);

/// <summary>Turns desired on/off states into link operations without touching disk or state (rework spec section 5).</summary>
public static class LinkPlanner
{
    public static LinkPlan Plan(IReadOnlyDictionary<PackageName, bool> desired, PackageIndex index,
        IReadOnlyList<ClassifiedEntry> community, string communityPath)
    {
        var ops = new List<LinkOp>();
        var rejections = new List<Rejection>();
        var noOp = new List<PackageName>();

        foreach (var (name, on) in desired)
        {
            var links = CommunityLinks.LinksTo(community, name);

            if (!on)
            {
                // Off removes the links to the Package and nothing else: a Broken or Other entry is never touched.
                if (links.Count == 0)
                    noOp.Add(name);
                else
                    ops.AddRange(links.Select(l => new LinkOp(LinkOpKind.Remove, name, Path.Combine(communityPath, l.Entry.Name), null)));
                continue;
            }

            var copy = PackageFacts.ActiveCopy(name, index, community);
            if (copy is null)
            {
                rejections.Add(new Rejection(name, RejectReason.NotInLibrary));
                continue;
            }

            // Community always wins: a link to the Package already makes it on, whatever it is named.
            if (links.Count > 0)
            {
                noOp.Add(name);
                continue;
            }

            var linkPath = Path.Combine(communityPath, name.Value);
            var broken = community.FirstOrDefault(e => e.Case == EntryCase.Broken && e.Name == name);
            if (broken is not null)
                ops.Add(new LinkOp(LinkOpKind.Repoint, name, linkPath, copy.Path, broken.Entry.Target));
            else
                // A taken name is not checked here: the file system refuses it and the apply path reports it.
                ops.Add(new LinkOp(LinkOpKind.Create, name, linkPath, copy.Path));
        }

        return new LinkPlan(ops, rejections, noOp);
    }
}
