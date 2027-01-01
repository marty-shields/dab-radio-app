using DabRadio.Core.Data;
using DabRadio.Core.Domain;

namespace DabRadio.Core.Services;

/// <summary>Downloaded episodes, one SQLite row per complete download. A failed operation never throws: it logs and
/// behaves as "no data" (null or empty), so the app keeps running without downloads.</summary>
public interface IEpisodeDownloadStore
{
    /// <summary>The episode's download record, or null when it has none.</summary>
    Task<EpisodeDownloadRecord?> GetAsync(string id);

    /// <summary>Every download record; the cap's total reads this.</summary>
    Task<IReadOnlyList<EpisodeDownloadRecord>> AllAsync();

    /// <summary>Saves or replaces the episode's record.</summary>
    Task SaveAsync(EpisodeDownloadRecord record);

    /// <summary>Deletes the episode's record; the file is the caller's to delete.</summary>
    Task RemoveAsync(string id);

    /// <summary>The URL playback should use: the download's file path when its record and file exist, else the
    /// episode's enclosure; a record whose file is gone is deleted first, so a stale record never outlives one play.</summary>
    Task<string> ResolvePlaybackUrlAsync(PodcastEpisode episode);
}
