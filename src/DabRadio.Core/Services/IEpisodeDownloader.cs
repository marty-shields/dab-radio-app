using DabRadio.Core.Data;
using DabRadio.Core.Domain;

namespace DabRadio.Core.Services;

/// <summary>Why a download request ended, when it did not fail — a failure comes back as <see cref="ReadFailed"/>.</summary>
public enum EpisodeDownloadResult
{
    /// <summary>The file is on disk and its record is saved.</summary>
    Completed,

    /// <summary>The user cancelled it; the partial file is deleted and the next queued download starts.</summary>
    Cancelled,

    /// <summary>The episode is at or above the size cap; nothing was written.</summary>
    TooLarge,
}

/// <summary>Downloads episodes one at a time, in request order, and keeps one record per complete download.
/// The queue is in memory only: a cold start clears it, and queued rows return to fresh.</summary>
public interface IEpisodeDownloader
{
    /// <summary>The episode downloading now, or null when nothing is; the row's "Downloading" state reads it.</summary>
    string? ActiveId { get; }

    /// <summary>How far the active download has got, 0-100; null while unknown (no Content-Length) or when nothing downloads.</summary>
    int? Percent { get; }

    /// <summary>The queued episode ids, in the order they will download.</summary>
    IReadOnlyList<string> QueuedIds { get; }

    /// <summary>Raised when <see cref="ActiveId"/>, <see cref="Percent"/> or <see cref="QueuedIds"/> changed.</summary>
    event Action? StateChanged;

    /// <summary>Raised when the cap's eviction removed a download; the evicted row loses its ⬇.</summary>
    event Action<EpisodeDownloadRecord>? Evicted;

    /// <summary>Downloads the episode now, or queues it behind the active one; a second request for the same episode
    /// does not download it again but comes back with the first request's result, and an episode with a complete
    /// record comes back completed without downloading.</summary>
    Task<ReadResult<EpisodeDownloadResult>> DownloadAsync(PodcastEpisode episode);

    /// <summary>Cancels the episode's download — the active one or a queued one; the partial file is deleted.</summary>
    Task CancelAsync(string episodeId);

    /// <summary>Removes the episode's record at once; its file stays on disk until the undo window passes, so Undo
    /// can bring it back. Watched and progress records are untouched.</summary>
    Task RemoveAsync(string episodeId);

    /// <summary>Cancels a pending deferred delete and restores the record; after the window passed there is nothing to undo.</summary>
    Task UndoRemoveAsync(string episodeId);

    /// <summary>Deletes the episode's record and file at once, cancelling any download or pending delete of it;
    /// marking an episode watched uses this, so watched and downloaded never coexist.</summary>
    Task DeleteAsync(string episodeId);
}
