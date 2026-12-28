using AddonManager.Core.Cards;
using AddonManager.Core.Community;
using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using static AddonManager.Core.Tests.Content.ContentBuilder;

namespace AddonManager.Core.Tests.Cards;

/// <summary>
/// A small machine for tests: Libraries with copies and content, a Community folder, and the board input built from them.
/// Never name a member <c>Cards</c>: the namespace of that name shadows it in test code.
/// </summary>
internal sealed class World
{
    private readonly List<PackageCopy> copies = [];
    private readonly List<PackageContent> contents = [];
    private readonly List<CommunityEntryInfo> entries = [];
    private readonly List<LibraryRoot> unreachable = [];
    private readonly List<string> inaccessible = [];
    private readonly List<GsxProfile> profiles = [];

    /// <summary>The time every test card is created at.</summary>
    public static readonly DateTimeOffset Now = new(2026, 10, 30, 12, 0, 0, TimeSpan.Zero);

    public UserState State { get; } = new();

    /// <summary>
    /// Settles a completed scan, as the app does: remembers facts and places the Packages that qualify.
    /// Returns whether <see cref="Settlement.Apply"/> changed anything.
    /// </summary>
    public bool Place() => Settlement.Apply(State, Input(), Now);

    /// <summary>A card on <paramref name="section"/> holding the named Packages, which must be on no card yet.</summary>
    public CardRecord Group(Category section, params string[] names)
    {
        var card = State.NewCard(section, [], Now);
        foreach (var name in names)
        {
            State.SetCard(PackageKey.Folder(new PackageName(name)), card.Id);
        }

        return card;
    }

    /// <summary>A full airport record with a position.</summary>
    public static AirportRecord At(string code, string? name = null) => Rec(code, name, 59, 17);

    /// <summary>The sim's generic data: more codes than MaxAirportCodes, so no links, but still a source of positions.</summary>
    public void Generic(params string[] codes)
        => SimManaged(Scenery("fs-base", fullRecords:
            [.. codes.Concat(Enumerable.Range(0, ContentSettings.MaxAirportCodes + 1).Select(i => $"ZZ{i:00}")).Select(c => At(c))]));

    /// <summary>A Marketplace airport.</summary>
    public void Marketplace(string code, string name = "asobo-airport")
        => SimManaged(Scenery(name, creator: "Asobo", fullRecords: [At(code, "Arlanda")]));

    /// <summary>An add-on airport in the first Library.</summary>
    public PackageContent AddOn(string name, params string[] codes)
        => Add(Scenery(name, fullRecords: [.. codes.Select(c => At(c))]));

    /// <summary>Registers a Library.</summary>
    public LibraryRoot Library(string path)
    {
        var library = new LibraryRoot(path);
        State.Libraries.Add(library);
        return library;
    }

    /// <summary>Re-paths <paramref name="content"/> into a Library (the first one by default), adds the copy and the content, and returns the re-pathed content.</summary>
    public PackageContent Add(PackageContent content, string? folder = null, LibraryRoot? library = null)
    {
        library ??= State.Libraries[0];
        var path = Path.Combine(library.Path, folder ?? content.Name.Value);
        var placed = content with { Path = path, Source = PackageSource.Library };
        copies.Add(new PackageCopy(content.Name, path, library, content.Manifest));
        contents.Add(placed);
        return placed;
    }

    /// <summary>A junction named after the Package, pointing at its first copy: Community links to it.</summary>
    public void Linked(string name)
    {
        var copy = copies.First(c => c.Name == new PackageName(name));
        entries.Add(new CommunityEntryInfo(name, EntryKind.Junction, copy.Path, true, true));
    }

    /// <summary>A junction named <paramref name="name"/> to any target; it is classified like a real one (Linked, Other or, when its target is gone, Broken).</summary>
    public void LinkTo(string name, string target, bool targetExists = true)
        => entries.Add(new CommunityEntryInfo(name, EntryKind.Junction, target, targetExists, targetExists));

    public void SimManaged(PackageContent content)
        => contents.Add(content with { Path = @"C:\Sim\Official\" + content.Name.Value, Source = PackageSource.SimManaged });

    /// <summary>A real folder in Community: it holds the name, and is never touched.</summary>
    public void RealFolder(string name)
        => entries.Add(new CommunityEntryInfo(name, EntryKind.Directory, null, false, true));

    /// <summary>The Package's folder can't be read: its copy stays, but the scan produced no content for it.</summary>
    public void WithoutContent(string name) => contents.RemoveAll(c => c.Name == new PackageName(name));

    /// <summary>A later scan read the Package again: the content replaces the earlier one at the same copy path.</summary>
    public void Reread(PackageContent content)
    {
        var copy = copies.First(c => c.Name == content.Name);
        contents.RemoveAll(c => c.Name == content.Name);
        contents.Add(content with { Path = copy.Path, Source = PackageSource.Library });
    }

    public void Unreachable(LibraryRoot library) => unreachable.Add(library);

    /// <summary>Discovery could not read the folder: it goes to the index's inaccessible folders.</summary>
    public void Inaccessible(string folder) => inaccessible.Add(folder);

    /// <summary>Whether the GSX folder exists; false gives <c>BoardInput.GsxFolderFound</c> false.</summary>
    public bool GsxFolderFound { get; set; } = true;

    // Airports of the profiles below, known without a Package that would show as a built-in part.
    private readonly HashSet<AirportCode> profileAirports = [];

    /// <summary>A GSX profile file in the GSX folder. A 3-character code stays unknown unless the content names it.</summary>
    public void Profile(string name, string code, string? creator = null, bool knownAirport = true, bool off = false)
    {
        profiles.Add(new GsxProfile(new PackageName(name), Code(code), $@"C:\GSX\{name}.{(off ? "off" : "ini")}") { Creator = creator, Off = off });
        if (knownAirport && code.Length != 3)
        {
            profileAirports.Add(Code(code));
        }
    }

    /// <summary>A profile file whose name yields no ICAO code.</summary>
    public void ProfileWithoutCode(string name)
        => profiles.Add(new GsxProfile(new PackageName(name), default, $@"C:\GSX\{name}.ini"));

    /// <summary>The profile file was deleted.</summary>
    public void WithoutProfile(string name) => profiles.RemoveAll(p => p.Name == new PackageName(name));

    /// <summary>The Package vanished: its copies, content and Community entry are gone.</summary>
    public void Without(string name)
    {
        var package = new PackageName(name);
        copies.RemoveAll(c => c.Name == package);
        contents.RemoveAll(c => c.Name == package);

        // A vanished link target leaves a link whose target is gone (Broken); only a real folder disappears with its Package.
        for (var i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            if (!e.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (e.IsLink)
            {
                entries[i] = e with { TargetExists = false, HasManifest = false };
            }
            else if (e.Kind == EntryKind.Directory && e.HasManifest)
            {
                entries.RemoveAt(i--);
            }
        }
    }

    /// <summary>
    /// Analyses the contents with the current <c>State.Content</c> and cards (<c>Reanalyze</c>). Copies under an unreachable Library are not indexed, but
    /// their cached content stays, as in a real scan.
    /// </summary>
    public BoardInput Input(bool scanComplete = true)
    {
        bool Hidden(string path) => unreachable.Any(l => PathNormalizer.IsUnder(path, l.Path));

        // A Library that is no longer registered is not scanned, so its copies are not indexed.
        bool Registered(PackageCopy c) => State.Libraries.Any(l => PathNormalizer.AreEqual(l.Path, c.Library.Path));

        var index = new PackageIndex(copies.Where(c => !Hidden(c.Path) && Registered(c)), State.Libraries, unreachable, inaccessible);
        var community = CommunityClassifier.Classify(entries, index);

        var input = new BoardInput(index, community, [.. contents], ContentAnalyzer.Analyze(contents), scanComplete)
            .WithGsx(Gsx())
            .Reanalyze(State);
        var airports = input.Analysis.Airports.ToDictionary();
        foreach (var code in profileAirports)
        {
            airports.TryAdd(code, new Airport(code, null, null, false));
        }

        return input with { Analysis = input.Analysis with { Airports = airports } };
    }

    /// <summary>The GSX folder as one read of it would give it, so tests take the production path through <c>WithGsx</c>.</summary>
    private GsxFolderContent Gsx() => new(GsxFolderFound, [.. profiles]);
}
