using AddonManager.Core.Content;
using static AddonManager.Core.Tests.Content.ContentBuilder;

namespace AddonManager.Core.Tests.Content;

public class AircraftIndexTests
{
    private const PackageSource SimManaged = PackageSource.SimManaged;

    private static PackageContent C152() => Aircraft("asobo-aircraft-c152", airplaneFolders: ["Asobo_C152"], source: SimManaged);

    private static AircraftPlace? PlaceOf(PackageContent content, params PackageContent[] others)
        => AircraftIndex.Build([content, .. others]).PlaceOf(content);

    private static AircraftPlace Container(string name) => new(AircraftPlaceKind.Container, name);

    private static AircraftPlace BuiltIn(string name) => new(AircraftPlaceKind.BuiltIn, name);

    [Fact]
    public void A_provider_goes_by_its_first_container()
        => Assert.Equal(Container("a_two"), PlaceOf(Aircraft("multi", cfgs: [("B_One", null), ("a_two", null)])));

    [Fact]
    public void Encrypted_folders_and_variants_are_provided()
    {
        Assert.Equal(Container("TP_X"), PlaceOf(Aircraft("x", encryptedFolders: ["TP_X"], cfgs: [("TP_X_Variant", "TP_X")])));
        Assert.Equal(Container("Own"), PlaceOf(Aircraft("mixed", cfgs: [("Own", null), ("Own_Livery", "Foreign")])));
    }

    [Fact]
    public void A_livery_of_a_built_in_aircraft_goes_by_the_built_in_package()
    {
        var livery = Aircraft("c152-livery", cfgs: [("C152_Red", "asobo_c152"), ("C152_RedFloat", "C152_Red")]);
        var index = AircraftIndex.Build([livery, C152()]);

        Assert.Equal(BuiltIn("asobo-aircraft-c152") with { Extends = true }, index.PlaceOf(livery));
        Assert.Equal("asobo-aircraft-c152", index.BuiltIn("ASOBO-aircraft-c152")!.Name.Value);
        Assert.Null(index.BuiltIn("c152-livery"));
    }

    [Fact]
    public void The_first_base_by_name_that_is_built_in_wins_and_of_two_providers_the_first_by_name()
    {
        var other = Aircraft("asobo-aircraft-x", airplaneFolders: ["Asobo_C152"], source: SimManaged);
        var livery = Aircraft("livery", cfgs: [("L_B", "Asobo_C152"), ("L_A", "Addon_Base")]);

        Assert.Equal(BuiltIn("asobo-aircraft-c152") with { Extends = true }, PlaceOf(livery, other, C152()));
    }

    [Fact]
    public void A_livery_of_an_add_on_aircraft_goes_by_its_container()
        => Assert.Equal(Container("Aerosoft_CRJ_900") with { Extends = true }, PlaceOf(
            Aircraft("sas", cfgs: [("SAS_EIGEH", "Aerosoft_CRJ_900")]),
            Aircraft("aerosoft-crj", cfgs: [("Aerosoft_CRJ_900", null)])));

    [Fact]
    public void A_livery_of_any_variant_goes_with_the_aircraft()
        => Assert.Equal(Container("CRJ_1000") with { Extends = true }, PlaceOf(
            Aircraft("sas", cfgs: [("SAS", "CRJ_900")]),
            Aircraft("crj", cfgs: [("CRJ_900", null), ("CRJ_1000", null)])));

    [Fact]
    public void A_livery_goes_with_the_aircraft_and_not_with_a_mod_of_one_variant_that_sorts_first()
        => Assert.Equal(Container("P_A") with { Extends = true }, PlaceOf(
            Aircraft("livery", cfgs: [("Red", "P_B")]),
            Aircraft("a-mod", cfgs: [("P_B", null)]),
            Aircraft("plane", cfgs: [("P_A", null), ("P_B", null)])));

    [Fact]
    public void A_package_without_a_cfg_adds_to_the_aircraft_whose_folder_it_fills()
    {
        var cabin = Aircraft("cabin", airplaneFolders: ["FlyByWire_A320_NEO"]);

        Assert.Equal(Container("FlyByWire_A320_NEO") with { Extends = true },
            PlaceOf(cabin, Aircraft("fbw", cfgs: [("FlyByWire_A320_NEO", null)])));
        Assert.Equal(BuiltIn("asobo-aircraft-c152") with { Extends = true },
            PlaceOf(Aircraft("seats", airplaneFolders: ["Asobo_C152"]), C152()));
        Assert.Null(PlaceOf(cabin));
    }

    [Fact]
    public void A_package_that_provides_a_built_in_container_is_a_mod_of_that_aircraft()
    {
        Assert.Equal(BuiltIn("asobo-aircraft-c152"), PlaceOf(Aircraft("mge-c152", cfgs: [("Asobo_C152", null)]), C152()));
        Assert.Equal(Container("Asobo_C152"), PlaceOf(Aircraft("own-too", cfgs: [("Asobo_C152", null), ("Own", null)]), C152()));
    }

    [Fact]
    public void Instruments_air_traffic_scenery_and_built_in_packages_have_no_place()
    {
        Assert.Null(PlaceOf(Aircraft("pms50", cfgs: [("X", null)], contentType: "INSTRUMENTS")));
        Assert.Null(PlaceOf(Aircraft("traffic", cfgs: [("X", null)], isAirTraffic: true)));
        Assert.Null(PlaceOf(Aircraft("scenery", cfgs: [("X", null)], contentType: "SCENERY")));
        Assert.Null(PlaceOf(C152()));
    }

    [Fact]
    public void Container_names_ignore_case()
    {
        Assert.True(Container("Cessna").SameAs(Container("CESSNA")));
        Assert.False(Container("Cessna").SameAs(BuiltIn("Cessna")));
        Assert.False(Container("Cessna").SameAs(null));
    }
}
