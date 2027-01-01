using DabRadio.Core.Data;
using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.UI.Tests;

/// <summary>A downloader the test controls: calls recorded, the download result a test sets, and the state the
/// row's Downloading/Queued look reads. <see cref="RaiseStateChanged"/> and <see cref="RaiseEvicted"/> drive the
/// page the way the real downloader does. <see cref="DownloadAsync"/>, <see cref="RemoveAsync"/> and
/// <see cref="UndoRemoveAsync"/> mirror the real downloader's store writes when <see cref="Store"/> is set, so a
/// row's ⬇ follows a completion, a remove, an undo and a watched mark.</summary>
public sealed class FakeEpisodeDownloader : IEpisodeDownloader
{
    private readonly Dictionary<string, EpisodeDownloadRecord> removedRecords = [];
    /// <summary>The episodes download was asked for, in order.</summary>
    public List<PodcastEpisode> Downloaded { get; } = [];

    /// <summary>The ids cancelled, in order.</summary>
    public List<string> Cancelled { get; } = [];

    /// <summary>The ids removed, in order.</summary>
    public List<string> Removed { get; } = [];

    /// <summary>The ids brought back by Undo, in order.</summary>
    public List<string> Undone { get; } = [];

    /// <summary>The ids deleted at once — marking watched frees the file — in order.</summary>
    public List<string> Deleted { get; } = [];

    /// <summary>What <see cref="DownloadAsync"/> answers; a test sets <see cref="EpisodeDownloadResult.TooLarge"/>
    /// or a failure to drive the page's snackbars.</summary>
    public ReadResult<EpisodeDownloadResult> DownloadResult { get; set; } = new(EpisodeDownloadResult.Completed);

    /// <summary>The episode downloading now, as <see cref="ActiveId"/>; a test sets it to show a downloading row.</summary>
    public string? ActiveId { get; set; }

    /// <summary>How far the active download has got, as <see cref="Percent"/>; null shows no percent.</summary>
    public int? Percent { get; set; }

    /// <summary>The queued episode ids, as <see cref="QueuedIds"/>.</summary>
    public List<string> Queue { get; } = [];

    /// <summary>The download store the fake's remove and undo write, as the real downloader's do; a test sets it
    /// when the page's ⬇ marks need to follow a remove and an undo.</summary>
    public IEpisodeDownloadStore? Store { get; set; }

    public IReadOnlyList<string> QueuedIds => Queue;

    public event Action? StateChanged;

    public event Action<EpisodeDownloadRecord>? Evicted;

    /// <summary>Raises <see cref="StateChanged"/>, as the real downloader does when its state changes.</summary>
    public void RaiseStateChanged() => StateChanged?.Invoke();

    /// <summary>Raises <see cref="Evicted"/> for a record, as the cap's eviction does.</summary>
    public void RaiseEvicted(EpisodeDownloadRecord record) => Evicted?.Invoke(record);

    public async Task<ReadResult<EpisodeDownloadResult>> DownloadAsync(PodcastEpisode episode)
    {
        Downloaded.Add(episode);
        if (DownloadResult is EpisodeDownloadResult.Completed && Store is { } store)
        {
            await store.SaveAsync(new EpisodeDownloadRecord
            {
                Id = episode.Id,
                Title = episode.Title,
                FilePath = $"/downloads/{episode.Id}.mp3",
                SizeBytes = 1024,
                CompletedUtc = DateTimeOffset.UtcNow,
            });
        }

        return DownloadResult;
    }

    public Task CancelAsync(string episodeId)
    {
        Cancelled.Add(episodeId);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string episodeId)
    {
        Removed.Add(episodeId);
        if (Store is not { } store)
        {
            return Task.CompletedTask;
        }

        return RemoveFromStoreAsync(store, episodeId);
    }

    private async Task RemoveFromStoreAsync(IEpisodeDownloadStore store, string episodeId)
    {
        var record = await store.GetAsync(episodeId);
        if (record is not null)
        {
            removedRecords[episodeId] = record;
        }

        await store.RemoveAsync(episodeId);
    }

    public Task UndoRemoveAsync(string episodeId)
    {
        Undone.Add(episodeId);
        if (Store is { } store && removedRecords.Remove(episodeId, out var record))
        {
            return store.SaveAsync(record);
        }

        return Task.CompletedTask;
    }

    public async Task DeleteAsync(string episodeId)
    {
        Deleted.Add(episodeId);
        if (Store is { } store)
        {
            await store.RemoveAsync(episodeId);
        }
    }
}
