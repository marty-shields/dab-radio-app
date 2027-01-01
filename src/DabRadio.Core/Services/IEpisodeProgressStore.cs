using DabRadio.Core.Data;
using DabRadio.Core.Domain;

namespace DabRadio.Core.Services;

/// <summary>Episode playback progress and watched state, one SQLite row per episode. A failed operation never throws:
/// it logs and behaves as "no data" (null or empty), so the app keeps running without progress.</summary>
public interface IEpisodeProgressStore
{
    /// <summary>Saves or replaces the episode's row with where playback reached and the duration the player reported.</summary>
    Task SaveProgressAsync(PodcastEpisode episode, TimeSpan position, TimeSpan duration);

    /// <summary>The episode's stored row, or null when it has none.</summary>
    Task<EpisodeProgressRecord?> GetAsync(string id);

    /// <summary>Marks the episode watched, deleting any saved position; an episode with no row yet gets one.</summary>
    Task MarkWatchedAsync(PodcastEpisode episode);

    /// <summary>Marks every episode watched in batches of at most 500, one transaction per batch; failures are
    /// logged and swallowed per the store's policy.</summary>
    Task MarkWatchedBatchAsync(IReadOnlyList<PodcastEpisode> episodes);

    /// <summary>Deletes the episode's row: the episode is unwatched with no saved position, and plays from 0 next time.</summary>
    Task UnmarkWatchedAsync(PodcastEpisode episode);

    /// <summary>The most recently updated unwatched episode with a saved position, or null when none qualifies.</summary>
    Task<PodcastEpisode?> LastInProgressAsync();

    /// <summary>Every stored row, for the episode list's row states.</summary>
    Task<IReadOnlyList<EpisodeProgressRecord>> AllAsync();
}
