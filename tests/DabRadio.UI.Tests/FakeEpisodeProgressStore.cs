using DabRadio.Core.Data;
using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.UI.Tests;

/// <summary>A progress store the test controls: rows a test seeds, reads served from them, and writes recorded.
/// <see cref="MarkWatchedAsync"/> and <see cref="UnmarkWatchedAsync"/> mirror the real store — the row turns
/// watched and keeps no position, or goes entirely; <see cref="MarkWatchedBatchAsync"/> applies the same row
/// semantics per episode, and <see cref="BatchGate"/> holds it mid-run when a test sets one.</summary>
public sealed class FakeEpisodeProgressStore : IEpisodeProgressStore
{
    /// <summary>The rows the reads serve; a test seeds one per episode it cares about.</summary>
    public List<EpisodeProgressRecord> Rows { get; } = [];

    /// <summary>The saves the pages asked for, in order, as (episode, position, duration).</summary>
    public List<(PodcastEpisode Episode, TimeSpan Position, TimeSpan Duration)> Saved { get; } = [];

    /// <summary>The ids marked watched, in order.</summary>
    public List<string> MarkedWatched { get; } = [];

    /// <summary>The ids unmarked, in order.</summary>
    public List<string> Unmarked { get; } = [];

    /// <summary>The batches <see cref="MarkWatchedBatchAsync"/> was asked for, in call order.</summary>
    public List<IReadOnlyList<PodcastEpisode>> MarkedWatchedBatches { get; } = [];

    /// <summary>When set, <see cref="MarkWatchedBatchAsync"/> awaits it before applying the rows, so a test can
    /// hold a mark-all mid-run and watch the busy state.</summary>
    public Task? BatchGate { get; set; }

    /// <summary>Adds a row for an episode, as if playback had reached <paramref name="positionSeconds"/> of a
    /// <paramref name="durationSeconds"/> episode; the test can then reorder or rewatch it.</summary>
    public EpisodeProgressRecord Seed(PodcastEpisode episode, double positionSeconds, double durationSeconds, bool watched = false)
    {
        var row = new EpisodeProgressRecord
        {
            Id = episode.Id,
            ShowId = episode.ShowId,
            ShowName = episode.ShowName,
            Title = episode.Title,
            PublishedUtc = episode.PublishedUtc,
            Duration = episode.Duration,
            EnclosureUrl = episode.EnclosureUrl,
            PositionSeconds = positionSeconds,
            DurationSeconds = durationSeconds,
            Watched = watched,
            UpdatedUtc = DateTimeOffset.UtcNow,
        };
        Rows.Add(row);
        return row;
    }

    public Task SaveProgressAsync(PodcastEpisode episode, TimeSpan position, TimeSpan duration)
    {
        Saved.Add((episode, position, duration));
        return Task.CompletedTask;
    }

    public Task MarkWatchedAsync(PodcastEpisode episode)
    {
        MarkedWatched.Add(episode.Id);
        var row = Rows.FirstOrDefault(r => r.Id == episode.Id);
        if (row is null)
        {
            Seed(episode, 0, 0, watched: true);
        }
        else
        {
            row.Watched = true;
            row.PositionSeconds = 0;
        }

        return Task.CompletedTask;
    }

    public async Task MarkWatchedBatchAsync(IReadOnlyList<PodcastEpisode> episodes)
    {
        MarkedWatchedBatches.Add(episodes);
        if (BatchGate is { } gate)
        {
            await gate;
        }

        foreach (var episode in episodes)
        {
            await MarkWatchedAsync(episode);
        }
    }

    public Task UnmarkWatchedAsync(PodcastEpisode episode)
    {
        Unmarked.Add(episode.Id);
        Rows.RemoveAll(r => r.Id == episode.Id);
        return Task.CompletedTask;
    }

    public Task<EpisodeProgressRecord?> GetAsync(string id) => Task.FromResult(Rows.FirstOrDefault(r => r.Id == id));

    public Task<PodcastEpisode?> LastInProgressAsync() => Task.FromResult(Rows
        .Where(r => !r.Watched && r.PositionSeconds > 0)
        .OrderByDescending(r => r.UpdatedUtc)
        .FirstOrDefault()?.ToEpisode());

    public Task<IReadOnlyList<EpisodeProgressRecord>> AllAsync() => Task.FromResult<IReadOnlyList<EpisodeProgressRecord>>(Rows.ToList()); // A copy, as SQLite's fresh read serves one.
}
