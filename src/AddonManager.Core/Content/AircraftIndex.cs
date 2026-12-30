using AddonManager.Core.Packages;

namespace AddonManager.Core.Content;

public enum AircraftPlaceKind { Container, BuiltIn }

/// <summary>
/// What an Aircraft Package is grouped by: the built-in aircraft it repaints, adds to or modifies (#74), or a Container, its own or
/// that of the aircraft it repaints or adds to.
/// </summary>
public sealed record AircraftPlace(AircraftPlaceKind Kind, string Name)
{
    /// <summary>A livery, or files added to another aircraft's Container: the card takes its name and credit from that aircraft.</summary>
    public bool Extends { get; init; }

    public bool SameAs(AircraftPlace? other) => other is not null && Kind == other.Kind && string.Equals(Name, other.Name, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Knows the built-in aircraft, and gives every other Aircraft Package its place (spec 4.2).</summary>
public sealed class AircraftIndex
{
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    private readonly Dictionary<string, PackageContent> builtIns;
    private readonly Dictionary<string, string> builtInByContainer;

    // The built-in aircraft to fly, and the Containers of the add-on aircraft: what another Package can modify or extend.
    private readonly Dictionary<string, string> aircraftByContainer = new(Names);
    // Each add-on Container, to the one its aircraft is grouped by: an aircraft with several variants is one card.
    private readonly Dictionary<string, string> addOnContainers = new(Names);

    private AircraftIndex(Dictionary<string, PackageContent> builtIns, Dictionary<string, string> builtInByContainer, IReadOnlyList<PackageContent> contents)
    {
        this.builtIns = builtIns;
        this.builtInByContainer = builtInByContainer;
        foreach (var aircraft in OwnAircraft.OrderBy(c => c.Name.Value, Names))
        {
            foreach (var container in ProvidedContainers(aircraft))
            {
                aircraftByContainer.TryAdd(container, aircraft.Name.Value);
            }
        }

        // Most Containers first, so an aircraft with several variants comes before a mod of one of them.
        foreach (var provided in contents.Where(IsAddOnAircraft).OrderBy(c => c.Name.Value, Names).Select(ProvidedContainers)
                     .Where(p => p.Count > 0).OrderByDescending(p => p.Count))
        {
            var group = provided.Order(Names).First();
            foreach (var container in provided)
            {
                addOnContainers.TryAdd(container, group);
            }
        }
    }

    public static AircraftIndex Build(IReadOnlyList<PackageContent> contents)
    {
        var builtIns = new Dictionary<string, PackageContent>(Names);
        var byContainer = new Dictionary<string, string>(Names);
        foreach (var content in contents.Where(c => c.Source == PackageSource.SimManaged && !c.IsAirTraffic)
                     .OrderBy(c => c.Name.Value, Names).ThenBy(c => c.Path, Names))
        {
            builtIns.TryAdd(content.Name.Value, content);
            foreach (var container in ProvidedContainers(content))
            {
                byContainer.TryAdd(container, content.Name.Value);
            }
        }

        return new AircraftIndex(builtIns, byContainer, contents);
    }

    /// <summary>Every built-in Package, without air traffic.</summary>
    public IEnumerable<PackageContent> BuiltIns => builtIns.Values;

    /// <summary>
    /// The built-in Packages that are an aircraft to fly (#71): not a livery, nor the shared parts of several aircraft, which the sim
    /// ships as Packages of the same type named "…-common".
    /// </summary>
    public IEnumerable<PackageContent> OwnAircraft => builtIns.Values.Where(c =>
        CategoryRules.IsAircraft(c.Manifest.ContentType)
        && !c.Name.Value.EndsWith("-common", StringComparison.OrdinalIgnoreCase)
        && ProvidedContainers(c).Count > 0);

    /// <summary>The Sim-managed Package of that name.</summary>
    public PackageContent? BuiltIn(string packageName) => builtIns.GetValueOrDefault(packageName);

    /// <summary>The type designators of the aircraft the Package provides itself; a livery in it has none of its own.</summary>
    public static IReadOnlyList<string> ProvidedDesignators(PackageContent content)
    {
        var provided = ProvidedContainers(content).ToHashSet(Names);
        return [.. content.AircraftConfigs.Where(c => provided.Contains(c.Container)).Select(c => c.TypeDesignator).OfType<string>()
            .Distinct(Names).Order(Names)];
    }

    /// <summary>Null for a Package that gets a card of its own.</summary>
    public AircraftPlace? PlaceOf(PackageContent content)
    {
        if (!IsAddOnAircraft(content))
        {
            return null;
        }

        var provided = ProvidedContainers(content);
        if (provided.Count > 0)
        {
            // Only a Package whose every Container is a built-in aircraft's is a mod of it; one with an aircraft of its own is that aircraft.
            return provided.All(aircraftByContainer.ContainsKey)
                ? new AircraftPlace(AircraftPlaceKind.BuiltIn, aircraftByContainer[provided.Order(Names).First()])
                : new AircraftPlace(AircraftPlaceKind.Container, provided.Order(Names).First());
        }

        // A livery names its aircraft in base_container; a Package without any aircraft.cfg only adds files to that aircraft's folder.
        var liveries = content.AircraftConfigs.Count > 0;
        if (content.AircraftConfigs.Any(c => c.BaseContainer is null))
        {
            return null;
        }

        var targets = (liveries ? content.AircraftConfigs.Select(c => c.BaseContainer!) : content.AirplaneFolders).Order(Names).ToList();
        var builtInContainers = liveries ? builtInByContainer : aircraftByContainer;
        if (targets.Select(t => builtInContainers.GetValueOrDefault(t)).FirstOrDefault(n => n is not null) is { } builtIn)
        {
            return new AircraftPlace(AircraftPlaceKind.BuiltIn, builtIn) { Extends = true };
        }

        return targets.Select(t => addOnContainers.GetValueOrDefault(t)).FirstOrDefault(n => n is not null) is { } container
            ? new AircraftPlace(AircraftPlaceKind.Container, container) { Extends = true }
            : null;
    }

    private static bool IsAddOnAircraft(PackageContent content)
        => content.Source != PackageSource.SimManaged && !content.IsAirTraffic
            && CategoryRules.IsAircraftType(content.Manifest.ContentType) && !CategoryRules.IsInstruments(content.Manifest.ContentType);

    /// <summary>The containers a Package provides, one spelling each, in ordinal order.</summary>
    private static List<string> ProvidedContainers(PackageContent content)
    {
        var comparer = StringComparer.OrdinalIgnoreCase;
        var provided = new HashSet<string>(comparer);
        var cfgs = content.AircraftConfigs;
        foreach (var cfg in cfgs.Where(c => c.BaseContainer is null))
        {
            provided.Add(cfg.Container);
        }

        foreach (var folder in content.EncryptedAirplaneFolders)
        {
            provided.Add(folder);
        }

        if (content.Source == PackageSource.SimManaged)
        {
            var withCfg = new HashSet<string>(cfgs.Select(c => c.Container), comparer);
            foreach (var folder in content.AirplaneFolders.Where(f => !withCfg.Contains(f)))
            {
                provided.Add(folder);
            }
        }

        // A variant whose base is provided by the same Package (including its encrypted or cfg-less folders) is part of that Package's own aircraft.
        bool grew;
        do
        {
            grew = false;
            foreach (var cfg in cfgs.Where(c => c.BaseContainer is not null && provided.Contains(c.BaseContainer)))
            {
                grew |= provided.Add(cfg.Container);
            }
        }
        while (grew);

        return provided.Order(StringComparer.Ordinal).ToList();
    }
}
