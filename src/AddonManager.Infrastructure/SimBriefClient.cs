using System.Net;
using AddonManager.Core.Flights;

namespace AddonManager.Infrastructure;

/// <summary>A flight, or the text to show; exactly one is set.</summary>
public sealed record SimBriefResult(Flight? Flight, string? Message);

/// <summary>Gets the user's latest flight plan. SimBrief asks not to be polled, so call it only when the user asks.</summary>
public sealed class SimBriefClient(HttpClient http)
{
    public const string UnreachableText = "SimBrief could not be reached. Try again later.";
    public const string NoPlanText = "SimBrief found no flight plan. Check the name in Settings, and that you have made a flight plan.";
    public const string UnreadableText = "The SimBrief flight plan could not be read.";

    /// <summary>A client with a timeout of 15 seconds and a limit of 10 MB.</summary>
    public static SimBriefClient Create()
        => new(new HttpClient { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 10 * 1024 * 1024 });

    public async Task<SimBriefResult> GetLatestAsync(string name)
    {
        var field = name.All(char.IsAsciiDigit) ? "userid" : "username";
        var address = $"https://www.simbrief.com/api/xml.fetcher.php?{field}={Uri.EscapeDataString(name)}&json=v2&client=modern-msfs-addon-manager";
        try
        {
            using var response = await http.GetAsync(address).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.BadRequest)
                return new(null, NoPlanText);
            if (!response.IsSuccessStatusCode)
                return new(null, UnreachableText);

            var flight = SimBriefAnswer.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
            return flight is null ? new(null, UnreadableText) : new(flight, null);
        }
        catch (HttpRequestException e) when (e.HttpRequestError == HttpRequestError.ConfigurationLimitExceeded)
        {
            return new(null, UnreadableText);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException)
        {
            return new(null, UnreachableText);
        }
    }
}
