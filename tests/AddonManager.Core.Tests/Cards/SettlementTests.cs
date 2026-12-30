using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using static AddonManager.Core.Tests.Content.ContentBuilder;

namespace AddonManager.Core.Tests.Cards;

public sealed class SettlementTests
{
    private const string Addons = @"C:\Sim\Addons";

    private static World NewWorld()
    {
        var w = new World();
        w.Library(Addons);
        return w;
    }

    private static PackageName Name(string n) => new(n);

    private static PackageKey Key(string n) => PackageKey.Folder(Name(n));

    private static HashSet<string> Paths(params string[] paths)
        => new(paths.Select(p => PathNormalizer.Normalize(p)), StringComparer.OrdinalIgnoreCase);

    private static PackageMemo MemoAt(string path)
        => new(path, PackageSource.Library, "Gone", "SCENERY", null, null, [], []);

    [Fact]
    public void Settling_refuses_an_unfinished_scan()
    {
        var w = NewWorld();
        w.Add(Scenery("a"));

        Assert.Throws<ArgumentException>(() => Settlement.Apply(w.State, w.Input(scanComplete: false), World.Now));
        Assert.Empty(w.State.Cards);
    }

    [Fact]
    public void Settling_refuses_an_input_that_was_not_reanalysed()
    {
        var w = NewWorld();
        w.Add(Scenery("a", ["EHAM"]));
        var input = w.Input();
        var raw = new BoardInput(input.Index, input.Community, input.Contents, input.Analysis, true);

        Assert.Throws<ArgumentException>(() => Settlement.Apply(w.State, raw, World.Now));
        Assert.Empty(w.State.Cards);
        Assert.All(w.State.Packages.Values, p => Assert.Null(p.Memo));
    }

    [Fact]
    public void A_package_is_placed_by_its_content_section()
    {
        var w = NewWorld();
        w.Add(Scenery("a", hasBgl: false));
        w.Add(Build("misc", "MISC"));
        w.Add(Aircraft("plane", [("Plane", null)]));

        Settlement.Apply(w.State, w.Input(), World.Now);

        Assert.Equal(Category.Scenery, w.State.CardOf(Key("a"))!.Section);
        Assert.Equal(Category.Other, w.State.CardOf(Key("misc"))!.Section);
        Assert.Equal(Category.Aircraft, w.State.CardOf(Key("plane"))!.Section);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void A_package_whose_aircraft_shows_up_later_moves_to_that_card_unless_the_user_edited_its_own(bool named, int cards)
    {
        var w = NewWorld();
        w.Add(Aircraft("plane", [("P", null)]));
        w.Add(Aircraft("livery", [("P_Red", "P")]));
        // As saved by an older version: a card each, and no place remembered.
        w.Group(Category.Aircraft, "plane");
        var own = w.Group(Category.Aircraft, "livery");
        own.Name = named ? "Mine" : null;
        own.RemoveTag("Aircraft", fromFolder: true);
        w.Place();

        Assert.Equal(cards, w.State.Cards.Count);
        Assert.Contains("Aircraft", w.State.CardOf(Key("livery"))!.RemovedTags);
        Assert.False(w.Place());
    }

    [Fact]
    public void A_livery_the_user_split_off_stays_when_its_aircraft_is_away_for_one_scan()
    {
        var w = NewWorld();
        var plane = Aircraft("plane", [("P", null)]);
        w.Add(plane);
        w.Add(Aircraft("blue", [("P_Blue", "P")]));
        w.Add(Aircraft("red", [("P_Red", "P")]));
        w.Place();
        var split = w.State.NewCard(Category.Aircraft, [], World.Now);
        w.State.SetCard(Key("red"), split.Id);

        w.Without("plane");
        w.Place();
        w.Add(plane);
        w.Place();

        Assert.Equal(split.Id, w.State.CardOf(Key("red"))!.Id);
        Assert.Equal(w.State.CardOf(Key("blue"))!.Id, w.State.CardOf(Key("plane"))!.Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_livery_of_a_built_in_aircraft_goes_to_the_card_the_user_put_on_it(bool savedOnItsOwnCard)
    {
        var w = NewWorld();
        w.SimManaged(Aircraft("asobo-aircraft-c152", airplaneFolders: ["Asobo_C152"]));
        w.Add(Aircraft("panel", airplaneFolders: ["Unknown"]));
        w.Place();
        var linked = w.State.CardOf(Key("panel"))!;
        linked.BuiltIn = "asobo-aircraft-c152";

        w.Add(Aircraft("livery", [("C152_Red", "Asobo_C152")]));
        if (savedOnItsOwnCard)
        {
            w.Group(Category.Aircraft, "livery");
        }

        w.Place();

        Assert.Equal(linked.Id, w.State.CardOf(Key("livery"))!.Id);
        Assert.Single(w.State.Cards);
    }

    [Fact]
    public void A_package_with_a_read_error_gets_no_card()
    {
        var w = NewWorld();
        w.Add(Scenery("a"));
        w.Add(Scenery("b"));
        w.WithoutContent("a");

        // "a": its copy has no content. "b": it has a cached row, but its path is in Failed.
        var input = w.Input() with { Failed = Paths(Path.Combine(Addons, "b")) };
        Settlement.Apply(w.State, input, World.Now);

        Assert.Empty(w.State.Cards);
        Assert.All(["a", "b"], n => Assert.Null(w.State.Packages.GetValueOrDefault(Name(n))?.Memo));
        var board = BoardBuilder.Build(w.State, input);
        Assert.Empty(board.Cards);
    }

    [Fact]
    public void A_package_without_a_card_read_with_an_error_gets_no_card_when_its_section_is_registered()
    {
        var w = NewWorld();
        w.Add(Scenery("a", ["EHAM"]));
        w.State.Packages[Name("a")] = new PackageState();
        var input = w.Input() with { Failed = Paths(Path.Combine(Addons, "a")) };

        Settlement.Apply(w.State, input, World.Now);

        Assert.Empty(w.State.Cards);
        Assert.Null(w.State.CardOf(Key("a")));
    }

    [Fact]
    public void A_package_without_a_card_that_disappears_is_forgotten()
    {
        var w = NewWorld();
        w.State.Packages[Name("gone")] = new PackageState { Memo = MemoAt(Path.Combine(Addons, "gone")) };

        var changed = Settlement.Apply(w.State, w.Input(), World.Now);

        Assert.True(changed);
        Assert.False(w.State.Packages.ContainsKey(Name("gone")));
    }

    [Fact]
    public void A_package_without_a_card_on_an_unreachable_library_is_kept()
    {
        var w = new World();
        var library = w.Library(@"D:\Unplugged");
        var path = @"D:\Unplugged\away";
        w.State.Packages[Name("away")] = new PackageState { Memo = MemoAt(path) };
        w.Unreachable(library);

        Settlement.Apply(w.State, w.Input(), World.Now);

        Assert.True(w.State.Packages.ContainsKey(Name("away")));
    }

    [Fact]
    public void A_package_without_a_card_under_a_folder_discovery_could_not_read_is_kept()
    {
        var w = NewWorld();
        var path = Path.Combine(Addons, "Locked", "x");
        w.State.Packages[Name("x")] = new PackageState { Memo = MemoAt(path) };
        w.Inaccessible(Path.Combine(Addons, "Locked"));
        var input = w.Input();

        Settlement.Apply(w.State, input, World.Now);

        Assert.Equal(path, w.State.Packages[Name("x")].Memo!.Path);
    }

    [Fact]
    public void A_package_last_seen_under_no_library_is_forgotten_with_its_empty_card()
    {
        var w = NewWorld();
        var card = w.State.NewCard(Category.Scenery, [], World.Now);
        w.State.Packages[Name("a")] = new PackageState { CardId = card.Id, Memo = MemoAt(@"D:\Removed\a") };

        Assert.True(Settlement.Apply(w.State, w.Input(), World.Now));

        Assert.False(w.State.Packages.ContainsKey(Name("a")));
        Assert.Null(w.State.FindCard(card.Id));
    }

    [Fact]
    public void A_carded_package_under_an_unreachable_library_stays_not_found()
    {
        var w = NewWorld();
        w.Unreachable(w.State.Libraries[0]);
        var card = w.State.NewCard(Category.Scenery, [], World.Now);
        w.State.Packages[Name("a")] = new PackageState { CardId = card.Id, Memo = MemoAt(Path.Combine(Addons, "a")) };

        Settlement.Apply(w.State, w.Input(), World.Now);

        Assert.True(w.State.Packages.ContainsKey(Name("a")));
        var package = Assert.Single(Assert.Single(BoardBuilder.Build(w.State, w.Input()).Cards).Packages);
        Assert.Equal(Presence.NotFound, package.Presence);
    }

    [Fact]
    public void Memos_record_type_designators_and_airport_positions()
    {
        var w = NewWorld();
        w.Add(Scenery("a", fullRecords: [Rec("EHAM", "Schiphol", 52.3, 4.76)]));
        w.Add(Build("b", "MISC"));
        w.Add(Aircraft("plane", [("Plane", null)]) with
        {
            AircraftConfigs = [new AircraftConfig("Plane", null, "A320"), new AircraftConfig("Plane2", null, "A20N"), new AircraftConfig("Plane3", null)],
        });

        Settlement.Apply(w.State, w.Input(), World.Now);

        var scenery = Assert.IsType<PackageMemo>(w.State.Packages[Name("a")].Memo);
        Assert.Equal(new AirportRecord(Code("EHAM"), "Schiphol", new GeoPoint(52.3, 4.76)), Assert.Single(scenery.Airports));
        Assert.Equal(["A20N", "A320"], Assert.IsType<PackageMemo>(w.State.Packages[Name("plane")].Memo).TypeDesignators);
        Assert.Empty(Assert.IsType<PackageMemo>(w.State.Packages[Name("b")].Memo).TypeDesignators);
    }

    [Fact]
    public void WithLibraries_keeps_only_the_copies_under_the_remaining_libraries()
    {
        var w = NewWorld();
        var other = w.Library(@"D:\Lib2");
        w.Add(Scenery("a"));
        w.Add(Scenery("b"), library: other);

        var next = w.Input().WithLibraries([other]);

        Assert.Equal([Name("b")], next.Index.Names);
        Assert.Equal([other], next.Index.Libraries);
    }
}
