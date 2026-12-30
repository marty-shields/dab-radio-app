using DabRadio.Core.Domain;
using DabRadio.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;

namespace DabRadio.Core.Tests.Services;

public class StationCacheTests
{
    private FakeTimeProvider clock = null!;
    private Mock<IRadioBrowserClient> client = null!;
    private string path = "";

    [SetUp]
    public void SetUp()
    {
        path = Path.Combine(Path.GetTempPath(), $"dabradio-cache-{Guid.NewGuid():N}.json");
        clock = new FakeTimeProvider();
        client = new Mock<IRadioBrowserClient>();
        client.Setup(c => c.SearchAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Fresh());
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

    private StationCache NewCache() => new(path, client.Object, clock, NullLogger<StationCache>.Instance);

    private static ReadResult<IReadOnlyList<Station>> Fresh() =>
        new([new Station("uuid-test", "Test FM", "https://stream.example/test.mp3", null, "MP3", 128, false)]);
}
