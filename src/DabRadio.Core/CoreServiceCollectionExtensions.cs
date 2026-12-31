using DabRadio.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DabRadio.Core;

/// <summary>Registers Core's services. The host also registers logging, an <see cref="IAppVersion"/>, an <see cref="ILastStationStore"/> and an <see cref="ILastEpisodeStore"/>.</summary>
public static class CoreServiceCollectionExtensions
{
    /// <summary>Registers the station list client and its cache; <paramref name="stationCachePath"/> is where the cached list is kept.</summary>
    public static IServiceCollection AddCore(this IServiceCollection services, string stationCachePath)
    {
        services
            .AddSingleton(TimeProvider.System)
            .AddSingleton<IRadioBrowserClient, RadioBrowserClient>()
            .AddSingleton(sp => new StationCache(
                stationCachePath,
                sp.GetRequiredService<IRadioBrowserClient>(),
                sp.GetRequiredService<TimeProvider>(),
                sp.GetRequiredService<ILogger<StationCache>>()))
            .AddSingleton<IStationCache>(sp => sp.GetRequiredService<StationCache>())
            .AddSingleton<IPodcastSearchClient, ItunesSearchClient>()
            .AddSingleton<IPodcastFeedClient, RssPodcastFeedClient>();
        return services;
    }
}
