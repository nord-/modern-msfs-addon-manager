using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using static AddonManager.Core.Tests.Content.ContentBuilder;

namespace AddonManager.Core.Tests.Cards;

public sealed class PackageCatalogTests
{
    private const string SimAddons = @"C:\Sim\Addons";

    private static World WorldWithLibrary(params Category[] sections)
    {
        var w = new World();
        w.Library(SimAddons, sections);
        return w;
    }

    private static IReadOnlyDictionary<PackageName, PackageSummary> Packages(World w) => PackageCatalog.Build(w.State, w.Input());

    private static bool Remember(World w) => PackageCatalog.Remember(w.State, Packages(w), w.Input());

    private static PackageSummary Of(IReadOnlyDictionary<PackageName, PackageSummary> packages, string name) => packages[new PackageName(name)];

    private static void Place(World w, params string[] names)
        => w.Group(Category.Scenery, CardTab.Landscapes, names);

    [Fact]
    public void A_library_package_with_content_is_found_with_its_facts()
    {
        var w = WorldWithLibrary(Category.Scenery);
        w.Add(Scenery("eham-x", ["EHAM"]));

        var s = Of(Packages(w), "eham-x");

        Assert.Equal(Presence.Found, s.Presence);
        Assert.Equal(PackageSource.Library, s.Source);
        Assert.Equal(LockReason.None, s.Lock);
        Assert.Equal(Category.Scenery, s.Section);
        Assert.Equal([Code("EHAM")], s.Codes);
        Assert.Equal([Category.Scenery], s.LibrarySections);
        Assert.True(s.HasContent);
        Assert.Equal(new LibraryRoot(SimAddons, LibraryRoot.AllSections), s.Library);
        Assert.Equal([Path.Combine(SimAddons, "eham-x")], s.Copies);
    }

    [Fact]
    public void The_shown_library_of_a_nested_package_is_the_innermost()
    {
        var w = new World();
        w.Library(SimAddons);
        var inner = w.Library(Path.Combine(SimAddons, "Scenery"), Category.Scenery);
        w.Add(Scenery("eham-x", ["EHAM"]), library: inner);

        Assert.Equal(inner, Of(Packages(w), "eham-x").Library);
    }

    [Fact]
    public void A_package_without_content_is_found_with_its_provisional_category()
    {
        var w = WorldWithLibrary();
        w.Add(Build("ac-x", "AIRCRAFT"));

        var s = Of(PackageCatalog.Build(w.State, w.Input() with { Contents = [] }), "ac-x");

        Assert.Equal(Presence.Found, s.Presence);
        Assert.False(s.HasContent);
        Assert.Equal(Category.Aircraft, s.Section);
        Assert.Empty(s.Codes);
    }

    [Fact]
    public void Sim_managed_content_is_never_a_package()
    {
        var w = WorldWithLibrary();
        w.SimManaged(Scenery("fs-base-x", ["EHAM"]));

        Assert.Empty(Packages(w));
    }

    [Fact]
    public void A_vanished_package_is_not_found_with_its_remembered_facts()
    {
        var w = WorldWithLibrary(Category.Scenery);
        w.Add(Scenery("eham-x", ["EHAM"], title: "Schiphol"));
        Place(w, "eham-x");
        Assert.True(Remember(w));

        w.Without("eham-x");
        var s = Of(Packages(w), "eham-x");

        Assert.Equal(Presence.NotFound, s.Presence);
        Assert.False(s.HasContent);
        Assert.Equal("Schiphol", s.DisplayName);
        Assert.Equal(Category.Scenery, s.Section);
        Assert.Equal([Code("EHAM")], s.Codes);
        Assert.Equal([Category.Scenery], s.LibrarySections);
        Assert.Equal(Path.Combine(SimAddons, "eham-x"), s.Path);
    }

    [Fact]
    public void A_package_last_seen_under_no_registered_library_is_left_out()
    {
        var w = WorldWithLibrary();
        w.Add(Scenery("x"));
        Remember(w);

        w.Without("x");
        w.State.Libraries.Clear();

        Assert.Empty(Packages(w));
    }

    [Fact]
    public void A_package_found_again_at_a_new_path_is_found_there()
    {
        var w = new World();
        var a = w.Library(SimAddons);
        var b = w.Library(@"C:\Sim\Other");
        w.Add(Scenery("x"), library: a);
        Remember(w);

        w.Without("x");
        var recreated = w.Add(Scenery("x"), library: b);
        var s = Of(Packages(w), "x");

        Assert.Equal(Presence.Found, s.Presence);
        Assert.Equal(recreated.Path, s.Path);
        Assert.Equal([recreated.Path], s.Copies);
    }

    [Fact]
    public void Library_sections_come_from_the_current_state()
    {
        var w = WorldWithLibrary(Category.Scenery);
        w.Add(Scenery("x"));
        var input = w.Input();

        w.State.Libraries[0] = new LibraryRoot(SimAddons, [Category.Aircraft, Category.Scenery]);
        var s = Of(PackageCatalog.Build(w.State, input), "x");

        Assert.Equal([Category.Scenery, Category.Aircraft], s.LibrarySections);
    }

    [Fact]
    public void A_package_on_a_card_without_content_keeps_its_memo_facts()
    {
        var w = WorldWithLibrary();
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.Add(Aircraft("ac-x", [("a320", null)]));
        Place(w, "eham-x", "ac-x");
        Remember(w);

        var input = w.Input();
        var packages = PackageCatalog.Build(w.State, input with { Contents = [] });

        var scenery = Of(packages, "eham-x");
        Assert.Equal(Presence.Found, scenery.Presence);
        Assert.False(scenery.HasContent);
        Assert.Equal(Category.Scenery, scenery.Section);
        Assert.Equal([Code("EHAM")], scenery.Codes);

        var aircraft = Of(packages, "ac-x");
        Assert.Equal(Category.Aircraft, aircraft.Section);
        Assert.Equal(["a320"], aircraft.Containers);
        Assert.Equal(AircraftRole.Provider, aircraft.Role);
    }

    [Fact]
    public void A_package_with_several_icao_codes_lists_them_sorted()
    {
        var w = WorldWithLibrary();
        w.Add(Scenery("yq05-airstrip", ["YQ05", "YMUZ"]));

        var s = Of(Packages(w), "yq05-airstrip");

        Assert.Equal([Code("YMUZ"), Code("YQ05")], s.Codes);
    }

    [Fact]
    public void Excluded_packages_have_no_codes()
    {
        var w = WorldWithLibrary();
        w.Add(Scenery("navigraph-navdata", Enumerable.Range(0, 20).Select(i => $"AB{i:00}").ToArray()));

        Assert.Empty(Of(Packages(w), "navigraph-navdata").Codes);
    }

    [Fact]
    public void Remember_reports_whether_anything_changed()
    {
        var w = WorldWithLibrary();
        var content = w.Add(Scenery("eham-x", ["EHAM"]));

        Assert.True(Remember(w));
        Assert.False(Remember(w));

        w.Without("eham-x");
        w.Add(content with { ThumbnailPath = @"C:\t.png" });
        Assert.True(Remember(w));
        Assert.Equal(@"C:\t.png", w.State.Packages[new PackageName("eham-x")].Memo!.ThumbnailPath);
    }

    [Fact]
    public void The_memo_keeps_the_packages_own_icao_codes_whatever_the_card_says()
    {
        var w = WorldWithLibrary(Category.Scenery);
        w.Add(Scenery("x", fullRecords: [Rec("EHAM", "Schiphol"), Rec("EHLE", "Lelystad")]));
        var card = w.Group(Category.Scenery, CardTab.Landscapes, "x");
        card.AddCode(Code("EHAM"));
        card.AddCode(Code("EHRD"));
        card.RemoveCode(Code("EHLE"));

        w.Place();

        var memo = Assert.IsType<PackageMemo>(w.State.Packages[new PackageName("x")].Memo);
        Assert.Equal([Code("EHAM"), Code("EHLE")], memo.Codes);
        Assert.Equal([Code("EHAM"), Code("EHLE")], memo.Airports.Select(a => a.Code));
        var s = Of(Packages(w), "x");
        Assert.Equal([Code("EHAM"), Code("EHRD")], s.Codes);
        Assert.Equal([Code("EHAM"), Code("EHLE")], s.OwnCodes);
    }

    private static PackageMemo MemoAt(string path)
        => new(path, PackageSource.Library, "Gone", "SCENERY", null, null, [Code("EHAM")], [], AircraftRole.None, []);

    [Fact]
    public void A_carded_package_that_is_gone_is_not_found()
    {
        var w = new World();
        w.Library(@"D:\Lib", Category.Scenery);
        w.State.Packages[new PackageName("foo")] = new PackageState { Memo = MemoAt(@"D:\Lib\foo") };
        w.Group(Category.Scenery, CardTab.Landscapes, "foo");

        var s = Of(Packages(w), "foo");

        Assert.Equal((Presence.NotFound, LockReason.None, @"D:\Lib\foo"), (s.Presence, s.Lock, s.Path));
        Assert.False(s.HasContent);
        Assert.Equal([Code("EHAM")], s.Codes);
    }

    [Fact]
    public void The_package_uses_the_copy_community_links_to()
    {
        var w = new World();
        var a = w.Library(@"D:\A", Category.Scenery);
        var b = w.Library(@"D:\B", Category.Scenery);
        w.Add(Scenery("foo"), library: a);
        var onB = w.Add(Scenery("foo"), library: b);
        w.LinkTo("foo", onB.Path);

        var s = Of(Packages(w), "foo");

        Assert.Equal(Presence.Found, s.Presence);
        Assert.Equal(@"D:\B\foo", s.Path);
        Assert.Equal(b, s.Library);
        Assert.Equal([@"D:\A\foo", @"D:\B\foo"], s.Copies);
    }

    [Fact]
    public void A_carded_package_in_an_inaccessible_folder_is_not_found()
    {
        var w = new World();
        w.Library(SimAddons, Category.Scenery);
        var locked = Path.Combine(SimAddons, "Locked");
        w.State.Packages[new PackageName("x")] = new PackageState { Memo = MemoAt(Path.Combine(locked, "x")) };
        w.Group(Category.Scenery, CardTab.Landscapes, "x");
        w.Inaccessible(locked);

        var s = Of(Packages(w), "x");

        Assert.Equal(Presence.NotFound, s.Presence);
        Assert.Equal(Path.Combine(locked, "x"), s.Path);
        Assert.Equal(Category.Scenery, s.Section);
        Assert.Equal([Code("EHAM")], s.Codes);
    }

    [Fact]
    public void The_section_follows_the_content_at_every_read()
    {
        var w = WorldWithLibrary();
        w.Add(Build("x", "MISC"));
        Assert.Equal(Category.Other, Of(Packages(w), "x").Section);

        w.Reread(Scenery("x", ["EHAM"]));

        Assert.Equal(Category.Scenery, Of(Packages(w), "x").Section);
    }

    [Fact]
    public void A_scenery_package_without_bgl_files_is_scenery()
    {
        var w = WorldWithLibrary();
        w.Add(Scenery("x", hasBgl: false));

        var s = Of(Packages(w), "x");

        Assert.True(s.HasContent);
        Assert.Equal(Category.Scenery, s.Section);
    }

    [Fact]
    public void Reanalyze_uses_the_current_cards()
    {
        var w = WorldWithLibrary();
        w.Add(Scenery("grancanaria"));
        var input = w.Input();

        w.Group(Category.Scenery, CardTab.Airports, "grancanaria").AddCode(Code("GCLP"));
        var s = Of(PackageCatalog.Build(w.State, input.Reanalyze(w.State)), "grancanaria");

        Assert.Equal([Code("GCLP")], s.Codes);
    }
}
