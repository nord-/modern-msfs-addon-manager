using AddonManager.Core.Cards;
using AddonManager.Core.Community;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using AddonManager.Core.Tests.Cards;
using AddonManager.Core.Tests.Fakes;
using static AddonManager.Core.Tests.Content.ContentBuilder;

namespace AddonManager.Core.Tests.State;

public class LibraryEditorTests
{
    private static readonly LibraryRoot LibB = new(@"C:\B", LibraryRoot.AllSections);
    private static readonly PackageName PB = new("b");
    private static readonly PackageState StateOfB = new() { Memo = new PackageMemo(@"C:\B\b", PackageSource.Library, "B", null, null, null, [], [], AircraftRole.None, []) };

    private readonly InMemoryUserStateStore store = new();
    private readonly LibraryEditor editor;
    private readonly UserState state = new();

    public LibraryEditorTests() => editor = new LibraryEditor(store);

    /// <summary>Registers a Library for each of its sections: a new folder is added with the first, the rest add their section.</summary>
    private void Register(UserState target, LibraryRoot library)
    {
        foreach (var section in library.Sections)
            editor.RegisterLibrary(target, library.Path, section);
    }

    private void Unregister(UserState target, LibraryRoot library)
    {
        foreach (var section in library.Sections)
            editor.UnregisterLibrary(target, library.Path, section);
    }

    [Fact]
    public void Registering_a_library_only_edits_the_list()
    {
        state.Packages[PB] = StateOfB;
        var packages = new Dictionary<PackageName, PackageState>(state.Packages);

        Register(state, LibB);

        Assert.Equal(LibB, state.Libraries.Last());
        Assert.Equal(LibB.Sections, state.Libraries.Last().Sections);
        Assert.Equal(LibB.Sections, store.Load().Libraries.Last().Sections);
        Assert.Equal(LibB, store.Load().Libraries.Last());
        Assert.Equal(packages, state.Packages);
    }

    [Fact]
    public void Registering_a_registered_section_saves_nothing()
    {
        state.Libraries.Add(new LibraryRoot(LibB.Path, [Category.Scenery]));
        var saves = store.SaveCount;

        editor.RegisterLibrary(state, @"c:\b\", Category.Scenery);

        Assert.Equal(saves, store.SaveCount);
        Assert.Equal([Category.Scenery], state.Libraries.Single().Sections);
    }

    [Fact]
    public void Unregistering_a_library_keeps_user_data()
    {
        Register(state, LibB);
        state.Packages[PB] = StateOfB;
        var before = state.Packages[PB];

        Unregister(state, LibB);

        Assert.DoesNotContain(LibB, state.Libraries);
        Assert.Equal(before, state.Packages[PB]);
    }

    [Fact]
    public void Registering_a_known_folder_for_another_section_keeps_its_position()
    {
        state.Libraries.AddRange([new LibraryRoot(LibB.Path, [Category.Scenery]), new LibraryRoot(@"C:\Sim\Addons", [Category.Scenery])]);
        state.Packages[PB] = StateOfB;

        editor.RegisterLibrary(state, LibB.Path, Category.Other);

        Assert.Equal([LibB.Path, @"C:\Sim\Addons"], state.Libraries.Select(l => l.Path));
        Assert.Equal([Category.Scenery, Category.Other], state.Libraries[0].Sections);
        Assert.Equal(StateOfB, state.Packages[PB]);
        Assert.Equal(state.Libraries[0].Sections, store.Load().Libraries[0].Sections);
    }

    [Fact]
    public void Registering_scenery_for_a_known_folder_then_settling_gives_one_eham_card()
    {
        var w = new World();
        w.Library(@"C:\Sim\Addons", Category.Other);
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.Place();
        Assert.Empty(w.State.Cards);

        editor.RegisterLibrary(w.State, @"C:\Sim\Addons", Category.Scenery);
        w.Place();

        var card = Assert.Single(w.State.Cards);
        Assert.Equal(Category.Scenery, card.Section);
        Assert.Equal(CardTab.Airports, card.Tab);
        Assert.Equal([Code("EHAM")], card.Codes);
    }

    [Fact]
    public void Removing_a_section_keeps_the_cards_and_the_linked_entries()
    {
        var w = new World();
        w.Library(@"C:\Sim\Addons", Category.Scenery, Category.Other);
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.Linked("eham-x");
        w.Place();
        var card = Assert.Single(w.State.Cards);

        editor.UnregisterLibrary(w.State, @"C:\Sim\Addons", Category.Scenery);

        Assert.Equal([Category.Other], w.State.Libraries.Single().Sections);
        Assert.Same(card, Assert.Single(w.State.Cards));
        Assert.Equal(EntryCase.Linked, Assert.Single(w.Input().Community).Case);
    }

    [Fact]
    public void Removing_the_last_section_turns_the_links_into_other_entries_and_keeps_the_cards()
    {
        var w = new World();
        w.Library(@"C:\Sim\Addons", Category.Scenery);
        w.Add(Scenery("eham-x", ["EHAM"]));
        w.Linked("eham-x");
        w.Place();
        var card = Assert.Single(w.State.Cards);

        editor.UnregisterLibrary(w.State, @"C:\Sim\Addons", Category.Scenery);

        Assert.Empty(w.State.Libraries);
        Assert.Same(card, Assert.Single(w.State.Cards));
        Assert.Equal(EntryCase.Other, Assert.Single(w.Input().Community).Case);
        Assert.Contains(new PackageName("eham-x"), w.State.Packages.Keys);
    }
}
