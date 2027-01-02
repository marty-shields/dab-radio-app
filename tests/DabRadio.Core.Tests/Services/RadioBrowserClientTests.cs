using System.Net;
using System.Text;
using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.Core.Tests.Services;

public class RadioBrowserClientTests
{
    [Test]
    public async Task Search_requests_uk_stations_only()
    {
        var handler = new StubHandler(Fixture());
        using var client = new RadioBrowserClient(handler);

        var result = await client.SearchAsync();

        Assert.Multiple(() =>
        {
            Assert.That(handler.Request!.RequestUri!.Query, Does.Contain("countrycode=GB"));
            Assert.That(handler.Request!.RequestUri!.Query, Does.Contain("hidebroken=true"));
            Assert.That(handler.Request!.RequestUri!.Query, Does.Contain("order=name"));
            Assert.That(result.Loaded(), Is.EqualTo(new[]
            {
                new Station("uuid-bbc-4", "BBC Radio 4", "https://stream.example/bbc-4.mp3", null, "MP3", 96, false),
                new Station("uuid-bbc-6", "BBC Radio 6 Music", "https://stream.example/bbc-6.m3u8", "https://static.example/bbc-6.png", "MP3", 320, false),
                new Station("uuid-capital", "Capital FM", "https://stream.example/capital.m3u8", "https://static.example/capital.png", "MP3", 192, true),
                new Station("uuid-kiss", "Kiss", "https://stream.example/kiss.m3u8", null, "MP3", 128, true),
                new Station("uuid-lbc", "LBC", "https://stream.example/lbc.mp3", null, "MP3", 64, false),
            }), "rows come back name-ordered, and rows without an identity, a name or a stream are dropped");
        });
    }

    [Test]
    public async Task Search_sets_descriptive_user_agent()
    {
        var handler = new StubHandler("[]");
        using var client = new RadioBrowserClient(handler);

        await client.SearchAsync();

        Assert.Multiple(() =>
        {
            Assert.That(handler.Request!.Headers.UserAgent.ToString(), Is.EqualTo(RadioBrowserClient.UserAgent));
            Assert.That(RadioBrowserClient.UserAgent, Does.StartWith("dabradio/"));
            Assert.That(RadioBrowserClient.UserAgent, Does.Contain("https://github.com/marty-shields/dab-radio-app"));
        });
    }

    [Test]
    public async Task Search_returns_failed_when_the_request_fails()
    {
        using var client = new RadioBrowserClient(new StubHandler(null, new HttpRequestException("down")));

        var result = await client.SearchAsync();

        Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
    }

    [Test]
    public async Task Search_walks_every_page_until_a_short_one()
    {
        // The API serves the list in pages of 1000; without the walk, every station past the last
        // name of a full page (LBC, talkSPORT, Talk Radio…) is missing from the app.
        var handler = new PagedStubHandler([Rows(1000, i => $"Station {i:0000}"), LastPage()]);
        using var client = new RadioBrowserClient(handler);

        var result = await client.SearchAsync();

        var stations = result.Loaded();
        Assert.Multiple(() =>
        {
            Assert.That(handler.Requests.Select(request => request.RequestUri!.Query).ToList(), Has.Count.EqualTo(2),
                "one request per page, no more");
            Assert.That(handler.Requests[0].RequestUri!.Query, Does.Contain("limit=1000").And.Contain("offset=0"));
            Assert.That(handler.Requests[1].RequestUri!.Query, Does.Contain("limit=1000").And.Contain("offset=1000"));
            Assert.That(stations, Has.Count.EqualTo(1002));
            Assert.That(stations.Select(station => station.Name), Does.Contain("LBC Radio").And.Contain("talkSPORT"),
                "the stations past the first page's cutoff are in the result");
        });
    }

    [Test]
    public async Task Search_returns_failed_when_a_later_page_fails()
    {
        using var client = new RadioBrowserClient(new PagedStubHandler([Rows(1000, i => $"Station {i:0000}")], failFromPage: 1));

        var result = await client.SearchAsync();

        Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
    }

    private static string LastPage() =>
        """
        [
          {"stationuuid":"uuid-lbc","name":"LBC Radio","url_resolved":"https://stream.example/lbc.mp3"},
          {"stationuuid":"uuid-talksport","name":"talkSPORT","url_resolved":"https://stream.example/talksport.mp3"}
        ]
        """;

    private static string Rows(int count, Func<int, string> name) =>
        "[" + string.Join(',', Enumerable.Range(0, count)
            .Select(i => $$"""{"stationuuid":"uuid-{{i}}","name":"{{name(i)}}","url_resolved":"https://stream.example/{{i}}.mp3"}""")) + "]";

    [Test]
    public async Task ResolveStream_requests_url_endpoint()
    {
        var handler = new StubHandler("""{"ok":true,"url":"https://stream.example/url.mp3"}""");
        using var client = new RadioBrowserClient(handler);
        var station = new Station("uuid-1", "A", "https://old", null, null, null, false);

        var result = await client.ResolveStreamAsync(station);

        Assert.Multiple(() =>
        {
            Assert.That(handler.Request!.RequestUri!.AbsoluteUri, Is.EqualTo("https://all.api.radio-browser.info/json/url/uuid-1"));
            Assert.That(result.Loaded(), Is.EqualTo("https://stream.example/url.mp3"));
        });
    }

    [Test]
    public async Task ResolveStream_returns_failed_with_the_api_message_when_there_is_no_url()
    {
        using var client = new RadioBrowserClient(new StubHandler("""{"ok":false,"message":"station not found"}"""));
        var station = new Station("uuid-1", "A", "https://old", null, null, null, false);

        var result = await client.ResolveStreamAsync(station);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
            Assert.That((result.Value as ReadFailed)?.Reason, Is.EqualTo("station not found"));
        });
    }

    [Test]
    public async Task Search_shows_each_station_once_with_its_most_usable_stream()
    {
        var handler = new StubHandler("""
        [
          {"stationuuid":"uuid-1","name":"Kiss","url_resolved":"https://stream.example/kiss-1.mp3"},
          {"stationuuid":"uuid-2","name":"KISS","url_resolved":"https://stream.example/kiss-2.mp3"},
          {"stationuuid":"uuid-3","name":"LBC","url_resolved":"http://stream.example/lbc.mp3"},
          {"stationuuid":"uuid-4","name":"LBC (128k)","url_resolved":"https://stream.example/lbc-128.mp3"},
          {"stationuuid":"uuid-5","name":"Nova (128k)","url_resolved":"http://stream.example/nova.mp3","bitrate":128},
          {"stationuuid":"uuid-6","name":"Nova","url_resolved":"http://stream.example/nova-hi.mp3","bitrate":320},
          {"stationuuid":"uuid-7","name":"Akash Radio (Leeds)","url_resolved":"http://stream.example/leeds.mp3"},
          {"stationuuid":"uuid-8","name":"Akash Radio (London)","url_resolved":"http://stream.example/london.mp3"},
          {"stationuuid":"uuid-9","name":"Anthem FM: All day hits","url_resolved":"http://stream.example/anthem.mp3"},
          {"stationuuid":"uuid-10","name":"Anthem FM (128k)","url_resolved":"http://stream.example/anthem-128.mp3"},
          {"stationuuid":"uuid-11","name":"Dance One","url_resolved":"http://stream.example/dance.mp3"},
          {"stationuuid":"uuid-12","name":"Dance One (Official HLS)","url_resolved":"https://stream.example/dance-hls.mp3"}
        ]
        """);
        using var client = new RadioBrowserClient(handler);

        var result = await client.SearchAsync();

        Assert.That(result.Loaded(), Is.EqualTo(new[]
        {
            new Station("uuid-7", "Akash Radio (Leeds)", "http://stream.example/leeds.mp3", null, null, null, false),
            new Station("uuid-8", "Akash Radio (London)", "http://stream.example/london.mp3", null, null, null, false),
            new Station("uuid-9", "Anthem FM", "http://stream.example/anthem.mp3", null, null, null, false),
            new Station("uuid-12", "Dance One", "https://stream.example/dance-hls.mp3", null, null, null, false),
            new Station("uuid-1", "Kiss", "https://stream.example/kiss-1.mp3", null, null, null, false),
            new Station("uuid-4", "LBC", "https://stream.example/lbc-128.mp3", null, null, null, false),
            new Station("uuid-6", "Nova", "http://stream.example/nova-hi.mp3", null, null, 320, false),
        }), "one row per station: quality and descriptor suffixes collapse, place names stay separate, https beats cleartext, then the higher bitrate, and the row shows the clean name");
    }

    [Test]
    public async Task ResolveStream_returns_failed_on_error()
    {
        using var client = new RadioBrowserClient(new StubHandler(null, new HttpRequestException("down")));
        var station = new Station("uuid-1", "A", "https://old", null, null, null, false);

        var result = await client.ResolveStreamAsync(station);

        Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
    }

    [Test]
    public async Task ResolveStream_returns_failed_when_the_body_is_empty()
    {
        using var client = new RadioBrowserClient(new StubHandler(""));
        var station = new Station("uuid-1", "A", "https://old", null, null, null, false);

        var result = await client.ResolveStreamAsync(station);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
            Assert.That((result.Value as ReadFailed)?.Reason, Is.EqualTo("Empty response"));
        });
    }

    [Test]
    public async Task ResolveStream_returns_failed_when_the_url_is_not_http_or_https()
    {
        // A resolved stream the player must not accept: an ftp:// url is a wrong-scheme robustness hole.
        using var client = new RadioBrowserClient(new StubHandler("""{"url":"ftp://x"}"""));
        var station = new Station("uuid-1", "A", "https://old", null, null, null, false);

        var result = await client.ResolveStreamAsync(station);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
            Assert.That((result.Value as ReadFailed)?.Reason, Is.EqualTo("Invalid URL scheme"));
        });
    }

    [Test]
    public async Task ResolveStream_returns_failed_when_the_url_has_no_host()
    {
        // "https://" with no host: Uri rejects it outright, so the scheme branch answers before the host check.
        using var client = new RadioBrowserClient(new StubHandler("""{"url":"https://"}"""));
        var station = new Station("uuid-1", "A", "https://old", null, null, null, false);

        var result = await client.ResolveStreamAsync(station);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
            Assert.That((result.Value as ReadFailed)?.Reason, Is.EqualTo("Invalid URL scheme"));
        });
    }

    [Test]
    public async Task ResolveStream_returns_failed_when_the_url_is_not_a_string()
    {
        using var client = new RadioBrowserClient(new StubHandler("""{"url":5}"""));
        var station = new Station("uuid-1", "A", "https://old", null, null, null, false);

        var result = await client.ResolveStreamAsync(station);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
            Assert.That((result.Value as ReadFailed)?.Reason, Is.EqualTo("No stream URL in response"), "the envelope carries no string url and no message");
        });
    }

    [Test]
    public async Task Search_returns_failed_on_a_non_success_status()
    {
        // 503 with a JSON error body: the status fails the read, whatever the body says.
        using var client = new RadioBrowserClient(new StubHandler("""{"message":"overloaded"}""", status: HttpStatusCode.ServiceUnavailable));

        var result = await client.SearchAsync();

        Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
    }

    [Test]
    public async Task Search_returns_failed_when_a_page_is_null()
    {
        // A JSON null page deserialises to null rather than an empty array; the walk stops on it.
        using var client = new RadioBrowserClient(new StubHandler("null"));

        var result = await client.SearchAsync();

        Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
    }

    private static string Fixture()
    {
        using var stream = typeof(RadioBrowserClientTests).Assembly.GetManifestResourceStream("DabRadio.Core.Tests.Fixtures.stations-search.json")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private sealed class PagedStubHandler(string[] pages, int failFromPage = -1) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            if (Requests.Count - 1 == failFromPage)
            {
                throw new HttpRequestException("down");
            }

            var body = pages[Math.Min(Requests.Count - 1, pages.Length - 1)];
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
        }
    }

    private sealed class StubHandler(string? body, Exception? error = null, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            if (error is not null)
            {
                throw error;
            }

            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body!, Encoding.UTF8, "application/json"),
            });
        }
    }
}
