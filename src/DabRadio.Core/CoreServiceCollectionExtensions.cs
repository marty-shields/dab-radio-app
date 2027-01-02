using DabRadio.Core.Data;
using DabRadio.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DabRadio.Core;

/// <summary>Registers Core's services. The host also registers logging, an <see cref="IAppVersion"/>, an
/// <see cref="ILastStationStore"/>, an <see cref="IStationPlayer"/> and an <see cref="IEpisodeDownloader"/>.</summary>
public static class CoreServiceCollectionExtensions
{
    /// <summary>Registers the station list client and its cache, the saved station and podcast stores, the episode
    /// progress store and tracker, and the episode download store; <paramref name="stationCachePath"/> is where the
    /// cached list is kept, <paramref name="databasePath"/> the database holding the progress, saved station, saved
    /// podcast and download tables.</summary>
    public static IServiceCollection AddCore(this IServiceCollection services, string stationCachePath, string databasePath)
    {
        // The three read clients are typed clients: the factory pool owns their connections, and each
        // registration carries the client's request defaults.
        services.AddHttpClient<RadioBrowserClient>(RadioBrowserClient.ApplyRequestDefaults);
        services.AddSingleton<IRadioBrowserClient>(sp => sp.GetRequiredService<RadioBrowserClient>());
        services.AddHttpClient<ItunesSearchClient>(client => client.Timeout = HttpRead.RequestTimeout);
        services.AddSingleton<IPodcastSearchClient>(sp => sp.GetRequiredService<ItunesSearchClient>());
        services.AddHttpClient<RssPodcastFeedClient>(client => client.Timeout = HttpRead.RequestTimeout);
        services.AddSingleton<IPodcastFeedClient>(sp => sp.GetRequiredService<RssPodcastFeedClient>());

        services
            .AddSingleton(TimeProvider.System)
            .AddSingleton(sp => new StationCache(
                stationCachePath,
                sp.GetRequiredService<IRadioBrowserClient>(),
                sp.GetRequiredService<TimeProvider>(),
                sp.GetRequiredService<ILogger<StationCache>>()))
            .AddSingleton<IStationCache>(sp => sp.GetRequiredService<StationCache>())
            .AddSingleton<DatabaseGate>()
            .AddSingleton<IEpisodeProgressStore>(sp => EpisodeProgressStore.Create(sp, databasePath))
            .AddSingleton<IEpisodeDownloadStore>(sp => EpisodeDownloadStore.Create(sp, databasePath))
            .AddSingleton<ISavedStationStore>(sp => SavedStationStore.Create(sp, databasePath))
            .AddSingleton<ISavedPodcastStore>(sp => SavedPodcastStore.Create(sp, databasePath))
            .AddSingleton<EpisodeProgressTracker>();
        return services;
    }
}
