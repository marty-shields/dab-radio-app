using DabRadio.Core.Data;
using DabRadio.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DabRadio.Core;

/// <summary>Registers Core's services. The host also registers logging, an <see cref="IAppVersion"/>, an <see cref="ILastStationStore"/> and an <see cref="IStationPlayer"/>.</summary>
public static class CoreServiceCollectionExtensions
{
    /// <summary>Registers the station list client and its cache, the saved station and podcast stores, and the episode
    /// progress store and tracker; <paramref name="stationCachePath"/> is where the cached list is kept,
    /// <paramref name="databasePath"/> the database holding the progress, saved station and saved podcast tables.</summary>
    public static IServiceCollection AddCore(this IServiceCollection services, string stationCachePath, string databasePath)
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
            .AddSingleton<IPodcastFeedClient, RssPodcastFeedClient>()
            .AddSingleton<DatabaseGate>()
            .AddSingleton<IEpisodeProgressStore>(sp => EpisodeProgressStore.Create(sp, databasePath))
            .AddSingleton<ISavedStationStore>(sp => SavedStationStore.Create(sp, databasePath))
            .AddSingleton<ISavedPodcastStore>(sp => SavedPodcastStore.Create(sp, databasePath))
            .AddSingleton<EpisodeProgressTracker>();
        return services;
    }
}
