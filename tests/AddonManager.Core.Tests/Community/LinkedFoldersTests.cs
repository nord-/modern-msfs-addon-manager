using AddonManager.Core.Community;

namespace AddonManager.Core.Tests.Community;

public class LinkedFoldersTests
{
    private static CommunityEntryInfo Junction(string name, string target)
        => new(name, EntryKind.Junction, target, true, true);

    [Fact]
    public void Junctions_outside_every_library_group_by_the_folder_that_holds_their_target()
    {
        CommunityEntryInfo[] community = [Junction("c", @"D:\Other\c"), Junction("a", @"D:\Neo\addons\a"), Junction("b", @"d:\neo\addons\b")];

        var rows = LinkedFolders.Of(community, []);

        Assert.Equal([@"D:\Neo\addons", @"D:\Other"], rows.Select(r => r.Folder), StringComparer.OrdinalIgnoreCase);
        Assert.Equal([2, 1], rows.Select(r => r.Count));
    }

    [Fact]
    public void A_target_under_any_listed_library_is_not_shown()
        => Assert.Empty(LinkedFolders.Of([Junction("a", @"D:\Neo\addons\a")], [@"D:\Neo\"]));

    [Fact]
    public void Symlinks_broken_links_folders_and_targets_without_manifest_are_not_counted()
    {
        CommunityEntryInfo[] community =
        [
            new("s", EntryKind.Symlink, @"D:\S\s", true, true),
            new("broken", EntryKind.Junction, @"D:\B\broken", false, false),
            new("plain", EntryKind.Directory, null, false, true),
            new("nomanifest", EntryKind.Junction, @"D:\N\nomanifest", true, false),
        ];

        Assert.Empty(LinkedFolders.Of(community, []));
    }

    [Theory]
    [InlineData(@"C:\Sim\FSDT Addon Manager\MSFS\gsx")]
    [InlineData(@"C:\Sim\fsdt addon manager\msfs\sub\gsx")]
    public void The_fsdt_folder_is_never_shown(string target)
        => Assert.Empty(LinkedFolders.Of([Junction("gsx", target)], []));

    [Fact]
    public void A_target_under_a_drive_root_groups_under_the_root()
        => Assert.Equal([new LinkedFolder(@"D:\", 1)], LinkedFolders.Of([Junction("a", @"D:\Addon")], []));
}
