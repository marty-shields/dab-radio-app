using System.Text.Json;
using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.Core.Tests.Services;

/// <summary>
/// Live probes of the real iTunes search API, for debugging why the app's podcast search shows nothing.
/// Skipped unless the environment sets DABRADIO_LIVE_ITUNES=1; the search term can be overridden with
/// DABRADIO_LIVE_TERM (default "software"). Run with:
/// DABRADIO_LIVE_ITUNES=1 dotnet test tests/DabRadio.Core.Tests --filter FullyQualifiedName~ItunesSearchLiveTests
/// </summary>
public class ItunesSearchLiveTests
{
    private const string EnvVar = "DABRADIO_LIVE_ITUNES";

    private static string Term => Environment.GetEnvironmentVariable("DABRADIO_LIVE_TERM") is { Length: > 0 } term ? term : "software";

    [Test]
    public async Task Raw_search_call_shows_what_itunes_returns()
    {
        RequireLive();

        var uri = $"https://itunes.apple.com/search?term={Uri.EscapeDataString(Term)}&media=podcast&limit=25";
        TestContext.Progress.WriteLine($"GET {uri}");
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        var body = await http.GetStringAsync(uri);

        TestContext.Progress.WriteLine($"body length: {body.Length}");
        TestContext.Progress.WriteLine($"first 600 chars: {body[..Math.Min(600, body.Length)]}");

        var resultCount = JsonSerializer.Deserialize<JsonDocument>(body)?.RootElement
            .GetProperty("resultCount").GetInt32();
        TestContext.Progress.WriteLine($"resultCount: {resultCount?.ToString() ?? "(missing)"}");

        Assert.That(resultCount, Is.GreaterThan(0), "iTunes itself returned no rows for this term");
    }

    [Test]
    public async Task Client_search_reports_what_survives_its_filters()
    {
        RequireLive();

        using var client = new ItunesSearchClient();
        var result = await client.SearchAsync(Term);

        switch (result.Value)
        {
            case ReadFailed failed:
                TestContext.Progress.WriteLine($"ReadFailed: {failed.Reason ?? "(no reason)"}");
                Assert.Fail($"the client failed the search: {failed.Reason ?? "(no reason)"}");
                break;
            case IReadOnlyList<PodcastShow> shows:
                TestContext.Progress.WriteLine($"{shows.Count} show(s) survived the filters:");
                foreach (var show in shows)
                {
                    TestContext.Progress.WriteLine($"  {show.Id} | {show.Name} | {show.FeedUrl}");
                }

                Assert.That(shows, Is.Not.Empty, "iTunes had rows but every one was dropped by the client's filters");
                break;
        }
    }

    private static void RequireLive()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable(EnvVar), "1", StringComparison.Ordinal))
        {
            Assert.Ignore($"set {EnvVar}=1 to run the live iTunes probes");
        }
    }
}
