using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using static AddonManager.Core.Tests.Content.ContentBuilder;

namespace AddonManager.Core.Tests.Cards;

public sealed class AirportRingsTests
{
    private static World NewWorld()
    {
        var w = new World();
        w.Library(@"C:\Lib");
        return w;
    }

    private static void Generic(World w, params string[] codes) => w.Generic(codes);

    private static void Marketplace(World w, string code, string name = "asobo-airport") => w.Marketplace(code, name);

    private static void AddOn(World w, string name, params string[] codes) => w.AddOn(name, codes);

    private static IReadOnlyList<AirportRing> Rings(World w) => BoardBuilder.Build(w.State, w.Input()).Rings;

    private static AirportRing? Ring(World w, string code) => Rings(w).SingleOrDefault(r => r.Code == Code(code));

    [Theory]
    //           marketplace add-on  on     profile  expected colour    dashed
    [InlineData(true,  false, false, false, RingColor.Blue,   true)]
    [InlineData(true,  false, false, true,  RingColor.Blue,   false)]
    [InlineData(false, true,  true,  false, RingColor.Green,  true)]
    [InlineData(false, true,  true,  true,  RingColor.Green,  false)]
    [InlineData(false, true,  false, false, RingColor.Grey,   true)]
    [InlineData(false, true,  false, true,  RingColor.Grey,   false)]
    [InlineData(true,  true,  true,  false, RingColor.Yellow, true)]
    [InlineData(true,  true,  true,  true,  RingColor.Yellow, false)]
    [InlineData(true,  true,  false, true,  RingColor.Blue,   false)]
    [InlineData(false, false, false, true,  RingColor.Blue,   false)]   // a generic airport with a profile
    public void The_colour_and_the_line_follow_the_table(bool marketplace, bool addOn, bool on, bool profile, RingColor color, bool dashed)
    {
        var w = NewWorld();
        Generic(w, "ESSA");
        if (marketplace)
            Marketplace(w, "ESSA");
        if (addOn)
            AddOn(w, "addon", "ESSA");
        if (on)
            w.Linked("addon");
        if (profile)
            w.Profile("essa-gsx", "ESSA", knownAirport: false);
        w.Place();

        var ring = Assert.IsType<AirportRing>(Ring(w, "ESSA"));
        Assert.Equal((color, dashed), (ring.Color, ring.Dashed));
    }

    [Fact]
    public void A_generic_airport_without_a_profile_has_no_ring()
    {
        var w = NewWorld();
        Generic(w, "ESSA");

        Assert.Empty(Rings(w));
    }

    [Fact]
    public void Two_profiles_give_a_solid_line()
    {
        var w = NewWorld();
        Generic(w, "ESSA");
        w.Profile("essa-one", "ESSA", knownAirport: false);
        w.Profile("essa-two", "ESSA", knownAirport: false);
        w.Place();

        Assert.False(Ring(w, "ESSA")!.Dashed);
    }

    [Fact]
    public void Without_a_gsx_folder_every_line_is_solid()
    {
        var w = NewWorld();
        w.GsxFolderFound = false;
        Marketplace(w, "ESSA");

        Assert.False(Ring(w, "ESSA")!.Dashed);
    }

    [Fact]
    public void An_airport_without_a_position_has_no_ring()
    {
        var w = NewWorld();
        w.SimManaged(Scenery("asobo-airport", records: ["ESSA"]));

        Assert.Empty(Rings(w));
    }

    [Fact]
    public void A_not_found_add_on_does_not_count()
    {
        var w = NewWorld();
        AddOn(w, "addon", "ESSA");
        w.Place();
        w.Without("addon");

        Assert.Null(Ring(w, "ESSA"));

        Marketplace(w, "ESSA");

        Assert.Equal(RingColor.Blue, Ring(w, "ESSA")!.Color);
    }

    [Fact]
    public void Each_code_of_a_merged_card_follows_its_own_packages()
    {
        var w = NewWorld();
        AddOn(w, "schiphol", "EHAM");
        AddOn(w, "rotterdam", "EHRD");
        w.Linked("schiphol");
        var card = w.State.NewCard(Category.Scenery, [Code("EHAM"), Code("EHRD")], World.Now);
        w.State.SetCard(PackageKey.Folder(new PackageName("schiphol")), card.Id);
        w.State.SetCard(PackageKey.Folder(new PackageName("rotterdam")), card.Id);

        var eham = Ring(w, "EHAM")!;
        var ehrd = Ring(w, "EHRD")!;

        Assert.Equal((RingColor.Green, card.Id), (eham.Color, eham.CardId));
        Assert.Equal((RingColor.Grey, card.Id), (ehrd.Color, ehrd.CardId));
    }

    [Fact]
    public void A_code_the_user_typed_counts_for_every_add_on_of_the_card()
    {
        var w = NewWorld();
        Generic(w, "ESSA");
        w.Add(Scenery("plain"));
        w.Linked("plain");
        var card = w.State.NewCard(Category.Scenery, [Code("ESSA")], World.Now);
        w.State.SetCard(PackageKey.Folder(new PackageName("plain")), card.Id);

        var ring = Ring(w, "ESSA")!;

        Assert.Equal((RingColor.Green, card.Id), (ring.Color, ring.CardId));
    }

    [Fact]
    public void A_merged_profiles_code_is_not_a_typed_one()
    {
        var w = NewWorld();
        Generic(w, "ESSA", "ESGG");
        AddOn(w, "addon", "ESSA");
        w.Linked("addon");
        w.Profile("esgg-gsx", "ESGG", knownAirport: false);
        var card = w.State.NewCard(Category.Scenery, [Code("ESGG"), Code("ESSA")], World.Now);
        w.State.SetCard(PackageKey.Folder(new PackageName("addon")), card.Id);
        w.State.SetCard(new PackageKey(PackageKind.GsxProfile, new PackageName("esgg-gsx")), card.Id);

        Assert.Equal(RingColor.Blue, Ring(w, "ESGG")!.Color);
        Assert.Equal(RingColor.Green, Ring(w, "ESSA")!.Color);
    }

    [Fact]
    public void A_typed_code_with_a_profile_still_counts_for_an_add_on_without_codes()
    {
        var w = NewWorld();
        Generic(w, "ESSA");
        w.Add(Scenery("plain"));
        w.Linked("plain");
        w.Profile("essa-gsx", "ESSA", knownAirport: false);
        var card = w.State.NewCard(Category.Scenery, [Code("ESSA")], World.Now);
        w.State.SetCard(PackageKey.Folder(new PackageName("plain")), card.Id);
        w.State.SetCard(new PackageKey(PackageKind.GsxProfile, new PackageName("essa-gsx")), card.Id);

        Assert.Equal(RingColor.Green, Ring(w, "ESSA")!.Color);
    }

    [Fact]
    public void An_add_on_on_a_card_outside_scenery_keeps_its_ring()
    {
        var w = NewWorld();
        AddOn(w, "addon", "ESSA");
        w.Linked("addon");
        var card = w.Group(Category.Other, "addon");

        var ring = Ring(w, "ESSA")!;

        Assert.Equal((RingColor.Green, card.Id), (ring.Color, ring.CardId));
    }

    [Fact]
    public void A_profile_on_a_card_without_its_code_still_opens_that_card()
    {
        var w = NewWorld();
        Generic(w, "ESSA");
        w.Profile("essa-gsx", "ESSA", knownAirport: false);
        w.Place();
        var card = Assert.Single(w.State.Cards);
        card.RemoveCode(Code("ESSA"));

        var ring = Ring(w, "ESSA")!;

        Assert.Equal((RingColor.Blue, false, card.Id), (ring.Color, ring.Dashed, ring.CardId));
    }

    [Fact]
    public void A_marketplace_airport_without_an_add_on_has_its_built_in_card()
    {
        var w = NewWorld();
        var content = Scenery("asobo-airport", creator: "Asobo", fullRecords: [World.At("ESSA", "Arlanda")]);
        w.SimManaged(content with { Manifest = content.Manifest with { PackageVersion = "1.0.0" }, ThumbnailPath = @"C:\t.jpg" });

        var ring = Ring(w, "ESSA")!;
        var card = Assert.Single(BoardBuilder.Build(w.State, w.Input()).Cards);

        Assert.Equal((card.Id, "Arlanda", new GeoPoint(59, 17)), (ring.CardId, ring.Name, ring.Position));
        Assert.Equal((false, CardTab.Airports, "ESSA Arlanda", @"C:\t.jpg"), (card.IsStored, card.Tab, card.Name, card.ImagePath));
        Assert.Equal(new CardCredit("Asobo", "1.0.0"), CardCredit.Of(card));
        Assert.Empty(w.State.Cards);
    }

    [Fact]
    public void A_marketplace_airport_opens_the_add_on_card_that_was_moved_out_of_scenery()
    {
        var w = NewWorld();
        Marketplace(w, "ESSA");
        w.Add(Scenery("essa-x", ["ESSA"]));
        w.Place();
        var card = Assert.Single(w.State.Cards);
        card.Section = Category.Other;

        Assert.Equal(card.Id, Ring(w, "ESSA")!.CardId);
    }

    [Fact]
    public void Rings_are_sorted_by_code()
    {
        var w = NewWorld();
        Marketplace(w, "ESSB", "asobo-bromma");
        Marketplace(w, "ESSA");

        Assert.Equal([Code("ESSA"), Code("ESSB")], Rings(w).Select(r => r.Code));
    }
}
