using AddonManager.Core.Community;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;

namespace AddonManager.Infrastructure;

/// <summary>Lists the Package folders to scan in the order the sim loads them: Community, Libraries, then Sim-managed. Entries are told apart by their facts and case, so no per-entry state is needed.</summary>
public static class ScanTargetCollector
{
    public static IReadOnlyList<ScanTarget> Collect(
        IReadOnlyList<ClassifiedEntry> community, string communityPath, PackageIndex index, ISimManagedPackages simManaged)
    {
        var targets = new List<ScanTarget>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(PackageName name, string path, PackageSource source, Manifest manifest)
        {
            var normalised = PathNormalizer.Normalize(path);
            if (seen.Add(normalised))
                targets.Add(new ScanTarget(name, normalised, source, manifest));
        }

        void AddFolder(PackageName name, string path, PackageSource source)
            => Add(name, path, source, ManifestReader.Read(Path.Combine(path, "manifest.json")));

        void AddCopy(PackageCopy copy) => Add(copy.Name, copy.Path, PackageSource.Library, copy.Manifest);

        IEnumerable<ClassifiedEntry> Where(Func<ClassifiedEntry, bool> predicate)
            => community.Where(predicate).OrderBy(e => e.Entry.Name, StringComparer.OrdinalIgnoreCase);

        // A real folder with a manifest is scanned where it is.
        foreach (var entry in Where(e => e.Entry.Kind == EntryKind.Directory && e.Entry.HasManifest))
            AddFolder(entry.Name, Path.Combine(communityPath, entry.Entry.Name), PackageSource.Community);

        // A link to a folder outside every Library is scanned where it points; a link into a Library copy is scanned once, as that copy, below.
        foreach (var entry in Where(e => e.Case == EntryCase.Other && e.Entry.IsLink && e.Entry.TargetExists && e.Entry.HasManifest))
        {
            if (entry.Entry.Target is { } target && index.FindByPath(target) is null)
                AddFolder(entry.Name, target, PackageSource.Community);
        }

        foreach (var entry in Where(e => e.Case == EntryCase.Linked))
        {
            if (entry.Package is { } copy)
                AddCopy(copy);
        }

        foreach (var copy in index.AllCopies)
            AddCopy(copy);

        foreach (var folder in simManaged.PackageFolders())
            AddFolder(new PackageName(Path.GetFileName(PathNormalizer.Normalize(folder))), folder, PackageSource.SimManaged);

        return targets;
    }
}
