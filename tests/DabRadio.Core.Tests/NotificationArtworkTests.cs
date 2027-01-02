using System.Net;
using System.Security.Cryptography;
using System.Text;
using DabRadio.Core.Services;

namespace DabRadio.Core.Tests;

/// <summary>The notification artwork loader: the cap's refusal, an empty body, a non-http or missing url, a
/// cancelled token, the download-and-cache round trip a resumption reuses, and a cache entry that can't be read.</summary>
public class NotificationArtworkTests
{
    private const string Url = "https://feeds.example/art.jpg";

    private string folder = "";
    private string cacheFolder = "";
    private NotificationArtwork artwork = null!;
    private FakeHandler handler = null!;

    [SetUp]
    public void SetUp()
    {
        folder = Path.Combine(Path.GetTempPath(), $"dabradio-artwork-{Guid.NewGuid():N}");
        cacheFolder = Path.Combine(folder, "cache");
        Directory.CreateDirectory(folder);
        handler = new FakeHandler(_ => Ok(new MemoryStream(Bytes(100))));
        artwork = new NotificationArtwork(handler, cacheFolder);
    }

    [TearDown]
    public void TearDown()
    {
        artwork.Dispose();
        handler.Dispose();
        Directory.Delete(folder, recursive: true);
    }

    [Test]
    public async Task load_refuses_a_body_over_the_cap()
    {
        artwork = NewArtwork(_ => Ok(new MemoryStream(Bytes(2 * 1024 * 1024 + 1))));

        var bytes = await artwork.LoadAsync(Url, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Null, "a body past the cap is not the art we asked for");
            Assert.That(artwork.LoadCached(Url), Is.Null, "a refused body is not cached");
        });
    }

    [Test]
    public async Task load_returns_null_for_an_empty_body()
    {
        artwork = NewArtwork(_ => Ok(new MemoryStream()));

        Assert.That(await artwork.LoadAsync(Url, CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task load_returns_null_for_a_non_http_url()
    {
        Assert.That(await artwork.LoadAsync("ftp://feeds.example/art.jpg", CancellationToken.None), Is.Null);
        Assert.That(handler.Requested, Is.Empty, "the request never leaves for a non-http url");
    }

    [Test]
    public async Task load_returns_null_for_a_null_or_empty_url()
    {
        Assert.That(await artwork.LoadAsync(null, CancellationToken.None), Is.Null);
        Assert.That(await artwork.LoadAsync("", CancellationToken.None), Is.Null);
        Assert.That(artwork.LoadCached(null), Is.Null);
        Assert.That(handler.Requested, Is.Empty, "a missing url never reaches the network");
    }

    [Test]
    public async Task load_returns_null_when_the_token_is_cancelled()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        Assert.That(await artwork.LoadAsync(Url, cts.Token), Is.Null, "a cancelled play carries on without artwork");
    }

    [Test]
    public async Task load_downloads_once_then_serves_the_cache_without_refetching()
    {
        Assert.That(artwork.LoadCached(Url), Is.Null, "nothing is cached before the first download");

        var first = await artwork.LoadAsync(Url, CancellationToken.None);
        var cached = artwork.LoadCached(Url);
        var second = await artwork.LoadAsync(Url, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.Not.Null);
            Assert.That(cached, Is.EqualTo(first), "the download lands in the cache keyed by its url");
            Assert.That(second, Is.EqualTo(first), "the cache answers the next play");
            Assert.That(handler.Requested, Has.Count.EqualTo(1), "the cached art is served without refetching");
        });
    }

    [Test]
    public void load_cached_tolerates_a_cache_entry_it_cannot_read()
    {
        // A directory where the cache file should be: reading it fails, and the loader carries on without art.
        Directory.CreateDirectory(CachePath(Url));

        Assert.That(artwork.LoadCached(Url), Is.Null);
    }

    private NotificationArtwork NewArtwork(Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        handler = new FakeHandler(responder);
        return new NotificationArtwork(handler, cacheFolder);
    }

    private string CachePath(string url) =>
        Path.Combine(cacheFolder, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(url))));

    private static byte[] Bytes(int length) => new byte[length];

    private static HttpResponseMessage Ok(Stream content) =>
        new(HttpStatusCode.OK) { Content = new StreamContent(content) };

    /// <summary>Answers every request with the same response, and records the requested urls.</summary>
    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<string> Requested { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requested.Add(request.RequestUri?.ToString() ?? "");
            return Task.FromResult(responder(request));
        }
    }
}
