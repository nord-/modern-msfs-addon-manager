using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.Tests.Fakes;
using static AddonManager.Core.Tests.Content.ContentBuilder;

namespace AddonManager.Core.Tests.Cards;

public sealed class CardEditorTests
{
    private const string LibPath = @"C:\Sim\Addons";

    private static World NewWorld()
    {
        var w = new World();
        w.Library(LibPath);
        return w;
    }

    private static PackageKey Key(string n) => PackageKey.Folder(new PackageName(n));

    private static Board Wall(World w) => BoardBuilder.Build(w.State, w.Input());

    private static CardRecord CardOf(World w, string package) => Assert.IsType<CardRecord>(w.State.CardOf(Key(package)));

    private static (CardEditor Editor, InMemoryUserStateStore Store) NewEditor()
    {
        var store = new InMemoryUserStateStore();
        return (new CardEditor(store, TimeProvider.System), store);
    }

    private static World AirportsWorld()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", ["EHAM"], title: "Schiphol"));
        w.Add(Scenery("essa-x", ["ESSA"], title: "Arlanda"));
        w.Place();
        return w;
    }

    [Fact]
    public void A_merge_refused_by_a_locked_file_leaves_the_state_unchanged()
    {
        var w = AirportsWorld();
        var board = Wall(w);
        var target = CardOf(w, "eham-x");
        var dragged = CardOf(w, "essa-x");
        var (editor, store) = NewEditor();
        store.RefuseWith = new IOException("locked");
        var before = Shape(w);

        Assert.Throws<IOException>(() => editor.Merge(w.State, dragged.Id, target.Id));

        Assert.Equal(before, Shape(w));
        Assert.Equal(0, store.SaveCount);
    }

    private static string Shape(World w) => string.Join(";", w.State.Cards.OrderBy(c => c.Id).Select(c =>
        $"{c.Id}|{c.Name}|{c.ImagePath}|{string.Join(",", c.Codes)}|{string.Join(",", w.State.PackagesOn(c.Id))}"));

    [Fact]
    public void Merge_keeps_the_name_computed()
    {
        var w = AirportsWorld();
        var target = CardOf(w, "eham-x");
        var dragged = CardOf(w, "essa-x");
        var (editor, store) = NewEditor();

        editor.Merge(w.State, dragged.Id, target.Id);

        Assert.Same(target, Assert.Single(w.State.Cards));
        Assert.Null(w.State.FindCard(dragged.Id));
        Assert.Equal([Key("eham-x"), Key("essa-x")], w.State.PackagesOn(target.Id));
        Assert.Null(target.Name);
        Assert.Null(target.ImagePath);
        Assert.Equal([Code("EHAM"), Code("ESSA")], target.Codes);
        Assert.Equal(1, store.SaveCount);
    }

    [Fact]
    public void Merging_a_card_into_itself_or_an_unknown_card_throws_and_changes_nothing()
    {
        var w = AirportsWorld();
        var board = Wall(w);
        var a = CardOf(w, "eham-x");
        var b = CardOf(w, "essa-x");
        var (editor, store) = NewEditor();

        Assert.Throws<ArgumentException>(() => editor.Merge(w.State, a.Id, a.Id));
        Assert.Throws<ArgumentException>(() => editor.Merge(w.State, a.Id, 99));
        Assert.Throws<ArgumentException>(() => editor.Merge(w.State, 99, a.Id));

        Assert.Equal(2, w.State.Cards.Count);
        Assert.Equal([Key("eham-x")], w.State.PackagesOn(a.Id));
        Assert.Equal([Key("essa-x")], w.State.PackagesOn(b.Id));
        Assert.Null(a.Name);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void After_merging_ehrd_into_eham_a_later_ehrd_package_joins_the_merged_card()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.Add(Scenery("ehrd-x", ["EHRD"]));
        w.Place();
        var board = Wall(w);
        var target = CardOf(w, "eham-x");
        var (editor, _) = NewEditor();
        editor.Merge(w.State, CardOf(w, "ehrd-x").Id, target.Id);

        w.Add(Scenery("ehrd-y", ["EHRD"]));
        w.Place();

        Assert.Equal([Code("EHAM"), Code("EHRD")], target.Codes);
        Assert.Equal(target.Id, CardOf(w, "ehrd-y").Id);
        Assert.Single(w.State.Cards);
    }

    [Fact]
    public void A_duplicate_eham_card_merged_away_does_not_come_back()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.Add(Scenery("pair-x", ["EHAM", "EHGG"]));
        var target = w.Group(Category.Scenery, "eham-x");
        target.AddCode(Code("EHAM"));
        var dragged = w.Group(Category.Scenery, "pair-x");
        dragged.AddCode(Code("EHAM"));
        dragged.AddCode(Code("EHGG"));
        var (editor, _) = NewEditor();
        editor.Merge(w.State, dragged.Id, target.Id);

        w.Add(Scenery("pair-y", ["EHAM", "EHGG"]));
        w.Place();

        Assert.Equal([Code("EHAM"), Code("EHGG")], target.Codes);
        Assert.Equal(target.Id, CardOf(w, "pair-y").Id);
        Assert.Single(w.State.Cards);
    }

    [Fact]
    public void Moving_a_card_into_scenery_gives_it_the_icao_codes_its_packages_share()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-a", ["EHAM"]));
        w.Add(Scenery("eham-b", ["EHAM"]));
        w.Place();
        var card = w.Group(Category.Other, "eham-a", "eham-b");
        var (editor, _) = NewEditor();

        editor.MoveToSection(w.State, w.Input(), card.Id, Category.Scenery);

        Assert.Equal(Category.Scenery, card.Section);
        Assert.Equal([Code("EHAM")], card.Codes);
    }

    [Fact]
    public void Moving_a_card_whose_packages_differ_into_scenery_gives_no_icao_codes()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.Add(Scenery("ehrd-x", ["EHRD"]));
        w.Place();
        var card = w.Group(Category.Other, "eham-x", "ehrd-x");
        var (editor, _) = NewEditor();

        editor.MoveToSection(w.State, w.Input(), card.Id, Category.Scenery);

        Assert.Equal(Category.Scenery, card.Section);
        Assert.Empty(card.Codes);
        Assert.Equal(CardTab.Landscapes, Wall(w).Find(card.Id)!.Tab);
    }

    [Fact]
    public void A_card_without_package_summaries_moved_into_scenery_lands_on_landscapes()
    {
        var w = NewWorld();
        var card = w.Group(Category.Other, "ghost");
        var (editor, _) = NewEditor();

        editor.MoveToSection(w.State, w.Input(), card.Id, Category.Scenery);

        Assert.Equal(Category.Scenery, card.Section);
        Assert.Empty(card.Codes);
    }

    [Fact]
    public void Moving_a_card_to_its_own_section_changes_nothing_and_saves_nothing()
    {
        var w = AirportsWorld();
        var card = CardOf(w, "eham-x");
        var (editor, store) = NewEditor();

        editor.MoveToSection(w.State, w.Input(), card.Id, Category.Scenery);

        Assert.Equal([Code("EHAM")], card.Codes);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void A_moved_card_keeps_its_packages_sections()
    {
        var w = AirportsWorld();
        var card = CardOf(w, "eham-x");
        var (editor, _) = NewEditor();

        editor.MoveToSection(w.State, w.Input(), card.Id, Category.Aircraft);

        Assert.Equal(Category.Scenery, PackageCatalog.Build(w.State, w.Input())[new PackageName("eham-x")].Section);
    }

    [Fact]
    public void Split_is_refused_on_the_only_package()
    {
        var w = AirportsWorld();
        var card = CardOf(w, "eham-x");
        var (editor, store) = NewEditor();

        Assert.Throws<InvalidOperationException>(() => editor.Split(w.State, card.Id, Key("eham-x")));

        Assert.Equal(2, w.State.Cards.Count);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void Split_gives_the_package_a_new_card_in_the_same_section()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-a", ["EHAM"]));
        w.Add(Scenery("eham-b", ["EHAM"]));
        var source = w.Group(Category.Scenery, "eham-a", "eham-b");
        var (editor, store) = NewEditor();

        var id = editor.Split(w.State, source.Id, Key("eham-b"));

        var created = Assert.IsType<CardRecord>(w.State.FindCard(id));
        Assert.Equal([Key("eham-b")], w.State.PackagesOn(created.Id));
        Assert.Equal([Key("eham-a")], w.State.PackagesOn(source.Id));
        Assert.Equal(source.Section, created.Section);
        Assert.Empty(created.Codes);
        Assert.Equal(1, store.SaveCount);
    }

    [Fact]
    public void The_only_package_of_a_card_or_one_on_another_card_cannot_be_moved_out()
    {
        var w = AirportsWorld();
        var card = CardOf(w, "eham-x");
        var (editor, store) = NewEditor();

        Assert.Throws<InvalidOperationException>(() => editor.Split(w.State, card.Id, Key("eham-x")));
        Assert.Throws<InvalidOperationException>(() => editor.Split(w.State, card.Id, Key("essa-x")));
        Assert.Throws<ArgumentException>(() => editor.Split(w.State, 99, Key("eham-x")));

        Assert.Equal(2, w.State.Cards.Count);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void Rename_and_image_set_and_clear_the_users_values()
    {
        var w = AirportsWorld();
        var card = CardOf(w, "eham-x");
        var (editor, store) = NewEditor();

        editor.Rename(w.State, card.Id, "My Schiphol");
        editor.SetImage(w.State, card.Id, @"C:\img\a.png");

        var shown = Assert.IsType<Card>(Wall(w).Find(card.Id));
        Assert.Equal("My Schiphol", shown.Name);
        Assert.Equal(@"C:\img\a.png", shown.ImagePath);

        editor.Rename(w.State, card.Id, "  ");
        editor.SetImage(w.State, card.Id, null);

        Assert.Null(card.Name);
        Assert.Null(card.ImagePath);
        Assert.Equal(4, store.SaveCount);
        Assert.Throws<ArgumentException>(() => editor.Rename(w.State, 99, "x"));
    }

    private static World TwoSceneryCards()
    {
        var w = NewWorld();
        w.Add(Scenery("aa-x", ["EHAM"]));
        w.Add(Scenery("bb-x", ["ESSA"]));
        w.Add(Scenery("cc-x", ["ESGG"]));
        return w;
    }

    [Fact]
    public void An_ICAO_code_two_cards_hold_is_taken_by_the_oldest_card_whatever_the_list_order()
    {
        var w = TwoSceneryCards();
        var oldest = w.Group(Category.Scenery, "aa-x");
        var newer = w.Group(Category.Scenery, "bb-x");
        var target = w.Group(Category.Scenery, "cc-x");
        oldest.AddCode(Code("EHAM"));
        newer.AddCode(Code("EHAM"));
        w.State.Cards.Reverse();
        var (editor, store) = NewEditor();

        var outcome = editor.AddCode(w.State, Wall(w), target.Id, "EHAM");

        Assert.Equal(CodeResult.Taken, outcome.Result);
        Assert.Equal(oldest.Id, outcome.Holder);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void A_card_outside_Scenery_is_never_the_holder_of_an_ICAO_code()
    {
        var w = TwoSceneryCards();
        var other = w.Group(Category.Other, "aa-x");
        other.Codes = [Code("EHAM")];
        var target = w.Group(Category.Scenery, "bb-x");
        var (editor, _) = NewEditor();

        var outcome = editor.AddCode(w.State, Wall(w), target.Id, "EHAM");

        Assert.Equal(CodeResult.Added, outcome.Result);
    }

    [Fact]
    public void Merge_takes_cards_on_different_tabs_of_one_section()
    {
        var w = AirportsWorld();
        w.Add(Scenery("hills-x", []));
        var hills = w.Group(Category.Scenery, "hills-x");
        var aircraft = w.Group(Category.Aircraft);
        var eham = CardOf(w, "eham-x");
        var (editor, store) = NewEditor();

        Assert.Throws<InvalidOperationException>(() => editor.Merge(w.State, aircraft.Id, eham.Id));
        Assert.Equal(0, store.SaveCount);
        editor.Merge(w.State, hills.Id, eham.Id);

        Assert.Equal([Key("eham-x"), Key("hills-x")], w.State.PackagesOn(eham.Id));
        Assert.Equal([Code("EHAM")], eham.Codes);
    }

    [Fact]
    public void A_card_moved_out_of_scenery_and_back_keeps_its_codes()
    {
        var w = NewWorld();
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.Profile("eham-gsx", "EHAM");
        w.SimManaged(Scenery("asobo-airport-eham", ["EHAM"]));
        w.Place();
        var card = CardOf(w, "eham-x");
        var (editor, _) = NewEditor();

        editor.MoveToSection(w.State, w.Input(), card.Id, Category.Other);

        var away = Assert.IsType<Card>(Wall(w).Find(card.Id));
        Assert.Empty(away.Codes);
        Assert.Empty(away.GsxAirports);
        Assert.Empty(away.BuiltIns);
        // The built-in airport has its own card meanwhile.
        Assert.False(Assert.Single(Wall(w).CardsAt(Code("EHAM"))).IsStored);

        editor.MoveToSection(w.State, w.Input(), card.Id, Category.Scenery);

        Assert.Equal([Code("EHAM")], Assert.IsType<Card>(Wall(w).Find(card.Id)).Codes);
    }

    [Theory]
    [InlineData("EHAM")]
    [InlineData("EHAM", "EHRD")]
    public void A_card_moved_back_to_scenery_joins_the_card_that_has_its_codes(params string[] codes)
    {
        var w = NewWorld();
        w.Add(Scenery("eham-old", ["EHAM"]));
        w.Place();
        var moved = CardOf(w, "eham-old");
        var (editor, _) = NewEditor();
        editor.MoveToSection(w.State, w.Input(), moved.Id, Category.Other);
        w.Add(Scenery("eham-new", codes));
        w.Place();
        var holder = CardOf(w, "eham-new");
        holder.Name = "Kept";

        editor.MoveToSection(w.State, w.Input(), moved.Id, Category.Scenery);

        Assert.Same(holder, Assert.Single(w.State.Cards));
        Assert.Equal([Key("eham-new"), Key("eham-old")], w.State.PackagesOn(holder.Id));
        Assert.Equal("Kept", holder.Name);
    }

    [Fact]
    public void A_card_moved_back_with_more_codes_than_any_other_card_stays_its_own()
    {
        var w = NewWorld();
        w.Add(Scenery("pair-x", ["EHAM", "EHRD"]));
        w.Place();
        var pair = CardOf(w, "pair-x");
        var (editor, _) = NewEditor();
        editor.MoveToSection(w.State, w.Input(), pair.Id, Category.Other);
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.Place();

        editor.MoveToSection(w.State, w.Input(), pair.Id, Category.Scenery);

        Assert.Equal(2, w.State.Cards.Count);
    }
}
