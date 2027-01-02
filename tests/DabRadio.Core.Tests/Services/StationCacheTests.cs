using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using DabRadio.Core.Services;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using Moq;

namespace DabRadio.Core.Tests.Services;

public class StationCacheTests
{
    private FakeTimeProvider clock = null!;
    private Mock<IRadioBrowserClient> client = null!;
    private FakeLogger<StationCache> logger = null!;
    private string path = "";

    [SetUp]
    public void SetUp()
    {
        path = Path.Combine(Path.GetTempPath(), $"dabradio-cache-{Guid.NewGuid():N}.json");
        clock = new FakeTimeProvider();
        client = new Mock<IRadioBrowserClient>();
        client.Setup(c => c.SearchAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Fresh());
        logger = new FakeLogger<StationCache>();
    }

    [TearDown]
    public void TearDown()
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task Serves_cache_inside_ttl()
    {
        var cache = NewCache();
        var first = await cache.LoadAsync();
        clock.Advance(StationCache.Ttl - TimeSpan.FromHours(1));
        var second = await cache.LoadAsync();

        Assert.Multiple(() =>
        {
            Assert.That(client.Invocations.Count, Is.EqualTo(1), "the cached list is served without a second fetch");
            Assert.That(second.Loaded(), Is.EqualTo(first.Loaded()));
        });
    }

    [Test]
    public async Task Refetches_after_ttl()
    {
        var cache = NewCache();
        await cache.LoadAsync();
        clock.Advance(StationCache.Ttl + TimeSpan.FromMinutes(1));
        await cache.LoadAsync();

        Assert.That(client.Invocations.Count, Is.EqualTo(2));
    }

    [Test]
    public async Task Empty_state_when_first_fetch_fails()
    {
        client.Setup(c => c.SearchAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new ReadFailed());
        var cache = NewCache();

        var result = await cache.LoadAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
            Assert.That(File.Exists(path), Is.False, "nothing is cached when the fetch failed");
        });
    }

    [Test]
    public async Task Falls_back_to_the_stale_cache_when_a_fetch_fails()
    {
        var cache = NewCache();
        await cache.LoadAsync();
        client.Setup(c => c.SearchAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new ReadFailed());
        clock.Advance(StationCache.Ttl + TimeSpan.FromMinutes(1));

        var result = await cache.LoadAsync();

        Assert.That(result.Loaded(), Is.EqualTo(Fresh().Loaded()), "the stale list beats an empty screen");
    }

    [Test]
    public async Task Refresh_refetches_even_inside_the_ttl()
    {
        var cache = NewCache();
        await cache.LoadAsync();

        var result = await cache.RefreshAsync();

        Assert.Multiple(() =>
        {
            Assert.That(client.Invocations.Count, Is.EqualTo(2));
            Assert.That(result.Loaded(), Is.EqualTo(Fresh().Loaded()));
        });
    }

    [Test]
    public async Task Refresh_with_no_cache_and_a_failed_fetch_fails()
    {
        client.Setup(c => c.SearchAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new ReadFailed());
        var cache = NewCache();

        var result = await cache.RefreshAsync();

        Assert.That(result.Value, Is.InstanceOf<ReadFailed>());
    }

    [Test]
    public async Task Second_load_inside_ttl_serves_the_memo_without_touching_the_file()
    {
        var cache = NewCache();
        await cache.LoadAsync();
        File.Delete(path); // The disk copy goes away; the in-memory memo must keep serving inside the TTL.
        clock.Advance(TimeSpan.FromHours(1));

        var second = await cache.LoadAsync();

        Assert.Multiple(() =>
        {
            Assert.That(client.Invocations.Count, Is.EqualTo(1), "the memoized list serves without a refetch");
            Assert.That(second.Loaded(), Is.EqualTo(Fresh().Loaded()), "the deleted file does not empty the cache inside the TTL");
        });
    }

    [Test]
    public async Task Refetches_at_the_exact_ttl_boundary()
    {
        var cache = NewCache();
        await cache.LoadAsync();
        clock.Advance(StationCache.Ttl); // Exactly at the boundary: the age is no longer less than the TTL.

        await cache.LoadAsync();

        Assert.That(client.Invocations.Count, Is.EqualTo(2), "the boundary age is stale, so the list refetches");
    }

    [Test]
    public async Task Corrupt_cache_file_refetches_and_logs()
    {
        await File.WriteAllTextAsync(path, "{ not json");
        var cache = NewCache();

        var result = await cache.LoadAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Loaded(), Is.EqualTo(Fresh().Loaded()), "the corrupt file is dropped and the fetch serves");
            Assert.That(client.Invocations.Count, Is.EqualTo(1));
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Does.Contain(CoreEvent.CacheFailed), "the corrupt read logs the cache failure");
        });
    }

    [Test]
    public async Task Unwritable_cache_path_serves_the_fetch_and_logs()
    {
        // A folder that never exists: the write fails with an IOException, the fetch still serves.
        var blocked = Path.Combine(Path.GetTempPath(), $"dabradio-blocked-{Guid.NewGuid():N}", "stations.json");
        var cache = new StationCache(blocked, client.Object, clock, logger);

        var result = await cache.LoadAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Loaded(), Is.EqualTo(Fresh().Loaded()), "the fetch serves even though nothing could be cached");
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Does.Contain(CoreEvent.CacheFailed));
        });
    }

    private StationCache NewCache() => new(path, client.Object, clock, logger);

    private static ReadResult<IReadOnlyList<Station>> Fresh() =>
        new([new Station("uuid-test", "Test FM", "https://stream.example/test.mp3", null, "MP3", 128, false)]);
}
