using System.Net;
using System.Text;
using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.Core.Tests.Services;

public class RssPodcastFeedClientTests
{
    private static readonly PodcastShow Show = new("show-1", "https://feeds.example/show.xml", "The Daily Build", "Software", null);

    [Test]
    public async Task Load_maps_the_items_to_episodes_in_feed_order()
    {
        var handler = new StubHandler(Feed("""
            <item>
              <title>Ep 118</title>
              <guid>ep-118</guid>
              <pubDate>Wed, 28 Jan 2026 09:00:00 GMT</pubDate>
              <itunes:duration>48:00</itunes:duration>
              <enclosure url="https://media.example/ep-118.mp3" type="audio/mpeg"/>
            </item>
            <item>
              <title>Ep 117</title>
              <guid>ep-117</guid>
              <pubDate>Wed, 21 Jan 2026 09:00:00 GMT</pubDate>
              <enclosure url="https://media.example/ep-117.mp3" type="audio/mpeg"/>
            </item>
            """));
        using var client = new RssPodcastFeedClient(handler);

        var result = await client.LoadAsync(Show);

        Assert.That(result.Loaded(), Is.EqualTo(new[]
        {
            new PodcastEpisode("ep-118", "show-1", "The Daily Build", "Ep 118",
                new DateTimeOffset(2026, 1, 28, 9, 0, 0, TimeSpan.Zero), "48:00", "https://media.example/ep-118.mp3"),
            new PodcastEpisode("ep-117", "show-1", "The Daily Build", "Ep 117",
                new DateTimeOffset(2026, 1, 21, 9, 0, 0, TimeSpan.Zero), null, "https://media.example/ep-117.mp3"),
        }), "feed order, the show's identity on each, and no duration when the item has none");
    }

    [Test]
    public async Task Load_skips_items_without_a_title_or_a_usable_enclosure()
    {
        var handler = new StubHandler(Feed("""
            <item>
              <title>No enclosure</title>
              <guid>a</guid>
            </item>
            <item>
              <guid>b</guid>
              <enclosure url="https://media.example/b.mp3"/>
            </item>
            <item>
              <title>ftp enclosure</title>
              <guid>c</guid>
              <enclosure url="ftp://media.example/c.mp3"/>
            </item>
            <item>
              <title>Ep 116</title>
              <guid>ep-116</guid>
              <enclosure url="https://media.example/ep-116.mp3"/>
            </item>
            """));
        using var client = new RssPodcastFeedClient(handler);

        var result = await client.LoadAsync(Show);

        Assert.That(result.Loaded().Select(e => e.Id), Is.EqualTo(new[] { "ep-116" }));
    }

    [Test]
    public async Task Load_uses_the_enclosure_as_the_id_when_there_is_no_guid()
    {
        var handler = new StubHandler(Feed("""
            <item>
              <title>Ep 115</title>
              <enclosure url="https://media.example/ep-115.mp3"/>
            </item>
            """));
        using var client = new RssPodcastFeedClient(handler);

        var result = await client.LoadAsync(Show);

        Assert.That(result.Loaded().Single().Id, Is.EqualTo("https://media.example/ep-115.mp3"));
    }

    [Test]
    public async Task Load_reads_a_duration_outside_the_itunes_namespace()
    {
        var handler = new StubHandler(Feed("""
            <item>
              <title>Ep 114</title>
              <guid>ep-114</guid>
              <duration>52:00</duration>
              <enclosure url="https://media.example/ep-114.mp3"/>
            </item>
            """));
        using var client = new RssPodcastFeedClient(handler);

        var result = await client.LoadAsync(Show);

        Assert.That(result.Loaded().Single().Duration, Is.EqualTo("52:00"), "matched by local name, whatever the namespace");
    }

    [Test]
    public async Task Load_returns_failed_when_the_feed_url_is_not_http_or_https()
    {
        var handler = new StubHandler("<rss/>");
        using var client = new RssPodcastFeedClient(handler);

        var result = await client.LoadAsync(Show with { FeedUrl = "ftp://feeds.example/show.xml" });

        Assert.Multiple(() =>
        {
            Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
            Assert.That(handler.Request, Is.Null, "a non-http(s) feed url is never fetched");
        });
    }

    [Test]
    public async Task Load_returns_failed_when_the_body_is_over_the_cap()
    {
        using var client = new RssPodcastFeedClient(new StubHandler(new string('x', HttpRead.MaxBodyBytes + 1)));

        var result = await client.LoadAsync(Show);

        Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
        var failed = (ReadFailed)result.Value;
        Assert.That(failed.Reason, Does.Contain("10 MB"), "the reason says the body was over the cap");
    }

    [Test]
    public async Task Load_returns_failed_when_the_request_fails()
    {
        using var client = new RssPodcastFeedClient(new StubHandler(null, new HttpRequestException("down")));

        var result = await client.LoadAsync(Show);

        Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
        var failed = (ReadFailed)result.Value;
        Assert.That(failed.Reason, Does.Contain("HttpRequestException").And.Contain("down"), "the reason carries the exception's type and message");
    }

    [Test]
    public async Task Load_returns_failed_when_the_body_is_not_xml()
    {
        using var client = new RssPodcastFeedClient(new StubHandler("<not closed>"));

        var result = await client.LoadAsync(Show);

        Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
        var failed = (ReadFailed)result.Value;
        Assert.That(failed.Reason, Does.Contain("XmlException"), "the reason carries the exception's type");
    }

    [Test]
    public async Task Load_keeps_the_failure_reason_one_short_line()
    {
        using var client = new RssPodcastFeedClient(new StubHandler(null, new HttpRequestException("first\nsecond", new IOException("inner detail"))));

        var result = await client.LoadAsync(Show);

        Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
        var failed = (ReadFailed)result.Value;
        Assert.Multiple(() =>
        {
            Assert.That(failed.Reason, Does.StartWith("HttpRequestException: first second"), "the reason starts with the exception's type and its message on one line");
            Assert.That(failed.Reason, Does.Contain("(IOException: inner detail)"), "the inner exception's different message joins it");
            Assert.That(failed.Reason, Does.Not.Contain("\n"), "the reason is one line");
            Assert.That(failed.Reason, Has.Length.LessThanOrEqualTo(201), "the reason stays short: 200 characters plus the ellipsis");
        });
    }

    [Test]
    public async Task Load_cuts_the_failure_reason_short()
    {
        var message = string.Join(' ', Enumerable.Repeat("word", 300));
        using var client = new RssPodcastFeedClient(new StubHandler(null, new HttpRequestException(message)));

        var result = await client.LoadAsync(Show);

        Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
        var failed = (ReadFailed)result.Value;
        Assert.Multiple(() =>
        {
            Assert.That(failed.Reason, Does.StartWith("HttpRequestException: word"), "the reason keeps the exception's type and the start of its message");
            Assert.That(failed.Reason, Has.Length.LessThanOrEqualTo(201), "a long message is cut to 200 characters plus the ellipsis");
        });
    }

    [Test]
    public async Task Load_keeps_an_uppercase_scheme_enclosure()
    {
        // Uri.TryCreate normalises the scheme, so a case-sensitive check would drop valid episodes some feeds emit.
        var handler = new StubHandler(Feed("""
            <item>
              <title>Ep 119</title>
              <guid>ep-119</guid>
              <enclosure url="HTTPS://media.example/ep-119.mp3" type="audio/mpeg"/>
            </item>
            """));
        using var client = new RssPodcastFeedClient(handler);

        var result = await client.LoadAsync(Show);

        Assert.Multiple(() =>
        {
            Assert.That(result.Loaded().Select(e => e.Id), Is.EqualTo(new[] { "ep-119" }), "the uppercase-scheme episode is kept");
            Assert.That(result.Loaded().Single().EnclosureUrl, Is.EqualTo("HTTPS://media.example/ep-119.mp3"), "the url stays as the feed wrote it");
        });
    }

    private static string Feed(string items) =>
        $"""<?xml version="1.0" encoding="UTF-8"?><rss version="2.0" xmlns:itunes="http://www.itunes.com/dtds/podcast-1.0.dtd"><channel><title>The Daily Build</title>{items}</channel></rss>""";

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
                Content = new StringContent(body!, Encoding.UTF8, "application/rss+xml"),
            });
        }
    }
}
