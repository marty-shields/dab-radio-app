using System.Net;
using System.Text;
using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.Core.Tests.Services;

public class ItunesSearchClientTests
{
    [Test]
    public async Task Search_requests_podcast_media_capped_at_25_and_maps_the_rows()
    {
        var handler = new StubHandler("""
        {"resultCount":2,"results":[
          {"collectionId":"123","collectionName":"The Daily Build","artistName":"Software","feedUrl":"https://feeds.example/daily-build.xml","artworkUrl600":"https://static.example/daily-build.png"},
          {"collectionId":"456","collectionName":"Hacking Software","artistName":"Security","feedUrl":"https://feeds.example/hacking.xml"}
        ]}
        """);
        using var client = new ItunesSearchClient(handler);

        var result = await client.SearchAsync("software");

        Assert.Multiple(() =>
        {
            Assert.That(handler.Request!.RequestUri!.AbsoluteUri,
                Does.StartWith("https://itunes.apple.com/search?term=software&media=podcast&limit=25"));
            Assert.That(result.Loaded(), Is.EqualTo(new[]
            {
                new PodcastShow("123", "https://feeds.example/daily-build.xml", "The Daily Build", "Software", "https://static.example/daily-build.png"),
                new PodcastShow("456", "https://feeds.example/hacking.xml", "Hacking Software", "Security", null),
            }), "rows come back in iTunes order, without artwork when it has none");
        });
    }

    [Test]
    public async Task Search_escapes_the_term()
    {
        var handler = new StubHandler("""{"resultCount":0,"results":[]}""");
        using var client = new ItunesSearchClient(handler);

        await client.SearchAsync("a & b");

        Assert.That(handler.Request!.RequestUri!.Query, Does.Contain("term=a%20%26%20b"));
    }

    [Test]
    public async Task Search_of_an_empty_term_returns_empty_without_a_request()
    {
        var handler = new StubHandler("{}");
        using var client = new ItunesSearchClient(handler);

        var result = await client.SearchAsync("  ");

        Assert.Multiple(() =>
        {
            Assert.That(result.Loaded(), Is.Empty);
            Assert.That(handler.Request, Is.Null, "iTunes search needs a term");
        });
    }

    [Test]
    public async Task Search_drops_rows_without_an_identity_name_or_feed()
    {
        var handler = new StubHandler("""
        {"results":[
          {"collectionName":"No id","feedUrl":"https://feeds.example/a.xml"},
          {"collectionId":"2","feedUrl":"https://feeds.example/b.xml"},
          {"collectionId":"3","collectionName":"No feed"},
          {"collectionId":"4","collectionName":"Fine","feedUrl":"https://feeds.example/d.xml"}
        ]}
        """);
        using var client = new ItunesSearchClient(handler);

        var result = await client.SearchAsync("fine");

        Assert.That(result.Loaded(), Is.EqualTo(new[] { new PodcastShow("4", "https://feeds.example/d.xml", "Fine", null, null) }));
    }

    [Test]
    public async Task Search_drops_rows_whose_feed_is_not_http_or_https()
    {
        var handler = new StubHandler("""
        {"results":[
          {"collectionId":"1","collectionName":"ftp feed","feedUrl":"ftp://feeds.example/a.xml"},
          {"collectionId":"2","collectionName":"Fine","feedUrl":"https://feeds.example/d.xml"}
        ]}
        """);
        using var client = new ItunesSearchClient(handler);

        var result = await client.SearchAsync("fine");

        Assert.That(result.Loaded(), Is.EqualTo(new[] { new PodcastShow("2", "https://feeds.example/d.xml", "Fine", null, null) }));
    }

    [Test]
    public async Task Search_reads_a_numeric_collection_id()
    {
        // iTunes sends collectionId as a JSON number, not a string; a number used to fail the whole search.
        var handler = new StubHandler("""
        {"resultCount":1,"results":[
          {"wrapperType":"track","kind":"podcast","collectionId":1019576853,"artistName":"Software Engineering Daily","collectionName":"Software Engineering Daily","feedUrl":"https://softwareengineeringdaily.com/feed/podcast/"}
        ]}
        """);
        using var client = new ItunesSearchClient(handler);

        var result = await client.SearchAsync("software");

        Assert.That(result.Loaded(), Is.EqualTo(new[]
        {
            new PodcastShow("1019576853", "https://softwareengineeringdaily.com/feed/podcast/", "Software Engineering Daily", "Software Engineering Daily", null),
        }));
    }

    [Test]
    public async Task Search_returns_failed_when_the_body_is_over_the_cap()
    {
        using var client = new ItunesSearchClient(new StubHandler(new string('x', HttpRead.MaxBodyBytes + 1)));

        var result = await client.SearchAsync("software");

        Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
    }

    [Test]
    public async Task Search_returns_failed_when_the_request_fails()
    {
        using var client = new ItunesSearchClient(new StubHandler(null, new HttpRequestException("down")));

        var result = await client.SearchAsync("software");

        Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
    }

    [Test]
    public async Task Search_returns_failed_when_the_body_is_not_json()
    {
        using var client = new ItunesSearchClient(new StubHandler("<html>not json</html>"));

        var result = await client.SearchAsync("software");

        Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
    }

    [Test]
    public async Task GetShow_requests_the_lookup_and_returns_the_show()
    {
        var handler = new StubHandler("""
        {"results":[
          {"collectionId":"123","collectionName":"The Daily Build","artistName":"Software","feedUrl":"https://feeds.example/daily-build.xml"}
        ]}
        """);
        using var client = new ItunesSearchClient(handler);

        var result = await client.GetShowAsync("123");

        Assert.Multiple(() =>
        {
            Assert.That(handler.Request!.RequestUri!.AbsoluteUri, Does.StartWith("https://itunes.apple.com/lookup?id=123"));
            Assert.That(result.Loaded(), Is.EqualTo(new PodcastShow("123", "https://feeds.example/daily-build.xml", "The Daily Build", "Software", null)));
        });
    }

    [Test]
    public async Task GetShow_returns_failed_when_itunes_finds_nothing()
    {
        using var client = new ItunesSearchClient(new StubHandler("""{"resultCount":0,"results":[]}"""));

        var result = await client.GetShowAsync("999");

        Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
    }

    [Test]
    public async Task GetShow_returns_failed_without_a_request_when_the_id_is_empty()
    {
        var handler = new StubHandler("{}");
        using var client = new ItunesSearchClient(handler);

        var result = await client.GetShowAsync("");

        Assert.Multiple(() =>
        {
            Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
            Assert.That(handler.Request, Is.Null);
        });
    }

    [Test]
    public async Task GetShow_returns_failed_when_the_result_has_no_feed_url()
    {
        // resultCount says a result exists, but the row carries no feedUrl: the row drops, so there is no show.
        using var client = new ItunesSearchClient(new StubHandler("""
        {"resultCount":1,"results":[
          {"collectionId":"123","collectionName":"The Daily Build","artistName":"Software"}
        ]}
        """));

        var result = await client.GetShowAsync("123");

        Assert.Multiple(() =>
        {
            Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
            Assert.That((result.Value as ReadFailed)?.Reason, Is.EqualTo("iTunes found no such podcast"));
        });
    }

    private sealed class StubHandler(string? body, Exception? error = null) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            if (error is not null)
            {
                throw error;
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body!, Encoding.UTF8, "application/json"),
            });
        }
    }
}
