using AddonManager.Core.Packages;

namespace AddonManager.Core.Community;

/// <summary>The three things a Community entry can be to the app (rework spec section 5).</summary>
public enum EntryCase
{
    /// <summary>A junction to a copy in a Library, whichever tool made it and whatever its name.</summary>
    Linked,

    /// <summary>Anything else: shown as it is, never touched.</summary>
    Other,

    /// <summary>A junction whose target is gone.</summary>
    Broken,
}

/// <param name="Package">Linked: the copy the link points to. Broken: the first copy of the entry's name, or <c>null</c> when there is none. Other: <c>null</c>.</param>
public sealed record ClassifiedEntry(CommunityEntryInfo Entry, EntryCase Case, PackageCopy? Package)
{
    public PackageName Name => new(Entry.Name);
}

/// <summary>Classifies Community entries against the Libraries at every read; nothing about Community is stored (rule 59, spec 5).</summary>
public static class CommunityClassifier
{
    public static IReadOnlyList<ClassifiedEntry> Classify(IReadOnlyList<CommunityEntryInfo> entries, PackageIndex index)
        => entries.Select(e => Classify(e, index)).ToList();

    private static ClassifiedEntry Classify(CommunityEntryInfo e, PackageIndex index)
    {
        // Only a junction can be ours to change; a symlink, folder or file is never touched, whatever it points to.
        if (e.Kind != EntryKind.Junction || e.Target is null || !IsDriveOrUncPath(e.Target))
            return new(e, EntryCase.Other, null);

        if (!e.TargetExists)
        {
            var found = index.CopiesOf(new PackageName(e.Name));
            return new(e, EntryCase.Broken, found.Count > 0 ? found[0] : null);
        }

        var copy = index.FindByPath(e.Target);
        return copy is not null ? new(e, EntryCase.Linked, copy) : new(e, EntryCase.Other, null);
    }

    private static bool IsDriveOrUncPath(string path)
        => (path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] == '\\')
           || (path.StartsWith(@"\\", StringComparison.Ordinal) && !path.StartsWith(@"\\?\", StringComparison.Ordinal));
}
