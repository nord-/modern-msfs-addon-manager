using AddonManager.Core.Cards;
using AddonManager.Core.Community;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using static AddonManager.Core.Tests.Content.ContentBuilder;

namespace AddonManager.Core.Tests.Cards;

public sealed class CardStatusTests
{
    private static World NewWorld()
    {
        var w = new World();
        w.Library(@"C:\Sim\Addons");
        return w;
    }

    /// <summary>Places the Packages that are on no card yet, then builds the board.</summary>
    private static Board Wall(World w, bool place = true, bool scanComplete = true)
    {
        if (place)
        {
            w.Place();
        }

        return BoardBuilder.Build(w.State, w.Input(scanComplete));
    }

    private static CardRecord Manual(World w, params string[] names) => w.Group(Category.Scenery, CardTab.Landscapes, names);

    private static PackageName Name(string name) => new(name);

    private static Card CardOf(Board b, string name) => Assert.IsType<Card>(b.CardOf(PackageKey.Folder(Name(name))));

    private static CardPackage PackageOf(Board b, string name) => CardOf(b, name).Packages.Single(p => p.Name == Name(name));

    private static PackageContent Titled(PackageContent content, string title) => content with { Manifest = new Manifest(title, null, content.Manifest.ContentType, null, []) };

    // ---- state ----

    [Theory]
    [InlineData(true, true, CardState.On)]
    [InlineData(false, false, CardState.Off)]
    [InlineData(true, false, CardState.Mixed)]
    public void State_follows_the_links_in_community(bool a, bool b, CardState expected)
    {
        var w = NewWorld();
        w.Add(Scenery("pkg-a", ["EHAM"]));
        w.Add(Scenery("pkg-b", ["EHAM"]));
        Manual(w, "pkg-a", "pkg-b");
        if (a)
        {
            w.Linked("pkg-a");
        }

        if (b)
        {
            w.Linked("pkg-b");
        }

        var card = Assert.Single(Wall(w).Cards);

        Assert.Equal(expected, card.State);
        Assert.Equal([a, b], card.Packages.Select(p => p.On));
        Assert.All(card.Packages, p => Assert.True(p.CanSwitch));
    }

    [Fact]
    public void A_not_found_package_is_off_does_not_count_and_cannot_be_switched()
    {
        var w = NewWorld();
        w.Add(Scenery("pkg-m", ["EHAM"]));
        w.Linked("pkg-m");
        Manual(w, "pkg-m");
        Wall(w);

        w.Without("pkg-m");
        var board = BoardBuilder.Build(w.State, w.Input());

        var notFound = PackageOf(board, "pkg-m");
        Assert.False(notFound.On);
        Assert.False(notFound.CanSwitch);
        Assert.Equal(@"Not found — C:\Sim\Addons\pkg-m is gone", notFound.DisabledReason);
        Assert.Equal(CardState.Locked, CardOf(board, "pkg-m").State);
    }

    [Fact]
    public void A_package_is_on_when_any_link_points_to_its_copy()
    {
        var w = NewWorld();
        var copy = w.Add(Scenery("foo", ["EHAM"]));
        w.LinkTo("foo-linker", copy.Path);
        Manual(w, "foo");

        var card = CardOf(Wall(w), "foo");

        Assert.True(Assert.Single(card.Packages).On);
        Assert.Equal(CardState.On, card.State);
        Assert.True(CardSwitch.IsOn(card));
    }

    [Fact]
    public void A_taken_name_is_switchable_and_off()
    {
        var w = NewWorld();
        w.Add(Scenery("foo", ["EHAM"]));
        w.RealFolder("foo");
        Manual(w, "foo");

        var board = Wall(w);

        var package = PackageOf(board, "foo");
        Assert.True(package.CanSwitch);
        Assert.False(package.On);
        Assert.Null(package.DisabledReason);
        Assert.Equal(CardState.Off, CardOf(board, "foo").State);
    }

    [Fact]
    public void A_broken_link_counts_as_off()
    {
        var w = NewWorld();
        w.Add(Scenery("foo", ["EHAM"]));
        w.LinkTo("foo", @"E:\Gone\foo", targetExists: false);
        Manual(w, "foo");

        var package = PackageOf(Wall(w), "foo");

        Assert.False(package.On);
        Assert.True(package.CanSwitch);
    }

    // ---- built-in parts ----

    [Fact]
    public void A_sim_managed_airport_attaches_to_the_card_anchored_to_its_code()
    {
        var w = NewWorld();
        w.SimManaged(Titled(Scenery("asobo-airport-eham", fullRecords: [Rec("EHAM", "Schiphol")]), "Schiphol (built-in)"));
        w.Add(Scenery("eham-x", ["EHAM"]));

        var card = Assert.Single(Wall(w).Cards);

        var part = Assert.Single(card.BuiltIns);
        Assert.Equal(Name("asobo-airport-eham"), part.Name);
        Assert.Equal("Schiphol (built-in)", part.DisplayName);
        Assert.Equal(Code("EHAM"), part.Code);
        Assert.Null(part.Container);
    }

    [Fact]
    public void A_card_package_carries_the_manifest_creator()
    {
        var w = NewWorld();
        w.Add(Scenery("pkg-a", ["EHAM"], creator: "Drzewiecki Design"));

        var card = Assert.Single(Wall(w).Cards);

        Assert.Equal("Drzewiecki Design", card.Packages[0].Creator);
    }

    [Fact]
    public void A_built_in_part_carries_its_manifest_creator_and_version()
    {
        var w = NewWorld();
        var builtIn = Scenery("microsoft-airport-eham", ["EHAM"], source: PackageSource.SimManaged, creator: "Microsoft");
        w.SimManaged(builtIn with { Manifest = builtIn.Manifest with { PackageVersion = "1.2.3" } });
        w.Add(Scenery("eham-x", ["EHAM"]));

        var card = Assert.Single(Wall(w).Cards);

        Assert.Equal("Microsoft", card.BuiltIns[0].Creator);
        Assert.Equal("1.2.3", card.BuiltIns[0].Version);
    }

    [Fact]
    public void A_built_in_airport_attaches_to_every_scenery_card_with_its_icao_code()
    {
        var w = NewWorld();
        w.SimManaged(Scenery("asobo-airport-fegk", ["FEGK"]));
        w.Add(Scenery("bb-demo", ["FEGK", "FEXX"]));
        w.Add(Scenery("aa-demo", ["FEGK", "FEFA"]));
        w.Add(Scenery("cc-other", ["FEGK"]));
        w.Group(Category.Other, CardTab.Other, "cc-other");

        var board = Wall(w);

        Assert.Equal(3, board.Cards.Count);
        Assert.Equal(Name("asobo-airport-fegk"), Assert.Single(CardOf(board, "aa-demo").BuiltIns).Name);
        Assert.Equal(Name("asobo-airport-fegk"), Assert.Single(CardOf(board, "bb-demo").BuiltIns).Name);
        Assert.Empty(CardOf(board, "cc-other").BuiltIns);
    }

    [Fact]
    public void A_card_of_only_an_attached_package_shows_and_is_named_after_the_built_in_aircraft()
    {
        var w = NewWorld();
        w.SimManaged(Titled(Aircraft("Asobo_C152", [("C152", null)], source: PackageSource.SimManaged), "Asobo C152"));
        w.Add(Aircraft("simflight-C152-interior-navtablet", airplaneFolders: ["C152"]));

        var card = Assert.Single(Wall(w).Cards);

        Assert.Equal(AircraftRole.Attached, card.Packages.Single().Role);
        Assert.Equal("Asobo C152", card.Name);
        Assert.Equal([Name("Asobo_C152")], card.BuiltIns.Select(b => b.Name));
    }

    [Fact]
    public void A_built_in_aircraft_part_attaches_to_every_aircraft_card_whose_packages_provide_or_repaint_its_container()
    {
        var w = NewWorld();
        w.SimManaged(Aircraft("Asobo_C152", [("C152", null)], source: PackageSource.SimManaged));
        w.Add(Aircraft("c152-livery", [("C152_Blue", "C152")]));
        w.Add(Aircraft("c152-mod", [("C152", null)]), "mod");
        w.Add(Aircraft("c152-other", [("C152_Red", "C152")]));
        w.Group(Category.Aircraft, CardTab.Aircraft, "c152-livery");
        w.Group(Category.Aircraft, CardTab.Aircraft, "c152-mod");
        w.Group(Category.Other, CardTab.Other, "c152-other");

        var board = Wall(w);

        Assert.Equal([Name("Asobo_C152")], CardOf(board, "c152-livery").BuiltIns.Select(b => b.Name));
        Assert.Equal([Name("Asobo_C152")], CardOf(board, "c152-mod").BuiltIns.Select(b => b.Name));
        Assert.Empty(CardOf(board, "c152-other").BuiltIns);
    }

    [Fact]
    public void A_built_in_airport_without_a_user_card_gives_no_card()
    {
        var w = NewWorld();
        w.SimManaged(Scenery("asobo-airport-eham", ["EHAM"]));

        var board = Wall(w);

        Assert.Empty(board.Cards);
    }

    [Fact]
    public void A_sim_managed_base_and_its_liveries_attach_to_the_aircraft_card()
    {
        var w = NewWorld();
        w.SimManaged(Titled(Aircraft("Asobo_C152", [("C152", null)], source: PackageSource.SimManaged), "Asobo C152"));
        w.SimManaged(Aircraft("Asobo_C152_Liv", [("C152_Red", "C152")], source: PackageSource.SimManaged));
        w.Add(Aircraft("c152-livery", [("C152_Blue", "C152")]));

        var card = Assert.Single(Wall(w).Cards);

        Assert.Equal(
            [(Name("Asobo_C152"), AircraftRole.LockedBase, "C152"), (Name("Asobo_C152_Liv"), AircraftRole.Livery, "C152")],
            card.BuiltIns.Select(b => (b.Name, b.Role, b.Container)));
        Assert.All(card.BuiltIns, b => Assert.Null(b.Code));
    }

    [Fact]
    public void Sim_managed_liveries_alone_never_make_a_card()
    {
        var w = NewWorld();
        w.SimManaged(Aircraft("Asobo_C152", [("C152", null)], source: PackageSource.SimManaged));
        w.SimManaged(Aircraft("Asobo_C152_Liv", [("C152_Red", "C152")], source: PackageSource.SimManaged));

        var board = Wall(w);

        Assert.Empty(board.Cards);
    }

    // ---- warnings and banner ----

    [Fact]
    public void Duplicate_copy_when_a_name_has_two_library_copies()
    {
        var w = NewWorld();
        w.Add(Scenery("dc", ["EHAM"]), "f1");
        w.Add(Scenery("dc", ["EHAM"]), "f2");

        var card = Assert.Single(Wall(w).Cards);

        Assert.Equal([new CardWarning(WarningKind.DuplicateCopy, Name("dc"))], card.Warnings);
    }

    // ---- Not found, Library not found, Unreadable (spec 6.1, 6.3, 6.7, 10) ----

    [Fact]
    public void A_package_whose_library_answers_but_whose_folder_is_gone_is_not_found_on_its_card()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", ["EHAM"], title: "Schiphol"));
        Manual(w, "eham-x").Name = "My Schiphol";
        Wall(w);

        w.Without("eham-x");
        var board = BoardBuilder.Build(w.State, w.Input());

        var card = Assert.Single(board.Cards);
        Assert.Equal("My Schiphol", card.Name);
        var package = Assert.Single(card.Packages);
        Assert.Equal(Presence.NotFound, package.Presence);
        Assert.Equal("Schiphol", package.DisplayName);
        Assert.False(package.On);
        Assert.False(package.CanSwitch);
        Assert.True(package.Removable);
        Assert.Equal([new CardWarning(WarningKind.NotFound, Name("eham-x"))], card.Warnings);
        Assert.NotNull(w.State.Packages[Name("eham-x")].Memo);
    }

    [Fact]
    public void A_renamed_update_joins_the_card_and_the_old_package_is_not_found_there()
    {
        var w = new World();
        w.Library(@"C:\Sim\Addons", Category.Scenery);
        w.Add(Scenery("orbx-eham-1-3", ["EHAM"], title: "OrbX EHAM 1.3"));
        w.Place();
        var record = Assert.Single(w.State.Cards);
        record.Name = "My Schiphol";
        record.AddCode(Code("EHRD"));
        record.RemoveCode(Code("EHLE"));

        w.Without("orbx-eham-1-3");
        w.Add(Scenery("orbx-eham-1-5", ["EHAM"], title: "OrbX EHAM 1.5"));
        w.Place();
        var board = BoardBuilder.Build(w.State, w.Input());

        var card = Assert.Single(board.Cards);
        Assert.Equal(record.Id, card.Id);
        Assert.Equal("My Schiphol", card.Name);
        Assert.Equal([Code("EHAM"), Code("EHRD")], card.Codes);
        Assert.Equal([Code("EHLE")], card.RemovedCodes);
        Assert.Equal(["orbx-eham-1-3", "orbx-eham-1-5"], card.Packages.Select(p => p.Name.Value));
        Assert.Equal([Presence.NotFound, Presence.Found], card.Packages.Select(p => p.Presence));
        Assert.Equal([Code("EHAM"), Code("EHRD")], card.Packages[0].Codes);
    }

    [Fact]
    public void A_package_is_in_no_registered_library_unless_a_run_has_looked_for_it()
    {
        var w = NewWorld();
        var elsewhere = w.Library(@"D:\Elsewhere", Category.Scenery);
        w.Add(Scenery("ex", ["EHAM"]), library: elsewhere);
        Manual(w, "ex");
        Wall(w);
        w.State.Libraries.Remove(elsewhere);
        w.Without("ex");

        // Before any run the startup board cannot know whether the folder is gone: it stays off and locked, not Not found.
        w.OutsideKnown = false;
        var package = PackageOf(BoardBuilder.Build(w.State, w.Input()), "ex");

        Assert.Equal(Presence.Found, package.Presence);
        Assert.Equal(LockReason.NotInRegisteredLibrary, package.Lock);
    }

    [Fact]
    public void A_package_no_registered_library_holds_is_locked_off_and_removable()
    {
        var w = NewWorld();
        var elsewhere = w.Library(@"D:\Elsewhere", Category.Scenery);
        var copy = w.Add(Scenery("x", ["EHAM"]), library: elsewhere);
        w.Linked("x");
        Manual(w, "x");
        Wall(w);

        w.State.Libraries.Remove(elsewhere);
        w.Present(copy.Path);
        var board = BoardBuilder.Build(w.State, w.Input());

        var package = PackageOf(board, "x");
        Assert.Equal(Presence.Found, package.Presence);
        Assert.Equal(LockReason.NotInRegisteredLibrary, package.Lock);
        Assert.False(package.On);
        Assert.False(package.CanSwitch);
        Assert.True(package.Removable);
        Assert.Equal("Not in a registered Library", package.DisabledReason);
    }

    [Fact]
    public void A_linked_package_of_a_folder_removed_from_every_section_says_not_in_a_registered_library()
    {
        var w = NewWorld();
        var copy = w.Add(Scenery("x", ["EHAM"]));
        w.Linked("x");
        Manual(w, "x");
        Wall(w);

        w.State.Libraries.Clear();
        w.Present(copy.Path);
        var board = BoardBuilder.Build(w.State, w.Input());

        var package = PackageOf(board, "x");
        Assert.Equal(LockReason.NotInRegisteredLibrary, package.Lock);
        Assert.False(package.On);
        Assert.Equal("Not in a registered Library", package.DisabledReason);
        Assert.False(package.CanSwitch);
        Assert.True(package.Removable);
        Assert.Equal(CardState.Locked, CardOf(board, "x").State);

        // The next completed scan settles the Package again; the message survives it.
        w.Place();
        Assert.Equal("Not in a registered Library", PackageOf(BoardBuilder.Build(w.State, w.Input()), "x").DisabledReason);
    }

    [Fact]
    public void Packages_that_are_not_found_do_not_count_toward_the_card_state()
    {
        CardState StateWith(bool otherOn)
        {
            var w = NewWorld();
            w.Add(Scenery("a-gone", ["EHAM"]));
            w.Add(Scenery("b-here", ["EHAM"]));
            w.Linked("a-gone");
            if (otherOn)
            {
                w.Linked("b-here");
            }

            Manual(w, "a-gone", "b-here");
            Wall(w);
            w.Without("a-gone");
            return CardOf(BoardBuilder.Build(w.State, w.Input()), "a-gone").State;
        }

        Assert.Equal(CardState.On, StateWith(otherOn: true));
        Assert.Equal(CardState.Off, StateWith(otherOn: false));
    }

    [Fact]
    public void A_package_under_a_folder_discovery_could_not_read_is_not_found_and_removable()
    {
        var w = NewWorld();
        w.Add(Scenery("x", ["EHAM"]), folder: @"Locked\x");
        Manual(w, "x");
        Wall(w);

        w.Without("x");
        w.Inaccessible(@"C:\Sim\Addons\Locked");
        var board = BoardBuilder.Build(w.State, w.Input());

        var card = Assert.Single(board.Cards);
        var package = Assert.Single(card.Packages);
        Assert.Equal(Presence.NotFound, package.Presence);
        Assert.Equal(@"Not found — C:\Sim\Addons\Locked\x is gone", package.DisabledReason);
        Assert.False(package.On);
        Assert.False(package.CanSwitch);
        Assert.True(package.Removable);
        Assert.Equal(CardState.Locked, card.State);
        Assert.Equal([new CardWarning(WarningKind.NotFound, Name("x"))], card.Warnings);
    }

    [Fact]
    public void A_not_found_package_loses_an_icao_code_the_card_removed_later()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", ["EHAM", "EHRD"]));
        var record = Manual(w, "eham-x");
        Wall(w);

        w.Without("eham-x");
        Assert.Equal(["EHAM", "EHRD"], BoardBuilder.Build(w.State, w.Input()).Cards.Single().Packages.Single().Codes.Select(c => c.Value));
        record.RemoveCode(Code("EHRD"));
        var board = BoardBuilder.Build(w.State, w.Input());

        Assert.Equal([Code("EHAM")], board.Cards.Single().Packages.Single().Codes);
        Assert.Single(board.CardsAt(Code("EHAM")));
        Assert.Empty(board.CardsAt(Code("EHRD")));
    }
}
