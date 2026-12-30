namespace AddonManager.Sim2020.Content;

/// <summary>What the scan needs from an <c>aircraft.cfg</c>: the last segment of <c>base_container</c> and whether it is only AI traffic (every <c>[FLTSIM.n]</c> variant says so; one without the key is not), and the ICAO type designator from <c>[GENERAL]</c>.</summary>
public sealed record CfgFacts(string? BaseContainer, bool IsAirTraffic, string? TypeDesignator);

/// <summary>Reads <c>aircraft.cfg</c> files. Read-only; never throws for bad content.</summary>
public static class AircraftCfgReader
{
    /// <summary>The facts in the file, or null when it can't be read.</summary>
    public static CfgFacts? Read(string cfgPath)
    {
        try
        {
            using var stream = new FileStream(cfgPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);

            string? baseContainer = null;
            string? typeDesignator = null;
            // isAirTraffic per [FLTSIM.n] section; the key outside them covers a file without any.
            var variants = new List<bool>();
            var inVariant = false;
            var airTraffic = false;
            var inGeneral = false;
            while (reader.ReadLine() is { } line)
            {
                var text = StripComment(line);
                var trimmed = text.Trim();
                if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
                {
                    var section = trimmed[1..^1].Trim();
                    inGeneral = section.Equals("GENERAL", StringComparison.OrdinalIgnoreCase);
                    inVariant = section.StartsWith("FLTSIM.", StringComparison.OrdinalIgnoreCase);
                    if (inVariant)
                        variants.Add(false);
                    continue;
                }
                var eq = text.IndexOf('=');
                if (eq < 0)
                    continue;
                var key = text[..eq].Trim();
                var value = text[(eq + 1)..].Trim().Trim('"').Trim();

                if (key.Equals("base_container", StringComparison.OrdinalIgnoreCase))
                    baseContainer ??= LastSegment(value);
                else if (key.Equals("isAirTraffic", StringComparison.OrdinalIgnoreCase))
                {
                    if (inVariant)
                        variants[^1] |= value == "1";
                    else
                        airTraffic |= value == "1";
                }
                else if (inGeneral && key.Equals("icao_type_designator", StringComparison.OrdinalIgnoreCase))
                    typeDesignator ??= value.Length > 0 ? value : null;
            }
            return new CfgFacts(baseContainer, variants.Count > 0 ? variants.TrueForAll(v => v) : airTraffic, typeDesignator);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The last path segment of a <c>base_container</c> value (<c>"..\X"</c> gives <c>X</c>, <c>../x/</c> gives <c>x</c>), or null when empty.</summary>
    public static string? LastSegment(string? baseContainer)
    {
        var segment = baseContainer?.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault();
        return string.IsNullOrEmpty(segment) ? null : segment;
    }

    private static string StripComment(string line)
    {
        var cut = line.Length;
        var semi = line.IndexOf(';');
        if (semi >= 0)
            cut = semi;
        var slashes = line.IndexOf("//", StringComparison.Ordinal);
        if (slashes >= 0 && slashes < cut)
            cut = slashes;
        return line[..cut];
    }
}
