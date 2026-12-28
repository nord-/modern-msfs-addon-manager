using System.Globalization;
using System.Text.Json.Nodes;
using AddonManager.Core.Content;
using AddonManager.Core.Flights;

namespace AddonManager.Infrastructure.Tests;

public sealed class SimBriefAnswerTests
{
    // The shape of a real answer, cut down to the fields that are read.
    internal const string Plan = """
        {"params":{"request_id":"123456789","time_generated":"2025-07-19T18:15:42Z"},
         "general":{"gc_distance":"295"},
         "origin":{"icao_code":"ESSA","pos_lat":"59.651944","pos_long":"17.918611","name":"ARLANDA"},
         "destination":{"icao_code":"EKCH","pos_lat":"55.617917","pos_long":"12.655972","name":"KASTRUP"},
         "aircraft":{"icao_code":"A20N","name":"FBW A32NX"}}
        """;

    private static AirportCode Code(string text)
    {
        Assert.True(AirportCode.TryParse(text, out var code));
        return code;
    }

    private static readonly Flight Expected = new(
        new FlightAirport(Code("ESSA"), "ARLANDA", new GeoPoint(59.651944, 17.918611)),
        new FlightAirport(Code("EKCH"), "KASTRUP", new GeoPoint(55.617917, 12.655972)),
        295, "A20N", "FBW A32NX", new DateTimeOffset(2025, 7, 19, 18, 15, 42, TimeSpan.Zero), "123456789");

    [Theory]
    [InlineData("en-US")]
    [InlineData("sv-SE")]
    public void A_plan_is_read(string culture)
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo(culture);
        try
        {
            Assert.Equal(Expected, SimBriefAnswer.Parse(Plan));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    /// <summary>The plan with the value at <paramref name="path"/> replaced by <paramref name="json"/>, or removed when it is null.</summary>
    private static string With(string path, string? json)
    {
        var root = JsonNode.Parse(Plan)!;
        var parts = path.Split('.');
        var parent = parts.Length == 1 ? root.AsObject() : root[parts[0]]!.AsObject();
        if (json is null)
            parent.Remove(parts[^1]);
        else
            parent[parts[^1]] = JsonNode.Parse(json);
        return root.ToJsonString();
    }

    public static TheoryData<string, string?> OptionalValues()
    {
        var data = new TheoryData<string, string?>();
        foreach (var path in new[]
        {
            "params", "general", "aircraft", "origin.name", "destination.name", "params.request_id", "params.time_generated",
            "general.gc_distance", "aircraft.icao_code", "aircraft.name",
        })
        {
            foreach (var value in new[] { null, "\"\"", "[]", "{}" })
                data.Add(path, value);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(OptionalValues))]
    public void An_optional_value_that_is_missing_or_no_text_is_left_out(string path, string? value)
    {
        var expected = path switch
        {
            "params" => Expected with { BriefingId = null, MadeAt = null },
            "params.request_id" => Expected with { BriefingId = null },
            "params.time_generated" => Expected with { MadeAt = null },
            "general" or "general.gc_distance" => Expected with { DistanceNm = null },
            "aircraft" => Expected with { TypeCode = null, AircraftName = null },
            "aircraft.icao_code" => Expected with { TypeCode = null },
            "aircraft.name" => Expected with { AircraftName = null },
            "origin.name" => Expected with { Departure = Expected.Departure with { Name = null } },
            _ => Expected with { Arrival = Expected.Arrival with { Name = null } },
        };

        Assert.Equal(expected, SimBriefAnswer.Parse(With(path, value)));
    }

    public static TheoryData<string> Answers()
    {
        var data = new TheoryData<string> { "not json", "[]", "", With("origin.icao_code", "\"TOOLONG\""), With("origin.pos_lat", "\"north\"") };
        foreach (var airport in new[] { "origin", "destination" })
        {
            // Outside the range of a position; the map would throw on it.
            data.Add(With($"{airport}.pos_lat", "\"95\""));
            data.Add(With($"{airport}.pos_long", "\"-181\""));
            foreach (var field in new[] { "icao_code", "pos_lat", "pos_long" })
            {
                data.Add(With($"{airport}.{field}", null));
                data.Add(With($"{airport}.{field}", "\"\""));
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Answers))]
    public void A_missing_required_value_gives_nothing(string json) => Assert.Null(SimBriefAnswer.Parse(json));

    [Fact]
    public void A_briefing_id_that_is_not_digits_only_is_left_out()
        => Assert.Null(SimBriefAnswer.Parse(With("params.request_id", "\"12/../x\""))!.BriefingId);
}
