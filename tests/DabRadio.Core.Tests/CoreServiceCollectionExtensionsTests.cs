using DabRadio.Core.Data;
using DabRadio.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace DabRadio.Core.Tests;

public class CoreServiceCollectionExtensionsTests
{
    /// <summary>The service types AddCore owns; the HTTP factory registers its own internals alongside them.</summary>
    private static readonly Type[] OwnServices =
    [
        typeof(TimeProvider),
        typeof(StationCache),
        typeof(IStationCache),
        typeof(DatabaseGate),
        typeof(IEpisodeProgressStore),
        typeof(IEpisodeDownloadStore),
        typeof(ISavedStationStore),
        typeof(ISavedPodcastStore),
        typeof(EpisodeProgressTracker),
    ];

    [Test]
    public void AddCore_RegistersSingletons()
    {
        var services = new ServiceCollection().AddCore("stations.json", "progress.db3");

        Assert.That(
            services.Where(s => OwnServices.Contains(s.ServiceType)).Select(s => (s.ServiceType, s.ImplementationType, s.Lifetime)),
            Is.EquivalentTo(new[]
            {
                (typeof(TimeProvider), (Type?)null, ServiceLifetime.Singleton),
                (typeof(StationCache), (Type?)null, ServiceLifetime.Singleton),
                (typeof(IStationCache), (Type?)null, ServiceLifetime.Singleton),
                (typeof(DatabaseGate), typeof(DatabaseGate), ServiceLifetime.Singleton),
                (typeof(IEpisodeProgressStore), (Type?)null, ServiceLifetime.Singleton),
                (typeof(IEpisodeDownloadStore), (Type?)null, ServiceLifetime.Singleton),
                (typeof(ISavedStationStore), (Type?)null, ServiceLifetime.Singleton),
                (typeof(ISavedPodcastStore), (Type?)null, ServiceLifetime.Singleton),
                (typeof(EpisodeProgressTracker), typeof(EpisodeProgressTracker), ServiceLifetime.Singleton),
            }));
    }

    [Test]
    public void AddCore_RegistersTheTypedHttpClients()
    {
        var services = new ServiceCollection().AddCore("stations.json", "progress.db3");

        Assert.Multiple(() =>
        {
            // Each read client is a typed client — the factory pool owns its connections — and is forwarded
            // as the singleton its consumers ask for.
            Assert.That(DescriptorOf(services, typeof(RadioBrowserClient)), Is.EqualTo(((Type?)null, ServiceLifetime.Transient)));
            Assert.That(DescriptorOf(services, typeof(IRadioBrowserClient)), Is.EqualTo(((Type?)null, ServiceLifetime.Singleton)));
            Assert.That(DescriptorOf(services, typeof(ItunesSearchClient)), Is.EqualTo(((Type?)null, ServiceLifetime.Transient)));
            Assert.That(DescriptorOf(services, typeof(IPodcastSearchClient)), Is.EqualTo(((Type?)null, ServiceLifetime.Singleton)));
            Assert.That(DescriptorOf(services, typeof(RssPodcastFeedClient)), Is.EqualTo(((Type?)null, ServiceLifetime.Transient)));
            Assert.That(DescriptorOf(services, typeof(IPodcastFeedClient)), Is.EqualTo(((Type?)null, ServiceLifetime.Singleton)));
        });
    }

    [Test]
    public void AddCore_ResolvesTheTypedHttpClientsWithTheirRequestDefaults()
    {
        using var provider = new ServiceCollection()
            .AddCore("stations.json", "progress.db3")
            .BuildServiceProvider();

        Assert.Multiple(() =>
        {
            Assert.That(provider.GetRequiredService<IRadioBrowserClient>(), Is.InstanceOf<RadioBrowserClient>());
            Assert.That(provider.GetRequiredService<IPodcastSearchClient>(), Is.InstanceOf<ItunesSearchClient>());
            Assert.That(provider.GetRequiredService<IPodcastFeedClient>(), Is.InstanceOf<RssPodcastFeedClient>());

            var factory = provider.GetRequiredService<IHttpClientFactory>();
            Assert.That(ClientOf(factory, typeof(RadioBrowserClient)).Timeout, Is.EqualTo(TimeSpan.FromSeconds(15)),
                "a stalled request must fail into the retry path, not hang playback on \"Buffering\" forever");
            Assert.That(ClientOf(factory, typeof(RadioBrowserClient)).DefaultRequestHeaders.UserAgent.ToString(),
                Is.EqualTo(RadioBrowserClient.UserAgent));
            Assert.That(ClientOf(factory, typeof(ItunesSearchClient)).Timeout, Is.EqualTo(TimeSpan.FromSeconds(15)));
            Assert.That(ClientOf(factory, typeof(RssPodcastFeedClient)).Timeout, Is.EqualTo(TimeSpan.FromSeconds(15)));
        });
    }

    private static (Type? ImplementationType, ServiceLifetime Lifetime) DescriptorOf(IServiceCollection services, Type serviceType)
    {
        var descriptor = services.Single(s => s.ServiceType == serviceType);
        return (descriptor.ImplementationType, descriptor.Lifetime);
    }

    /// <summary>The factory pool's client for a typed client; the pool keys it by the client's type name.</summary>
    private static HttpClient ClientOf(IHttpClientFactory factory, Type clientType) => factory.CreateClient(clientType.Name);

    [Test]
    public void AddCore_ResolvesTheProgressStoreBehindItsInterface()
    {
        using var provider = new ServiceCollection()
            .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>))
            .AddCore("stations.json", "progress.db3")
            .BuildServiceProvider();

        Assert.That(provider.GetRequiredService<IEpisodeProgressStore>(), Is.InstanceOf<EpisodeProgressStore>());
    }

    [Test]
    public void AddCore_ResolvesTheDownloadStoreBehindItsInterface()
    {
        using var provider = new ServiceCollection()
            .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>))
            .AddCore("stations.json", "progress.db3")
            .BuildServiceProvider();

        Assert.That(provider.GetRequiredService<IEpisodeDownloadStore>(), Is.InstanceOf<EpisodeDownloadStore>());
    }

    [Test]
    public void AddCore_ResolvesSavedStores()
    {
        using var provider = new ServiceCollection()
            .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>))
            .AddCore("stations.json", "progress.db3")
            .BuildServiceProvider();

        Assert.Multiple(() =>
        {
            Assert.That(provider.GetRequiredService<ISavedStationStore>(), Is.InstanceOf<SavedStationStore>());
            Assert.That(provider.GetRequiredService<ISavedPodcastStore>(), Is.InstanceOf<SavedPodcastStore>());
        });
    }

    [Test]
    public void AddCore_TimeIsTheSystemClock()
    {
        var time = new ServiceCollection().AddCore("stations.json", "progress.db3")
            .Single(s => s.ServiceType == typeof(TimeProvider)).ImplementationInstance;

        Assert.That(time, Is.SameAs(TimeProvider.System));
    }

    [Test]
    public void AddCore_ResolvesTheCacheWithTheGivenPath()
    {
        using var provider = new ServiceCollection()
            .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>))
            .AddCore("stations.json", "progress.db3")
            .BuildServiceProvider();

        Assert.That(provider.GetRequiredService<IStationCache>(), Is.InstanceOf<StationCache>());
    }
}
