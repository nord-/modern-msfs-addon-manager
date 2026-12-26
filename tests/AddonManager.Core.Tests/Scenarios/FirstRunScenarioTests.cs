using AddonManager.Core.Community;
using AddonManager.Core.Packages;

namespace AddonManager.Core.Tests.Scenarios;

/// <summary>First run against a sanitised copy of Rickard's Community and Library tree (2026-10).</summary>
public class FirstRunScenarioTests
{
    private static readonly LibraryRoot[] Libraries =
    [
        new(@"C:\Sim\Addons"), new(@"C:\Sim\FSDT Addon Manager\MSFS"),
        new(@"C:\Sim\Neofly\addons"), new(@"C:\Sim\Orbx Library\msfs"),
    ];

    private readonly (IReadOnlyList<CommunityEntryInfo> Community, IReadOnlyList<PackageCopy> Packages) f
        = FixtureLoader.Load("rickard-2026-10");

    private readonly PackageIndex index;

    public FirstRunScenarioTests() => index = new PackageIndex(f.Packages, Libraries);

    private string? CommunityTarget(string name)
        => f.Community.SingleOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase))?.Target;

    [Fact]
    public void Classifies_the_real_community()
    {
        var counts = CommunityClassifier.Classify(f.Community, index).GroupBy(e => e.Case).ToDictionary(g => g.Key, g => g.Count());

        // 95 junctions into the Libraries are Linked; the 19 real folders, the 3 symlinks (never touched, even when broken) and the 1 file are Other.
        Assert.Equal(95, counts[EntryCase.Linked]);
        Assert.Equal(23, counts[EntryCase.Other]);
        Assert.False(counts.ContainsKey(EntryCase.Broken));
        Assert.Equal(118, f.Community.Count);
    }

    [Fact]
    public void Finds_the_four_neofly_duplicate_copies_with_the_neofly_copy_active()
    {
        var dupes = index.Names.Where(index.IsDuplicateCopy).Select(n => n.Value).Order(StringComparer.OrdinalIgnoreCase).ToList();

        Assert.Equal(["bagolu-c152-neoflybannertow", "neofly-neofly-cargo", "neofly-neofly-objects", "neofly-neofly-smokes"], dupes, StringComparer.OrdinalIgnoreCase);
        Assert.All(dupes, d => Assert.StartsWith(@"C:\Sim\Neofly\addons",
            ActiveCopySelector.Select(new(d), index, CommunityTarget(d), null)!.Path, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Fixture_packages_per_root_match_the_export()
    {
        var perRoot = f.Packages.GroupBy(p => p.Library.Path).ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        Assert.Equal(228, perRoot[@"C:\Sim\Addons"]);
        Assert.Equal(12, perRoot[@"C:\Sim\Orbx Library\msfs"]);
        Assert.Equal(4, perRoot[@"C:\Sim\FSDT Addon Manager\MSFS"]);
        Assert.Equal(5, perRoot[@"C:\Sim\Neofly\addons"]);
    }

    [Fact]
    public void Linked_from_other_folders_on_rickards_machine()
    {
        var rows = LinkedFolders.Of(f.Community, [@"C:\Sim\Addons"]);

        // Neofly and 11 Orbx products; FSDT is never shown and the SayIntentions symlinks are not counted.
        Assert.Equal(12, rows.Count);
        Assert.Contains(new LinkedFolder(@"C:\Sim\Neofly\addons", 4), rows);
        Assert.DoesNotContain(rows, r => r.Folder.Contains("FSDT", StringComparison.OrdinalIgnoreCase));
        Assert.Equal([new LinkedFolder(@"C:\Sim\Neofly\addons", 4)], LinkedFolders.Of(f.Community, [@"C:\Sim\Addons", @"C:\Sim\Orbx Library\msfs"]));
    }
}
