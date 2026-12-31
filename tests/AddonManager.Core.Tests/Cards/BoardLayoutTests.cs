using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using AddonManager.Core.Tests.Fakes;
using static AddonManager.Core.Tests.Content.ContentBuilder;

namespace AddonManager.Core.Tests.Cards;

public sealed class BoardLayoutTests
{
    private static World NewWorld()
    {
        var w = new World();
        w.Library(@"C:\Sim\Addons");
        return w;
    }

    /// <summary>Places the Packages that are on no card yet (as the app does after a completed scan), then builds the board.</summary>
    private static Board Wall(World w, bool place = true)
    {
        if (place)
        {
            w.Place();
        }

        return BoardBuilder.Build(w.State, w.Input());
    }

    private static Card CardOf(Board b, string name) => Assert.IsType<Card>(b.CardOf(PackageKey.Folder(new PackageName(name))));

    private static string[] Names(IEnumerable<Card> cards) => [.. cards.Select(c => c.Name)];

    // ---- replaced airports ----

    private static PackageContent Replacing(string name) => Scenery(name, fullRecords: [World.At("ESSA") with { Replaces = true }]);

    [Fact]
    public void Two_add_ons_that_replace_an_airport_conflict_only_while_both_are_on_also_on_different_cards()
    {
        var w = NewWorld();
        w.Marketplace("ESSA");
        w.Add(Replacing("a-essa"));
        w.Add(Replacing("b-essa"));
        w.AddOn("lights-essa", "ESSA");
        w.Group(Category.Scenery, "a-essa", "lights-essa").Codes.Add(Code("ESSA"));
        w.Group(Category.Scenery, "b-essa");
        w.Linked("a-essa");
        w.Linked("lights-essa");

        var one = Wall(w, place: false);
        Assert.True(CardOf(one, "a-essa").ReplacesBuiltIn);
        Assert.All(one.Cards, c => Assert.Empty(c.Conflicts));

        w.Linked("b-essa");
        var both = Wall(w, place: false);
        Assert.All(["a-essa", "b-essa"], name =>
        {
            var conflict = Assert.Single(CardOf(both, name).Conflicts);
            Assert.Equal(Code("ESSA"), conflict.Code);
            Assert.Equal(["a-essa", "b-essa"], conflict.Packages);
        });
    }

    [Fact]
    public void An_add_on_that_only_adds_to_a_built_in_airport_neither_replaces_nor_conflicts()
    {
        var w = NewWorld();
        w.Marketplace("ESSA");
        w.AddOn("lights-essa", "ESSA");
        w.AddOn("trees-essa", "ESSA");
        w.Linked("lights-essa");
        w.Linked("trees-essa");

        var card = CardOf(Wall(w), "lights-essa");
        Assert.NotEmpty(card.BuiltIns);
        Assert.False(card.ReplacesBuiltIn);
        Assert.Empty(card.Conflicts);
    }

    // ---- section, visibility ----

    [Fact]
    public void A_stored_card_shows_in_its_stored_section_with_its_packages_by_name()
    {
        var w = NewWorld();
        w.Add(Build("zz-misc", "MISC"));
        w.Add(Scenery("aa-scenery", ["EHAM"]));
        w.Group(Category.Scenery, "zz-misc", "aa-scenery");

        var card = Assert.Single(Wall(w, place: false).Cards);

        Assert.Equal((Category.Scenery, CardTab.Landscapes), (card.Section, card.Tab));
        Assert.Equal(["aa-scenery", "zz-misc"], card.Packages.Select(p => p.Name.Value));
        Assert.All(card.Packages, p => Assert.Equal(PackageKind.Folder, p.Kind));
    }

    [Fact]
    public void A_stored_card_is_shown_even_when_no_library_is_registered_for_its_section()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.Group(Category.Other, "eham-x");

        var board = Wall(w, place: false);

        var card = Assert.Single(board.On(Category.Other, CardTab.Other));
        Assert.Equal(Category.Other, card.Section);
    }

    [Fact]
    public void A_scenery_package_is_never_shown_under_other_because_of_an_outer_library()
    {
        var w = new World();
        w.Library(@"C:\Sim\Addons");
        var inner = w.Library(@"C:\Sim\Addons\Scenery");
        w.Add(Scenery("esgg", ["ESGG"]), library: inner);

        var board = Wall(w);

        var card = Assert.Single(board.Cards);
        Assert.Equal(Category.Scenery, card.Section);
    }

    [Fact]
    public void A_not_found_package_keeps_its_card_place_and_name()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", fullRecords: [Rec("EHAM", "Schiphol")]) with { ThumbnailPath = @"C:\t.png" });
        var before = Assert.Single(Wall(w).Cards);

        w.Without("eham-x");
        var board = BoardBuilder.Build(w.State, w.Input());

        var after = Assert.Single(board.Cards);
        Assert.Equal(before.Id, after.Id);
        Assert.Equal((before.Section, before.Tab), (after.Section, after.Tab));
        Assert.Equal(@"C:\t.png", after.ImagePath);
        Assert.Equal(before.Name, after.Name);
        Assert.Equal("Schiphol", after.AirportName);
        Assert.Equal(Presence.NotFound, Assert.Single(after.Packages).Presence);
    }

    [Fact]
    public void A_not_found_aircraft_stays_on_the_aircraft_tab()
    {
        var w = NewWorld();
        w.Add(Aircraft("own", [("Own", null)]));
        Assert.Equal(CardTab.Aircraft, Assert.Single(Wall(w).Cards).Tab);

        w.Without("own");
        var after = Assert.Single(Wall(w).Cards);

        Assert.Equal((Presence.NotFound, CardTab.Aircraft), (Assert.Single(after.Packages).Presence, after.Tab));
    }

    [Fact]
    public void A_card_package_carries_its_thumbnail_and_airport_records_also_when_not_found()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", fullRecords: [Rec("EHAM", "Schiphol")]) with { ThumbnailPath = @"C:\t.png" });
        var found = Assert.Single(Assert.Single(Wall(w).Cards).Packages);

        w.Without("eham-x");
        var gone = Assert.Single(Assert.Single(BoardBuilder.Build(w.State, w.Input()).Cards).Packages);

        Assert.Equal(@"C:\t.png", found.ThumbnailPath);
        Assert.Equal("Schiphol", Assert.Single(found.Airports).Name);
        Assert.Equal(@"C:\t.png", gone.ThumbnailPath);
        Assert.Equal("Schiphol", Assert.Single(gone.Airports).Name);
    }

    // ---- tabs ----

    [Fact]
    public void Scenery_with_icao_codes_starts_on_airports_also_with_several()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.Add(Scenery("asf-demo", ["FEFA", "FEGK"]));

        var board = Wall(w);

        Assert.All(board.Cards, c => Assert.Equal(CardTab.Airports, c.Tab));
        Assert.Equal(2, board.Cards.Count);
    }

    [Fact]
    public void A_scenery_card_with_no_or_unreadable_bgl_starts_on_landscapes()
    {
        var w = NewWorld();
        w.Add(Scenery("readable"));
        w.Add(Scenery("unreadable") with { UnreadableBglCount = 1 });

        var board = Wall(w);

        Assert.Equal(2, board.Cards.Count);
        Assert.All(board.Cards, c => Assert.Equal((Category.Scenery, CardTab.Landscapes), (c.Section, c.Tab)));
    }

    [Fact]
    public void The_other_section_has_the_other_tab()
    {
        var w = NewWorld();
        w.Add(Build("misc-x", "MISC"));

        var card = Assert.Single(Wall(w).Cards);

        Assert.Equal((Category.Other, CardTab.Other), (card.Section, card.Tab));
    }

    // ---- name, codes, image, order ----

    [Fact]
    public void A_card_is_named_after_its_first_package_unless_the_user_named_it()
    {
        var w = NewWorld();
        w.Add(Scenery("b-pkg", title: "Bravo"));
        w.Add(Scenery("a-pkg", title: "Alpha"));
        var card = w.Group(Category.Scenery, "b-pkg", "a-pkg");

        Assert.Equal("Alpha", Assert.Single(Wall(w, place: false).Cards).Name);

        card.Name = "Mine";
        Assert.Equal("Mine", Assert.Single(BoardBuilder.Build(w.State, w.Input()).Cards).Name);
    }

    [Fact]
    public void A_card_with_one_icao_code_shows_the_airport_name()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", fullRecords: [Rec("EHAM", "Schiphol")]));

        var card = Assert.Single(Wall(w).Cards);

        Assert.Equal([Code("EHAM")], card.Codes);
        Assert.Equal("Schiphol", card.AirportName);
        Assert.False(card.Several);
    }

    [Fact]
    public void A_card_with_an_unknown_icao_code_has_no_airport_name()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", ["EHAM"]));

        var card = Assert.Single(Wall(w).Cards);

        Assert.Equal("eham-x", card.Name);
        Assert.Equal([Code("EHAM")], card.Codes);
        Assert.Null(card.AirportName);
    }

    [Fact]
    public void A_card_with_several_icao_codes_is_several_and_names_no_airport()
    {
        var w = NewWorld();
        w.Add(Scenery("asf-demo", ["FEGK", "FEFA"]));

        var card = Assert.Single(Wall(w).Cards);

        Assert.True(card.Several);
        Assert.Null(card.AirportName);
        Assert.Equal([Code("FEFA"), Code("FEGK")], card.Codes);
    }

    [Fact]
    public void The_image_is_the_first_thumbnail_by_package_name_unless_the_user_chose_one()
    {
        var w = NewWorld();
        w.Add(Scenery("c-pkg") with { ThumbnailPath = @"C:\c.png" });
        w.Add(Scenery("b-pkg") with { ThumbnailPath = @"C:\b.png" });
        w.Add(Scenery("a-pkg"));
        var card = w.Group(Category.Scenery, "c-pkg", "b-pkg", "a-pkg");

        Assert.Equal(@"C:\b.png", Assert.Single(Wall(w, place: false).Cards).ImagePath);

        card.ImagePath = @"D:\mine.png";
        var chosen = Assert.Single(BoardBuilder.Build(w.State, w.Input()).Cards);
        Assert.Equal((@"D:\mine.png", @"C:\b.png"), (chosen.ImagePath, chosen.AutomaticImagePath));
    }

    [Fact]
    public void Airports_by_first_icao_code_and_landscapes_by_name_in_any_input_order()
    {
        var w = NewWorld();
        w.Add(Scenery("ehrd-x", ["EHRD"]));
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.Add(Scenery("zulu-demo", ["FEFA", "FEGL"]));
        w.Add(Scenery("alpha-demo", ["FEFA", "FEGK"]));
        w.Add(Scenery("b-land"));
        w.Add(Scenery("a-land"));

        var board = Wall(w);
        var again = BoardBuilder.Build(w.State, w.Input());
        w.State.Cards.Reverse();
        var reversed = BoardBuilder.Build(w.State, w.Input());

        Assert.Equal(["eham-x", "ehrd-x", "alpha-demo", "zulu-demo"], Names(board.On(Category.Scenery, CardTab.Airports)));
        Assert.Equal(["a-land", "b-land"], Names(board.On(Category.Scenery, CardTab.Landscapes)));
        Assert.Equal(Names(again.Cards), Names(reversed.Cards));
    }

    [Fact]
    public void CardsAt_finds_cards_by_their_own_or_their_packages_icao_codes_by_name_then_id()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.Add(Scenery("asf-demo", ["EHAM", "EHRD"]));
        w.Add(Scenery("eham-twin", ["EHAM", "EHLE"]));

        var board = Wall(w);

        Assert.Equal(["asf-demo", "eham-twin", "eham-x"], Names(board.CardsAt(Code("EHAM"))));
        Assert.Equal(["asf-demo"], Names(board.CardsAt(Code("EHRD"))));
        Assert.Empty(board.CardsAt(Code("ESSA")));
    }

    [Fact]
    public void Find_and_CardOf_look_up_stored_cards_and_their_packages()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", ["EHAM"]));

        var board = Wall(w);

        var card = CardOf(board, "eham-x");
        Assert.Equal(card, board.Find(card.Id));
        Assert.Null(board.Find(99));
        Assert.Null(board.CardOf(new PackageKey(PackageKind.GsxProfile, new PackageName("eham-x"))));
    }

    // ---- what a card shows (name, image, order, marker) ----

    private static PackageContent Titled(PackageContent content, string title)
        => content with { Manifest = new Manifest(title, null, content.Manifest.ContentType, null, []) };

    private static PackageContent Designated(PackageContent content, string container, string designator)
        => content with { AircraftConfigs = [new AircraftConfig(container, null, designator)] };

    private static string NameOfAircraftCard(World w, params string[] names)
    {
        w.Group(Category.Aircraft, names);
        return Assert.Single(Wall(w, place: false).Cards).Name;
    }

    [Fact]
    public void A_one_icao_code_card_is_named_after_its_airport()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", fullRecords: [Rec("EHAM", "Schiphol")]));

        Assert.Equal("EHAM Schiphol", Assert.Single(Wall(w).Cards).Name);
    }

    [Fact]
    public void A_one_icao_code_card_whose_airport_is_unknown_takes_its_first_package_name()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", ["EHAM"], title: "Schiphol X"));

        Assert.Equal("Schiphol X", Assert.Single(Wall(w).Cards).Name);
    }

    [Fact]
    public void A_several_card_takes_its_first_package_name()
    {
        var w = NewWorld();
        w.Add(Scenery("yq05", fullRecords: [Rec("YQ05", "Mount Mulligan"), Rec("YQ06", "Other Strip")], title: "YQ05 Mount Mulligan"));

        var card = Assert.Single(Wall(w).Cards);

        Assert.True(card.Several);
        Assert.Equal("YQ05 Mount Mulligan", card.Name);
    }

    [Fact]
    public void The_users_name_and_image_always_win()
    {
        var w = NewWorld();
        w.Add(Titled(Aircraft("prov", [("Cessna", null)]), "Cessna") with { ThumbnailPath = @"C:\p.png" });
        var aircraft = w.Group(Category.Aircraft, "prov");
        aircraft.Name = "My Cessna";
        aircraft.ImagePath = @"D:\mine.png";
        w.Add(Scenery("eham-x", fullRecords: [Rec("EHAM", "Schiphol")]));
        var scenery = w.Group(Category.Scenery, "eham-x");
        scenery.AddCode(Code("EHAM"));
        scenery.Name = "Home";

        var board = Wall(w, place: false);

        Assert.Equal(("My Cessna", @"D:\mine.png"), (CardOf(board, "prov").Name, CardOf(board, "prov").ImagePath));
        Assert.Equal("Home", CardOf(board, "eham-x").Name);
    }

    [Fact]
    public void A_not_found_packages_remembered_airport_still_names_its_card()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", fullRecords: [Rec("EHAM", "Schiphol")]));
        Assert.Equal("EHAM Schiphol", Assert.Single(Wall(w).Cards).Name);

        w.Without("eham-x");
        var after = Assert.Single(BoardBuilder.Build(w.State, w.Input()).Cards);

        Assert.Equal(Presence.NotFound, Assert.Single(after.Packages).Presence);
        Assert.Equal("EHAM Schiphol", after.Name);
    }

    [Fact]
    public void An_aircraft_card_shows_its_type_designators_as_tags()
    {
        var w = NewWorld();
        w.Add(Designated(Aircraft("c152", [("C152", null)]), "C152", "C152"), @"Cessna\c152");
        w.Add(Designated(Aircraft("c172", [("C172", null)]), "C172", "C172"), @"Cessna\c172");
        w.Group(Category.Aircraft, "c152", "c172");
        w.Add(Scenery("eham-x", ["EHAM"]), @"Europe\eham-x");
        w.Add(Scenery("ehrd-x", ["EHRD"]), @"Europe\ehrd-x");

        var board = Wall(w);
        var card = CardOf(board, "c152");

        Assert.Equal(["C152", "C172"], card.TypeDesignators);
        Assert.Empty(CardOf(board, "eham-x").TypeDesignators);

        // A Not found Package keeps its designators from its memo.
        w.Without("c172");
        var after = CardOf(BoardBuilder.Build(w.State, w.Input()), "c152");
        Assert.Equal(["C152", "C172"], after.TypeDesignators);
    }

    [Fact]
    public void Airports_cards_are_ordered_by_first_icao_code_then_by_name()
    {
        var w = NewWorld();
        w.Add(Scenery("m-several", ["EHAM", "EHRD"]));
        w.Add(Scenery("single-ehrd", ["EHRD"]));
        w.Add(Scenery("single-ehbk", ["EHBK"]));
        w.Add(Scenery("eham-x", fullRecords: [Rec("EHAM", "Schiphol")]));
        w.Add(Scenery("aaa-nocode"));
        w.Group(Category.Scenery, "aaa-nocode");

        var board = Wall(w);
        w.State.Cards.Reverse();
        var reversed = BoardBuilder.Build(w.State, w.Input());

        var expected = new[] { "EHAM Schiphol", "m-several", "single-ehbk", "single-ehrd" };
        Assert.Equal(expected, Names(board.On(Category.Scenery, CardTab.Airports)));
        Assert.Equal(expected, Names(reversed.On(Category.Scenery, CardTab.Airports)));
    }

    [Fact]
    public void Equal_names_are_ordered_by_card_id_in_any_input_order()
    {
        var w = NewWorld();
        w.Add(Scenery("zz-first", title: "Same"));
        w.Add(Scenery("aa-second", title: "Same"));
        w.Group(Category.Scenery, "zz-first");
        w.Group(Category.Scenery, "aa-second");

        var board = Wall(w, place: false);
        w.State.Cards.Reverse();
        var reversed = BoardBuilder.Build(w.State, w.Input());

        var expected = new[] { "zz-first", "aa-second" };
        Assert.Equal(expected, board.Cards.Select(c => c.Packages.Single().Name.Value));
        Assert.Equal(expected, reversed.Cards.Select(c => c.Packages.Single().Name.Value));
    }

    [Fact]
    public void Aircraft_with_a_designator_come_first_by_designator_then_the_rest_by_name()
    {
        var w = NewWorld();
        w.Add(Aircraft("b-none", [("B", null)]), @"A\b");
        w.Add(Aircraft("a-none", [("A", null)]), @"A\a");
        w.Add(Designated(Aircraft("aa-182", [("C182", null)]), "C182", "C182"), @"A\c182");
        w.Add(Designated(Aircraft("zz-152", [("C152", null)]), "C152", "C152"), @"A\c152");

        var cards = Wall(w).On(Category.Aircraft, CardTab.Aircraft).ToList();

        Assert.Equal(["zz-152", "aa-182", "a-none", "b-none"], Names(cards));
        Assert.Equal(["C152", "C182", null, null], cards.Select(c => c.SortCode));
    }

    [Fact]
    public void Type_designators_are_ordered_without_case()
    {
        var w = NewWorld();
        w.Add(Designated(Aircraft("neo", [("Neo", null)]), "Neo", "a20n"), @"A\neo");
        w.Add(Designated(Aircraft("b350", [("B350", null)]), "B350", "B350"), @"A\b350");

        Assert.Equal(["neo", "b350"], Names(Wall(w).On(Category.Aircraft, CardTab.Aircraft).ToList()));
    }

    [Fact]
    public void The_marker_opens_the_oldest_card_with_only_that_icao_code()
    {
        var w = NewWorld();
        w.Add(Scenery("zz-old", ["EHAM"]));
        w.Add(Scenery("aa-new", ["EHAM"]));
        w.Add(Scenery("aa-several", ["EHAM", "EHRD"]));
        var oldest = w.Group(Category.Scenery, "zz-old");
        oldest.AddCode(Code("EHAM"));
        w.Group(Category.Scenery, "aa-several").AddCode(Code("EHAM"));
        var newer = w.Group(Category.Scenery, "aa-new");
        newer.AddCode(Code("EHAM"));

        var board = Wall(w, place: false);

        Assert.Equal(oldest.Id, board.MarkerCard(Code("EHAM"))!.Id);
        Assert.Null(board.MarkerCard(Code("ESSA")));
    }

    [Fact]
    public void Without_such_a_card_the_marker_opens_the_first_card_at_the_icao_code_by_name()
    {
        var w = NewWorld();
        w.Add(Scenery("bb-demo", ["EHAM", "EHRD"]));
        w.Add(Scenery("aa-demo", ["EHAM", "EHLE"]));
        var board = Wall(w);

        Assert.Equal("aa-demo", board.MarkerCard(Code("EHAM"))!.Name);
    }

    // ---- unread ----

    [Fact]
    public void A_package_that_was_never_read_gives_no_card()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.WithoutContent("eham-x");
        w.Place();

        Assert.Empty(BoardBuilder.Build(w.State, w.Input()).Cards);

        w.Reread(Scenery("eham-x", ["EHAM"]));
        w.Place();

        Assert.Single(BoardBuilder.Build(w.State, w.Input()).Cards);
    }

    [Fact]
    public void A_card_lists_only_the_active_copy_and_names_the_other_copies()
    {
        var w = NewWorld();
        var second = w.Library(@"C:\Sim\Backup");
        w.Add(Scenery("dup-x", ["EHAM"]));
        w.Add(Scenery("dup-x", ["EHAM"]), library: second);

        var card = Assert.Single(Wall(w).Cards);

        var package = Assert.Single(card.Packages);
        Assert.Equal(@"C:\Sim\Addons\dup-x", package.Path, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(2, package.Copies.Count);
        Assert.Contains(package.Copies, c => c.Path.Equals(@"C:\Sim\Backup\dup-x", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void The_tab_follows_the_codes()
    {
        var w = NewWorld();
        w.Add(Scenery("plain"));
        w.Place();
        var card = Assert.Single(w.State.Cards);
        CardTab Tab() => Assert.Single(BoardBuilder.Build(w.State, w.Input()).Cards).Tab;
        Assert.Equal(CardTab.Landscapes, Tab());

        card.AddCode(Code("EHAM"));
        Assert.Equal(CardTab.Airports, Tab());

        card.RemoveCode(Code("EHAM"));
        Assert.Equal(CardTab.Landscapes, Tab());
    }

    [Fact]
    public void An_aircraft_card_without_an_aircraft_is_on_the_other_tab()
    {
        var w = NewWorld();
        w.Add(Build("instr", "INSTRUMENTS"));
        w.Add(Aircraft("ac-nothing"));
        w.Add(Aircraft("livery-only", [("L_Red", "Elsewhere")]));
        w.Add(Build("moved-tool", "MISC"));
        w.Group(Category.Aircraft, "moved-tool");

        var cards = Wall(w).Cards;

        Assert.Equal(4, cards.Count);
        Assert.All(cards, c => Assert.Equal((Category.Aircraft, CardTab.Other), (c.Section, c.Tab)));
    }

    [Fact]
    public void An_aircraft_card_with_an_aircraft_is_on_the_aircraft_tab()
    {
        var w = NewWorld();
        w.SimManaged(BuiltIn("asobo-aircraft-c152", "Asobo_C152"));
        w.SimManaged(BuiltIn("asobo-aircraft-c172", "Asobo_C172"));
        w.Add(Aircraft("own", [("Own", null)]));
        w.Add(Aircraft("red", [("C152_Red", "Asobo_C152")]));
        // Put on the same card by the user: one Package with an aircraft is enough.
        w.Add(Aircraft("jet", [("Jet", null)]));
        w.Add(Build("gps", "INSTRUMENTS"));
        w.Group(Category.Aircraft, "jet", "gps");

        var cards = Wall(w).Cards;

        Assert.Equal(4, cards.Count);
        Assert.All(cards, c => Assert.Equal((Category.Aircraft, CardTab.Aircraft), (c.Section, c.Tab)));
    }

    [Fact]
    public void A_card_the_user_put_on_a_built_in_aircraft_is_on_the_aircraft_tab_while_it_is_installed()
    {
        var w = NewWorld();
        w.Add(Build("gps", "INSTRUMENTS"));
        w.Place();
        Assert.Single(w.State.Cards).BuiltIn = "asobo-aircraft-c152";
        Assert.Equal(CardTab.Other, Assert.Single(Wall(w).Cards).Tab);

        w.SimManaged(BuiltIn("asobo-aircraft-c152", "Asobo_C152"));

        Assert.Equal(CardTab.Aircraft, Assert.Single(Wall(w).Cards).Tab);
    }

    [Fact]
    public void A_built_in_airport_leaves_with_the_code()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.SimManaged(Scenery("asobo-airport-eham", ["EHAM"]));
        w.Place();
        var card = Assert.Single(w.State.Cards);
        Assert.Single(Assert.Single(Wall(w).Cards).BuiltIns);

        card.RemoveCode(Code("EHAM"));

        Assert.Empty(Assert.Single(Wall(w).Cards, c => c.IsStored).BuiltIns);
        Assert.Single(Assert.Single(Wall(w).Cards, c => !c.IsStored).BuiltIns);
    }

    private static World LiveryWorld()
    {
        var w = NewWorld();
        w.SimManaged(Aircraft("asobo-aircraft-c152", airplaneFolders: ["Asobo_C152"], source: PackageSource.SimManaged) with
        {
            Manifest = new Manifest("Cessna 152", "Asobo Studio", "AIRCRAFT", "1.2.3", []),
            AircraftConfigs = [new AircraftConfig("Asobo_C152", null, "C152")],
        });
        w.Add(Aircraft("a-red", [("C152_Red", "Asobo_C152")]) with { ThumbnailPath = @"C:\red.png" });
        w.Add(Aircraft("b-blue", [("C152_Blue", "Asobo_C152")]) with { ThumbnailPath = @"C:\blue.png" });
        return w;
    }

    [Fact]
    public void A_livery_card_takes_title_and_credit_from_the_built_in_aircraft_and_its_image_from_a_livery()
    {
        var w = LiveryWorld();

        var card = Assert.Single(Wall(w).Cards);

        Assert.Equal("Cessna 152", card.Name);
        Assert.Equal(new CardCredit("Asobo Studio", "1.2.3"), CardCredit.Of(card));
        Assert.Equal(@"C:\red.png", card.ImagePath);
        Assert.Equal(["C152"], card.TypeDesignators);
        Assert.Equal("asobo-aircraft-c152", Assert.Single(card.BuiltIns).Name.Value);
        Assert.Equal(["a-red", "b-blue"], CardSwitch.All(card, true).Choices.Keys.Select(n => n.Value).Order());
    }

    private static PackageContent BuiltIn(string name, string container, string type = "AIRCRAFT", string? baseContainer = null)
        => Aircraft(name, airplaneFolders: [container]) with
        {
            Manifest = new Manifest(name + " title", "Asobo Studio", type, "1.2.3", []),
            AircraftConfigs = [new AircraftConfig(container, baseContainer, "C152")],
        };

    [Fact]
    public void A_mod_of_a_built_in_aircraft_is_shown_on_that_aircrafts_card()
    {
        var w = NewWorld();
        w.SimManaged(BuiltIn("asobo-aircraft-c152", "Asobo_C152") with { ThumbnailPath = @"C:\c152.jpg" });
        w.Add(Titled(Aircraft("c152-mod", [("Asobo_C152", null)]), "Better 152") with { ThumbnailPath = @"C:\mod.jpg" });

        var card = Assert.Single(Wall(w).Cards);

        Assert.True(card.IsStored);
        Assert.Equal(("asobo-aircraft-c152 title", @"C:\c152.jpg"), (card.Name, card.ImagePath));
        Assert.Equal(new CardCredit("Asobo Studio", "1.2.3"), CardCredit.Of(card));
        Assert.Equal("asobo-aircraft-c152", Assert.Single(card.BuiltIns).Name.Value);
        Assert.Equal("c152-mod", Assert.Single(card.Packages).Name.Value);
        Assert.True(CardSwitch.HasSwitchable(card));
    }

    [Fact]
    public void A_livery_and_added_files_come_after_their_add_on_aircraft_on_its_card()
    {
        var w = NewWorld();
        w.Add(Titled(Aircraft("z-plane", [("P", null)]), "Plane") with { ThumbnailPath = @"C:\plane.jpg" });
        w.Add(Titled(Aircraft("a-livery", [("P_Red", "P")]), "Red") with { ThumbnailPath = @"C:\red.jpg" });
        w.Add(Titled(Aircraft("b-cabin", airplaneFolders: ["P"]), "Cabin"));
        w.Place();

        var card = Assert.Single(Wall(w).Cards);

        Assert.Equal(("Plane", @"C:\plane.jpg", 3), (card.Name, card.ImagePath, card.Packages.Count));
    }

    [Fact]
    public void A_card_the_user_put_on_a_built_in_aircraft_is_shown_as_that_aircraft()
    {
        var w = NewWorld();
        w.SimManaged(BuiltIn("asobo-aircraft-c152", "Asobo_C152") with { ThumbnailPath = @"C:\c152.jpg" });
        w.Add(Titled(Aircraft("panel", airplaneFolders: ["Unknown"]), "Panel"));
        w.Place();
        w.State.Cards[0].BuiltIn = "asobo-aircraft-c152";

        var card = Assert.Single(Wall(w).Cards);

        Assert.Equal(("asobo-aircraft-c152 title", @"C:\c152.jpg", "C152"), (card.Name, card.ImagePath, card.TitleCode));
        Assert.Equal(new CardCredit("Asobo Studio", "1.2.3"), CardCredit.Of(card));
        Assert.Equal("asobo-aircraft-c152", Assert.Single(card.BuiltIns).Name.Value);
    }

    [Fact]
    public void A_card_put_on_a_built_in_aircraft_does_not_take_that_aircraft_along_in_a_merge()
    {
        var w = NewWorld();
        w.SimManaged(BuiltIn("asobo-aircraft-c152", "Asobo_C152"));
        w.Add(Titled(Aircraft("plane", [("P", null)]), "Plane"));
        w.Add(Titled(Aircraft("panel", airplaneFolders: ["Unknown"]), "Panel"));
        w.Place();
        var target = w.State.CardOf(PackageKey.Folder(new PackageName("plane")))!;
        var linked = w.State.CardOf(PackageKey.Folder(new PackageName("panel")))!;
        (linked.BuiltIn, linked.Name) = ("asobo-aircraft-c152", "Mine");

        new CardEditor(new InMemoryUserStateStore(), TimeProvider.System).Merge(w.State, linked.Id, target.Id);

        var card = Assert.Single(Wall(w).Cards, c => c.IsStored);
        Assert.Equal(("Plane", 2, 0), (card.Name, card.Packages.Count, card.BuiltIns.Count));
    }

    [Fact]
    public void A_built_in_aircraft_gets_a_card_that_is_not_stored()
    {
        var w = NewWorld();
        w.SimManaged(BuiltIn("asobo-aircraft-c152", "Asobo_C152") with { ThumbnailPath = @"C:\t.jpg" });

        var card = Assert.Single(Wall(w).Cards);

        Assert.Equal((Category.Aircraft, "asobo-aircraft-c152 title", "C152", @"C:\t.jpg"), (card.Section, card.Name, card.TitleCode, card.ImagePath));
        Assert.Equal(new CardCredit("Asobo Studio", "1.2.3"), CardCredit.Of(card));
        Assert.Equal(@"C:\Sim\Official\asobo-aircraft-c152", Assert.Single(card.BuiltIns).Path);
        Assert.False(card.IsStored);
        Assert.False(CardSwitch.HasSwitchable(card));
        Assert.False(CardSwitch.Changes(card, true) || CardSwitch.Changes(card, false));
        Assert.Empty(w.State.Cards);
    }

    [Fact]
    public void The_name_and_tags_of_a_built_in_aircraft_stay_when_its_livery_comes_and_goes()
    {
        var w = NewWorld();
        w.SimManaged(BuiltIn("asobo-aircraft-c152", "Asobo_C152"));
        var own = w.State.NewCard(Category.Aircraft, [], DateTimeOffset.UnixEpoch);
        (own.BuiltIn, own.Name) = ("asobo-aircraft-c152", "Trainer");
        own.AddTag("school");
        w.Add(Aircraft("a-red", [("C152_Red", "Asobo_C152")]));
        w.Place();

        var shared = Assert.Single(Wall(w).Cards);
        Assert.Equal(("Trainer", true, 1), (shared.Name, shared.IsStored, shared.Packages.Count));

        w.State.Forget(PackageKey.Folder(new PackageName("a-red")));

        Assert.Equal(("Trainer", "school"), (Assert.Single(w.State.Cards).Name, Assert.Single(own.AddedTags)));
    }

    private static (World World, CardEditor Editor, long Own) CustomizedHeathrow()
    {
        var w = NewWorld();
        w.SimManaged(Scenery("asobo-airport-egll", ["EGLL"]));
        var editor = new CardEditor(new InMemoryUserStateStore(), TimeProvider.System);
        var own = editor.CustomizeBuiltIn(w.State, Assert.Single(Wall(w).Cards));
        editor.Rename(w.State, own, "Home");
        editor.AddTag(w.State, own, "uk");
        return (w, editor, own);
    }

    [Fact]
    public void The_name_and_tags_of_a_built_in_airport_stay_when_an_add_on_comes_and_goes()
    {
        var (w, _, own) = CustomizedHeathrow();
        var board = Wall(w);
        Assert.Equal(("Home", "uk", false), (board.Cards[0].Name, Assert.Single(board.Cards[0].Tags), board.Cards[0].IsStored));
        Assert.Empty(board.HiddenTags);

        w.Add(Scenery("egll-x", ["EGLL"]));
        w.Place();
        var shared = Assert.Single(Wall(w).Cards);
        Assert.Equal((own, "Home", 1), (shared.Id, shared.Name, shared.Packages.Count));

        w.State.Forget(PackageKey.Folder(new PackageName("egll-x")));
        Assert.Equal("Home", Assert.Single(w.State.Cards).Name);
    }

    [Fact]
    public void A_customized_built_in_airport_does_not_take_its_code()
    {
        var (w, editor, _) = CustomizedHeathrow();
        w.Add(Scenery("ehrd-x", ["EHRD"]));
        w.Place();
        var card = w.State.CardOf(PackageKey.Folder(new PackageName("ehrd-x")))!;

        Assert.Equal(CodeResult.Added, editor.AddCode(w.State, Wall(w), card.Id, "EGLL").Result);

        Assert.Same(card, Assert.Single(w.State.Cards));
        Assert.Equal(["uk"], card.AddedTags);
        Assert.Equal(2, card.Codes.Count);
    }

    [Theory]
    [InlineData(true, "Home")]
    [InlineData(false, "Mine")]
    public void A_card_put_on_a_built_in_airport_gets_its_code(bool customized, string name)
    {
        var (w, editor, own) = CustomizedHeathrow();
        if (!customized)
            w.State.Cards.Remove(w.State.FindCard(own)!);
        w.Add(Build("mesh", "SCENERY"));
        w.Place();
        var card = w.State.CardOf(PackageKey.Folder(new PackageName("mesh")))!;
        card.Name = "Mine";

        editor.LinkBuiltIn(w.State, card.Id, Wall(w).Cards.Single(c => !c.IsStored));

        var shown = Assert.Single(Wall(w).Cards);
        Assert.Equal((name, "EGLL", 1, 1), (shown.Name, Assert.Single(shown.Codes).Value, shown.Packages.Count, shown.BuiltIns.Count));
    }

    private static (World W, CardEditor Editor, long Own) CustomizedCessnaWithPanel()
    {
        var w = NewWorld();
        w.SimManaged(BuiltIn("asobo-aircraft-c152", "Asobo_C152"));
        var editor = new CardEditor(new InMemoryUserStateStore(), TimeProvider.System);
        var own = editor.CustomizeBuiltIn(w.State, Assert.Single(Wall(w).Cards));
        editor.Rename(w.State, own, "Trainer");
        editor.AddTag(w.State, own, "school");
        w.Add(Build("gps", "INSTRUMENTS"));
        w.Place();
        var card = w.State.CardOf(PackageKey.Folder(new PackageName("gps")))!;
        editor.LinkBuiltIn(w.State, card.Id, Wall(w).Cards.Single(c => !c.IsStored));
        return (w, editor, own);
    }

    [Fact]
    public void Unlinking_leaves_the_name_and_tags_with_the_aircraft()
    {
        var (w, editor, own) = CustomizedCessnaWithPanel();

        editor.UnlinkBuiltIn(w.State, Wall(w), own);

        var cards = Wall(w).Cards;
        var panel = Assert.Single(cards, c => c.IsStored);
        Assert.Equal(("gps", 0), (panel.Name, panel.Tags.Count));
        var cessna = Assert.Single(cards, c => !c.IsStored);
        Assert.Equal(("Trainer", "school"), (cessna.Name, Assert.Single(cessna.Tags)));
    }

    [Fact]
    public void Unlinking_keeps_the_aircrafts_own_liveries_on_its_card()
    {
        var (w, editor, own) = CustomizedCessnaWithPanel();
        w.Add(Aircraft("red", [("C152_Red", "Asobo_C152")]));
        w.Place();

        editor.UnlinkBuiltIn(w.State, Wall(w), own);

        var cards = Wall(w).Cards;
        Assert.Equal(2, cards.Count);
        Assert.Equal("red", Assert.Single(cards.Single(c => c.Name == "Trainer").Packages).Name.Value);
        Assert.Equal("gps", Assert.Single(cards.Single(c => c.Name != "Trainer").Packages).Name.Value);
    }

    [Fact]
    public void A_card_moved_out_of_scenery_forgets_the_built_in_airport()
    {
        var (w, editor, own) = CustomizedHeathrow();
        w.State.Cards.Remove(w.State.FindCard(own)!);
        w.Add(Build("mesh", "SCENERY"));
        w.Place();
        var card = w.State.CardOf(PackageKey.Folder(new PackageName("mesh")))!;
        editor.LinkBuiltIn(w.State, card.Id, Wall(w).Cards.Single(c => !c.IsStored));

        editor.MoveToSection(w.State, w.Input(), card.Id, Category.Aircraft);

        Assert.Null(card.BuiltIn);
    }

    [Fact]
    public void A_built_in_card_keeps_its_id_when_another_one_is_installed()
    {
        var w = NewWorld();
        w.SimManaged(BuiltIn("asobo-aircraft-c152", "Asobo_C152"));
        var before = Assert.Single(Wall(w).Cards).Id;

        w.SimManaged(BuiltIn("asobo-aircraft-a5", "Asobo_A5"));

        Assert.Equal("asobo-aircraft-c152", Wall(w).Find(before)!.BuiltIns[0].Name.Value);
    }

    [Fact]
    public void Built_in_liveries_shared_parts_and_other_types_get_no_card()
    {
        var w = NewWorld();
        w.SimManaged(BuiltIn("asobo-aircraft-c152-livery-01", "Asobo_C152_01", baseContainer: "Asobo_C152"));
        w.SimManaged(BuiltIn("asobo-aircraft-pitts-sam", "Asobo_Pitts_Sam", type: "LIVERY"));
        w.SimManaged(BuiltIn("asobo-aircraft-gliders-common", "Asobo_Gliders_Common"));
        w.SimManaged(BuiltIn("asobo-aircraft-generic-privatejet", "Asobo_Generic", type: "CORE"));
        w.SimManaged(BuiltIn("asobo-traffic", "Traffic") with { IsAirTraffic = true });

        Assert.Empty(Wall(w).Cards);
    }

    [Fact]
    public void A_built_in_aircraft_without_a_readable_cfg_gets_a_card()
    {
        var w = NewWorld();
        w.SimManaged(BuiltIn("asobo-aircraft-sr22", "Asobo_SR22") with { AircraftConfigs = [] });

        Assert.Null(Assert.Single(Wall(w).Cards).TitleCode);
    }

    [Fact]
    public void A_livery_card_replaces_the_built_in_card_and_the_other_ids_stay()
    {
        var w = NewWorld();
        w.SimManaged(BuiltIn("asobo-aircraft-c152", "Asobo_C152"));
        w.SimManaged(BuiltIn("asobo-aircraft-dv20", "Asobo_DV20"));
        var before = Wall(w).Cards.Single(c => c.BuiltIns[0].Name.Value == "asobo-aircraft-dv20").Id;
        w.Add(Aircraft("a-red", [("C152_Red", "Asobo_C152")]));

        var cards = Wall(w).Cards;

        Assert.Equal(2, cards.Count);
        Assert.True(cards.Single(c => c.BuiltIns[0].Name.Value == "asobo-aircraft-c152").IsStored);
        Assert.Equal(before, cards.Single(c => !c.IsStored).Id);
    }

    [Fact]
    public void An_add_on_aircraft_names_the_card_it_shares_with_a_built_in_livery()
    {
        var w = LiveryWorld();
        w.Add(Titled(Aircraft("z-addon", [("Addon", null)]), "Zulu Addon"));
        w.Group(Category.Aircraft, "a-red", "z-addon");

        var card = CardOf(Wall(w), "z-addon");

        Assert.Equal("Zulu Addon", card.Name);
        Assert.NotEqual("Asobo Studio", CardCredit.Of(card).Creator);
    }
}
