using System.Net;

namespace AddonManager.Infrastructure.Tests;

public sealed class SimBriefClientTests
{
    private const string Head = "https://www.simbrief.com/api/xml.fetcher.php?";
    private const string Tail = "&json=v2&client=modern-msfs-addon-manager";

    private sealed class Handler(Func<HttpResponseMessage> answer) : HttpMessageHandler
    {
        public string? Asked { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked = request.RequestUri!.AbsoluteUri;
            return Task.FromResult(answer());
        }
    }

    private static Handler Answers(HttpStatusCode status, string body = SimBriefAnswerTests.Plan)
        => new(() => new HttpResponseMessage(status) { Content = new StringContent(body) });

    [Theory]
    [InlineData("some-pilot", "username=some-pilot")]
    [InlineData("1234567", "userid=1234567")]
    public async Task A_name_goes_in_username_and_digits_go_in_userid(string name, string query)
    {
        var handler = Answers(HttpStatusCode.OK);

        var result = await new SimBriefClient(new HttpClient(handler)).GetLatestAsync(name);

        Assert.Equal(Head + query + Tail, handler.Asked);
        Assert.Null(result.Message);
        Assert.Equal("123456789", result.Flight!.BriefingId);
    }

    [Fact]
    public async Task A_name_is_encoded()
    {
        var handler = Answers(HttpStatusCode.OK);

        await new SimBriefClient(new HttpClient(handler)).GetLatestAsync("å b&json=1");

        Assert.Equal(Head + "username=%C3%A5%20b%26json%3D1" + Tail, handler.Asked);
    }

    public static TheoryData<int, string> Failures() => new()
    {
        { 400, SimBriefClient.NoPlanText },
        { 503, SimBriefClient.UnreachableText },
        { 0, SimBriefClient.UnreachableText },      // no network
        { -1, SimBriefClient.UnreachableText },     // no answer in time
        { 200, SimBriefClient.UnreadableText },
    };

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task Every_failure_has_its_text(int status, string text)
    {
        var handler = status switch
        {
            0 => new Handler(() => throw new HttpRequestException("no network")),
            -1 => new Handler(() => throw new TaskCanceledException()),
            _ => Answers((HttpStatusCode)status, "not json"),
        };

        var result = await new SimBriefClient(new HttpClient(handler)).GetLatestAsync("some-pilot");

        Assert.Equal((null, text), (result.Flight, result.Message));
    }

    [Fact]
    public async Task An_answer_over_the_limit_cannot_be_read()
    {
        var http = new HttpClient(Answers(HttpStatusCode.OK, new string('x', 200))) { MaxResponseContentBufferSize = 100 };

        var result = await new SimBriefClient(http).GetLatestAsync("some-pilot");

        Assert.Equal(SimBriefClient.UnreadableText, result.Message);
    }
}
