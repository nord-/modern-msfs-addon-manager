using AddonManager.Core.Community;
using AddonManager.Core.Packages;
using static AddonManager.Core.Tests.TestData;

namespace AddonManager.Core.Tests.Community;

public class CommunityClassifierTests
{
    private static CommunityEntryInfo Link(string name, string target, bool exists = true, EntryKind kind = EntryKind.Junction)
        => new(name, kind, target, exists, exists);

    private static IReadOnlyList<ClassifiedEntry> Classify(IReadOnlyList<CommunityEntryInfo> entries, params PackageCopy[] copies)
        => CommunityClassifier.Classify(entries, new PackageIndex(copies, [SimAddons, Neofly]));

    [Fact]
    public void A_link_to_a_library_copy_is_linked_whatever_its_name()
    {
        var foo = Copy("foo");

        var e = Classify([Link("foo-linker", foo.Path)], foo).Single();

        Assert.Equal((EntryCase.Linked, "foo"), (e.Case, e.Package!.Name.Value));
    }

    [Fact]
    public void A_link_is_linked_regardless_of_case_and_trailing_backslash()
    {
        var copy = Copy("Asobo_C172sp_AS1000", @"C:\Sim\Addons\Aircraft\Asobo_C172sp_AS1000");

        var e = Classify([Link("asobo_c172sp_as1000", @"c:\sim\addons\aircraft\ASOBO_C172SP_AS1000\")], copy).Single();

        Assert.Equal(EntryCase.Linked, e.Case);
        Assert.Equal(copy, e.Package);
    }

    [Fact]
    public void Real_folders_files_junctions_outside_libraries_and_relative_targets_are_other()
    {
        var entries = new[]
        {
            new CommunityEntryInfo("folder", EntryKind.Directory, null, false, true),
            new CommunityEntryInfo("bare", EntryKind.Directory, null, false, false),
            new CommunityEntryInfo("file.txt", EntryKind.File, null, false, false),
            Link("sayintentions", @"C:\Users\user\AppData\Roaming\SayIntentionsAI\sayintentions"),
            Link("relative", @"..\Library\relative"),
            Link("guid", @"\\?\Volume{0b1c2d3e-0000-0000-0000-000000000000}\pkg", exists: false),
        };

        var result = Classify(entries);

        Assert.All(result, e =>
        {
            Assert.Equal(EntryCase.Other, e.Case);
            Assert.Null(e.Package);
        });
    }

    [Fact]
    public void A_junction_without_a_target_is_other()
        => Assert.Equal(EntryCase.Other, Classify([new CommunityEntryInfo("j", EntryKind.Junction, null, false, false)]).Single().Case);

    [Fact]
    public void A_symlink_is_other_even_into_a_library_copy_or_to_a_missing_target()
    {
        var foo = Copy("foo");

        var result = Classify(
            [Link("foo", foo.Path, kind: EntryKind.Symlink), Link("bar", @"E:\Gone\bar", exists: false, kind: EntryKind.Symlink)], foo);

        Assert.All(result, e =>
        {
            Assert.Equal(EntryCase.Other, e.Case);
            Assert.Null(e.Package);
        });
    }

    [Fact]
    public void A_link_whose_target_is_missing_is_broken_with_the_same_named_copy()
    {
        var foo = Copy("foo", @"D:\Lib\foo");

        var e = Classify([Link("foo", @"E:\Gone\foo", exists: false)], foo).Single();

        Assert.Equal(EntryCase.Broken, e.Case);
        Assert.Equal(@"D:\Lib\foo", e.Package!.Path);
    }

    [Fact]
    public void A_broken_link_without_a_same_named_copy_has_no_package()
    {
        var e = Classify([Link("gone", @"C:\Sim\Old\gone", exists: false)]).Single();

        Assert.Equal(EntryCase.Broken, e.Case);
        Assert.Null(e.Package);
    }

    [Fact]
    public void LinksTo_lists_every_link_to_a_packages_copies_by_entry_name()
    {
        var foo = Copy("foo");
        var bar = Copy("bar");
        var community = Classify([Link("zz-foo", foo.Path), Link("foo", foo.Path), Link("other", @"C:\Elsewhere\other")], foo, bar);

        Assert.Equal(["foo", "zz-foo"], CommunityLinks.LinksTo(community, new PackageName("foo")).Select(e => e.Entry.Name));
        Assert.True(CommunityLinks.IsOn(community, new PackageName("foo")));
        Assert.False(CommunityLinks.IsOn(community, new PackageName("bar")));
    }
}
