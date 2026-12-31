using DabRadio.Core.Data;
using DabRadio.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SQLite;

namespace DabRadio.Core;

/// <summary>Registers Core's services. The host also registers logging, an <see cref="IAppVersion"/>, an <see cref="ILastStationStore"/> and an <see cref="IStationPlayer"/>.</summary>
public static class CoreServiceCollectionExtensions
{
    /// <summary>Registers the station list client and its cache, and the episode progress store and tracker;
    /// <paramref name="stationCachePath"/> is where the cached list is kept, <paramref name="databasePath"/> the progress database.</summary>
    public static IServiceCollection AddCore(this IServiceCollection services, string stationCachePath, string databasePath)
    {
        // One connection for the process, shared by the stores through the gate; it is not registered itself.
        var connection = new SQLiteAsyncConnection(databasePath);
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
            .AddSingleton(sp => ActivatorUtilities.CreateInstance<EpisodeProgressStore>(sp, connection))
            .AddSingleton<IEpisodeProgressStore>(sp => sp.GetRequiredService<EpisodeProgressStore>())
            .AddSingleton<EpisodeProgressTracker>();
        return services;
    }
}
