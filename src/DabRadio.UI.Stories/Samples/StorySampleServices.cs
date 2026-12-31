using DabRadio.Core.Services;
using DabRadio.UI.Playback;
using Microsoft.Extensions.DependencyInjection;

namespace DabRadio.UI.Stories.Samples;

public static class StorySampleServices
{
    /// <summary>Registers the services the stories' screens resolve, backed by sample data.</summary>
    public static IServiceCollection AddDabRadioStorySamples(this IServiceCollection services) => services
        .AddSingleton<IStationCache, SampleStationCache>()
        .AddSingleton<IStationPlayer, FakeStationPlayer>()
        .AddSingleton<ILastStationStore, SampleLastStationStore>()
        .AddSingleton<ISavedStationStore, SampleSavedStationStore>()
        .AddSingleton<IPodcastSearchClient, SamplePodcastSearchClient>()
        .AddSingleton<IPodcastFeedClient, SamplePodcastFeedClient>()
        .AddSingleton<ISavedPodcastStore, SampleSavedPodcastStore>()
        .AddSingleton<ILastEpisodeStore, SampleLastEpisodeStore>()
        .AddSingleton<IAppVersion, SampleAppVersion>();
}
