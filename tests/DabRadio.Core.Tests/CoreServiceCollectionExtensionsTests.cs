using DabRadio.Core.Data;
using DabRadio.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace DabRadio.Core.Tests;

public class CoreServiceCollectionExtensionsTests
{
    [Test]
    public void AddCore_RegistersSingletons()
    {
        var services = new ServiceCollection().AddCore("stations.json", "progress.db3");

        Assert.That(services.Select(s => (s.ServiceType, s.ImplementationType, s.Lifetime)), Is.EquivalentTo(new[]
        {
            (typeof(TimeProvider), (Type?)null, ServiceLifetime.Singleton),
            (typeof(IRadioBrowserClient), typeof(RadioBrowserClient), ServiceLifetime.Singleton),
            (typeof(StationCache), (Type?)null, ServiceLifetime.Singleton),
            (typeof(IStationCache), (Type?)null, ServiceLifetime.Singleton),
            (typeof(IPodcastSearchClient), typeof(ItunesSearchClient), ServiceLifetime.Singleton),
            (typeof(IPodcastFeedClient), typeof(RssPodcastFeedClient), ServiceLifetime.Singleton),
            (typeof(DatabaseGate), typeof(DatabaseGate), ServiceLifetime.Singleton),
            (typeof(IEpisodeProgressStore), (Type?)null, ServiceLifetime.Singleton),
            (typeof(IEpisodeDownloadStore), (Type?)null, ServiceLifetime.Singleton),
            (typeof(ISavedStationStore), (Type?)null, ServiceLifetime.Singleton),
            (typeof(ISavedPodcastStore), (Type?)null, ServiceLifetime.Singleton),
            (typeof(EpisodeProgressTracker), typeof(EpisodeProgressTracker), ServiceLifetime.Singleton),
        }));
    }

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
