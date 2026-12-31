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
        var services = new ServiceCollection().AddCore("stations.json");

        Assert.That(services.Select(s => (s.ServiceType, s.ImplementationType, s.Lifetime)), Is.EquivalentTo(new[]
        {
            (typeof(TimeProvider), (Type?)null, ServiceLifetime.Singleton),
            (typeof(IRadioBrowserClient), typeof(RadioBrowserClient), ServiceLifetime.Singleton),
            (typeof(StationCache), (Type?)null, ServiceLifetime.Singleton),
            (typeof(IStationCache), (Type?)null, ServiceLifetime.Singleton),
            (typeof(IPodcastSearchClient), typeof(ItunesSearchClient), ServiceLifetime.Singleton),
            (typeof(IPodcastFeedClient), typeof(RssPodcastFeedClient), ServiceLifetime.Singleton),
        }));
    }

    [Test]
    public void AddCore_TimeIsTheSystemClock()
    {
        var time = new ServiceCollection().AddCore("stations.json")
            .Single(s => s.ServiceType == typeof(TimeProvider)).ImplementationInstance;

        Assert.That(time, Is.SameAs(TimeProvider.System));
    }

    [Test]
    public void AddCore_ResolvesTheCacheWithTheGivenPath()
    {
        using var provider = new ServiceCollection()
            .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>))
            .AddCore("stations.json")
            .BuildServiceProvider();

        Assert.That(provider.GetRequiredService<IStationCache>(), Is.InstanceOf<StationCache>());
    }
}
