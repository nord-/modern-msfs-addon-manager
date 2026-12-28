using AddonManager.Core.Community;
using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;
using AddonManager.Core.State;

namespace AddonManager.Core.Cards;

/// <summary>What the board is built from. <c>ScanComplete</c> is true only when <c>Contents</c> come from a completed content scan (rule A5).</summary>
public sealed record BoardInput(
    PackageIndex Index,
    IReadOnlyList<ClassifiedEntry> Community,
    IReadOnlyList<PackageContent> Contents,
    ContentAnalysis Analysis,
    bool ScanComplete)
{
    /// <summary>Normalised paths of Packages the scan could not read without errors (from <c>ContentScanResult.FailedPaths</c>).</summary>
    public IReadOnlySet<string> Failed { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Folders discovery could not read, from the index.</summary>
    public IReadOnlyList<string> Inaccessible => Index.Inaccessible;

    /// <summary>The Airport links the Packages' own content gives them: no card overrides, filtered like <see cref="AirportCatalog.RealLinks"/>. What the memo's ICAO codes come from. Empty unless the input was built by <see cref="Reanalyze"/>; settle and build boards only from a re-analysed input.</summary>
    public IReadOnlyList<AirportLink> OwnLinks { get; init; } = [];

    /// <summary>True for an input built by <see cref="Reanalyze"/>; <see cref="Settlement.Apply"/> refuses any other.</summary>
    public bool Reanalyzed { get; private init; }

    /// <summary>The profile files found in the GSX folder (<see cref="WithGsx"/>); <see cref="ProfileCatalog"/> decides which of them are Packages.</summary>
    public IReadOnlyList<GsxProfile> Profiles { get; init; } = [];

    /// <summary>False when the GSX folder does not exist: there are no profiles (spec 8).</summary>
    public bool GsxFolderFound { get; init; } = true;

    /// <summary>The same input with one read of the GSX folder. Every board takes the folder this way (plan 4, D2).</summary>
    public BoardInput WithGsx(GsxFolderContent gsx)
        => this with
        {
            Profiles = gsx.Profiles,
            GsxFolderFound = gsx.Found,
        };

    /// <summary>The same scan seen with a shorter Library list, so a removed Library goes without a new scan (spec 3.1).</summary>
    public BoardInput WithLibraries(IReadOnlyList<LibraryRoot> libraries)
    {
        bool Listed(LibraryRoot root) => libraries.Any(l => PathNormalizer.AreEqual(l.Path, root.Path));
        // From the index, not from the new list, so a Library the scan skipped stays out.
        List<LibraryRoot> kept = [.. Index.Libraries.Where(Listed)];
        bool Held(string path) => LibraryRoots.Innermost(kept, path) is not null;

        return this with
        {
            Index = new PackageIndex(
                Index.AllCopies.Where(c => Held(c.Path)).Select(c => c with { Library = LibraryRoots.Innermost(kept, c.Path)! }),
                kept,
                [.. Index.Unreachable.Where(Listed)],
                [.. Index.Inaccessible.Where(Held)]),
        };
    }

    /// <summary>The same scan with some Packages as they are now (#47). A copy in a Library that was removed meanwhile stays out.</summary>
    public BoardInput WithReread(PackageReread reread)
    {
        var paths = StringComparer.OrdinalIgnoreCase;
        var looked = reread.Looked.Select(c => PathNormalizer.Normalize(c.Path)).ToHashSet(paths);
        var read = reread.Content.Contents.ToDictionary(c => PathNormalizer.Normalize(c.Path), paths);
        bool Untouched(string path) => !looked.Contains(PathNormalizer.Normalize(path));

        return this with
        {
            Index = new PackageIndex(
                Index.AllCopies.Where(c => Untouched(c.Path))
                    .Concat(reread.Found.Where(c => Index.Libraries.Any(l => PathNormalizer.AreEqual(l.Path, c.Library.Path)))),
                Index.Libraries,
                Index.Unreachable,
                Index.Inaccessible),
            // Each keeps its place: the contents are in the order the sim loads them.
            Contents = [.. Contents
                .Where(c => Untouched(c.Path) || read.ContainsKey(PathNormalizer.Normalize(c.Path)))
                .Select(c => read.GetValueOrDefault(PathNormalizer.Normalize(c.Path), c))
                .Concat(reread.Content.Contents)
                .DistinctBy(c => PathNormalizer.Normalize(c.Path), paths)],
            Failed = Failed.Where(Untouched).Concat(reread.Content.FailedPaths).ToHashSet(paths),
        };
    }

    /// <summary>True when the Package at <paramref name="path"/> was read completely, so its facts may be stored (rule R3).</summary>
    public bool IsSettled(string path)
    {
        var normalized = PathNormalizer.Normalize(path);
        return !Failed.Contains(normalized);
    }

    public static BoardInput WithoutContent(PackageIndex index, IReadOnlyList<ClassifiedEntry> community)
        => new(index, community, [], ContentAnalyzer.Analyze([]), false);

    /// <summary>The same contents analysed with the current cards, so the board always reflects them (<see cref="CardLinks"/>).</summary>
    public BoardInput Reanalyze(UserState state)
        => this with
        {
            Analysis = ContentAnalyzer.Analyze(Contents, CardLinks.Overrides(state), CardLinks.Remembered(state, Contents)),
            OwnLinks = [.. AirportCatalog.RealLinks(AirportLinker.Link(Contents, AirportLinkOverrides.None)).SelectMany(g => g)],
            Reanalyzed = true,
        };
}
