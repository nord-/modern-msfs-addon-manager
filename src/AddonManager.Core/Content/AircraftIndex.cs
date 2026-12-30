using AddonManager.Core.Packages;

namespace AddonManager.Core.Content;

public enum AircraftPlaceKind { Container, BuiltIn }

/// <summary>What an Aircraft Package is grouped by: the Container it provides, or the built-in aircraft it repaints.</summary>
public sealed record AircraftPlace(AircraftPlaceKind Kind, string Name)
{
    public bool SameAs(AircraftPlace? other) => other is not null && Kind == other.Kind && string.Equals(Name, other.Name, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Knows the built-in aircraft, and gives every other Aircraft Package its place (spec 4.2).</summary>
public sealed class AircraftIndex
{
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    private readonly Dictionary<string, PackageContent> builtIns;
    private readonly Dictionary<string, string> builtInByContainer;

    private AircraftIndex(Dictionary<string, PackageContent> builtIns, Dictionary<string, string> builtInByContainer)
    {
        this.builtIns = builtIns;
        this.builtInByContainer = builtInByContainer;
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

        return new AircraftIndex(builtIns, byContainer);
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
        var type = content.Manifest.ContentType;
        if (content.Source == PackageSource.SimManaged || content.IsAirTraffic
            || !CategoryRules.IsAircraftType(type) || CategoryRules.IsInstruments(type))
        {
            return null;
        }

        var provided = ProvidedContainers(content);
        if (provided.Count > 0)
        {
            return new AircraftPlace(AircraftPlaceKind.Container, provided.Order(Names).First());
        }

        if (content.AircraftConfigs.Count == 0 || content.AircraftConfigs.Any(c => c.BaseContainer is null))
        {
            return null;
        }

        var builtIn = content.AircraftConfigs.Select(c => c.BaseContainer!).Order(Names)
            .Select(b => builtInByContainer.GetValueOrDefault(b))
            .FirstOrDefault(name => name is not null);
        return builtIn is null ? null : new AircraftPlace(AircraftPlaceKind.BuiltIn, builtIn);
    }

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
