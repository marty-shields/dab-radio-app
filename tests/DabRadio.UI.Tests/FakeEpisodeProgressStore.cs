using DabRadio.Core.Data;
using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.UI.Tests;

/// <summary>A progress store the test controls: rows a test seeds, reads served from them, and writes recorded.
/// <see cref="MarkWatchedAsync"/> and <see cref="UnmarkWatchedAsync"/> mirror the real store — the row turns
/// watched and keeps no position, or goes entirely.</summary>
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

    public Task<IReadOnlyList<EpisodeProgressRecord>> AllAsync() => Task.FromResult<IReadOnlyList<EpisodeProgressRecord>>(Rows);
}
