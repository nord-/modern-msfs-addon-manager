using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.Tests.Fakes;
using static AddonManager.Core.Tests.Content.ContentBuilder;

namespace AddonManager.Core.Tests.Cards;

public sealed class CardTagsTests
{
    private readonly World w = new();
    private readonly CardEditor editor = new(new InMemoryUserStateStore(), TimeProvider.System);

    public CardTagsTests() => w.Library(@"C:\Sim\Addons\");

    private void Add(string folder, string name, params string[] codes)
    {
        w.Add(Scenery(name, codes), Path.Combine(folder, name));
        w.Place();
    }

    private Card CardOf(string package)
        => BoardBuilder.Build(w.State, w.Input()).CardOf(PackageKey.Folder(new PackageName(package)))!;

    private void RemoveTag(long card, string tag) => editor.RemoveTag(w.State, BoardBuilder.Build(w.State, w.Input()), card, tag);

    private string Tags(string package) => string.Join(" ", CardOf(package).Tags);

    [Theory]
    [InlineData(@"scenery\europe", "europe scenery")]
    [InlineData(@"Community\scenery", "scenery")]
    [InlineData("", "")]
    public void The_folders_between_the_library_and_the_package_are_tags(string folder, string tags)
    {
        Add(folder, "essa-x", "ESSA");

        Assert.Equal(tags, Tags("essa-x"));
    }

    [Fact]
    public void The_packages_of_a_card_share_its_tags_whatever_their_case()
    {
        Add(@"scenery\europe", "essa-x", "ESSA");
        Add(@"Scenery\sweden", "essa-y", "ESSA");

        Assert.Equal("europe scenery sweden", Tags("essa-x"));
    }

    [Fact]
    public void Added_and_removed_tags_survive_a_rescan_and_a_removed_one_can_be_added_again()
    {
        Add(@"scenery\europe", "essa-x", "ESSA");
        var id = CardOf("essa-x").Id;

        editor.AddTag(w.State, id, "  favourite ");
        editor.AddTag(w.State, id, " ");
        RemoveTag(id, "SCENERY");
        w.Place();
        Assert.Equal("europe favourite", Tags("essa-x"));

        RemoveTag(id, "favourite");
        editor.AddTag(w.State, id, "scenery");
        Assert.Equal("europe scenery", Tags("essa-x"));
    }

    [Fact]
    public void A_not_found_package_keeps_its_tags()
    {
        Add(@"scenery\europe", "essa-x", "ESSA");
        w.Without("essa-x");

        Assert.Equal("europe scenery", Tags("essa-x"));
    }

    [Fact]
    public void A_merged_card_has_the_added_tags_of_both_and_the_removed_ones_of_neither()
    {
        Add("europe", "essa-x", "ESSA");
        Add("europe", "esgg-x", "ESGG");
        var (into, from) = (CardOf("essa-x").Id, CardOf("esgg-x").Id);
        editor.AddTag(w.State, into, "one");
        RemoveTag(into, "two");
        editor.AddTag(w.State, from, "two");
        RemoveTag(from, "europe");

        editor.Merge(w.State, from, into);

        Assert.Equal("one two", Tags("essa-x"));
    }

    [Fact]
    public void Only_the_removal_of_a_folder_tag_is_remembered()
    {
        Add("europe", "essa-x", "ESSA");
        var id = CardOf("essa-x").Id;
        editor.AddTag(w.State, id, "mistake");

        RemoveTag(id, "mistake");
        RemoveTag(id, "EUROPE");

        Assert.Equal(["EUROPE"], w.State.FindCard(id)!.RemovedTags);
    }

    [Fact]
    public void A_tag_removed_everywhere_leaves_every_card_and_comes_back_only_with_a_new_add_on_in_its_folder()
    {
        Add("europe", "essa-x", "ESSA");
        Add("asia", "rjtt-x", "RJTT");
        editor.AddTag(w.State, CardOf("rjtt-x").Id, "Europe");

        editor.RemoveTagEverywhere(w.State, BoardBuilder.Build(w.State, w.Input()), "EUROPE");

        Assert.Equal("", Tags("essa-x"));
        Assert.Equal("asia", Tags("rjtt-x"));
        // Only the folder's card has to remember it.
        Assert.Empty(w.State.FindCard(CardOf("rjtt-x").Id)!.RemovedTags);

        Add("europe", "ekch-x", "EKCH");
        Assert.Equal("", Tags("essa-x"));
        Assert.Equal("europe", Tags("ekch-x"));
    }
}
