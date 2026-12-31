using DabRadio.Core.Domain;
using SQLite;

namespace DabRadio.Core.Data;

/// <summary>One stored episode: the fields that rebuild <see cref="PodcastEpisode"/> plus where playback reached.
/// The episode fields are kept on the row so the list and the cold start never need the feed again.</summary>
public sealed class EpisodeProgressRecord
{
    /// <summary>The episode's id; one row per episode.</summary>
    [PrimaryKey]
    public string Id { get; set; } = "";

    public string ShowId { get; set; } = "";

    public string ShowName { get; set; } = "";

    public string Title { get; set; } = "";

    public DateTimeOffset? PublishedUtc { get; set; }

    public string? Duration { get; set; }

    public string EnclosureUrl { get; set; } = "";

    /// <summary>Where playback reached, in seconds; 0 for a watched or never-played episode.</summary>
    public double PositionSeconds { get; set; }

    /// <summary>The duration the player reported, in seconds; 0 when it never reported one.</summary>
    public double DurationSeconds { get; set; }

    /// <summary>True once the episode is watched; a watched row keeps no position.</summary>
    public bool Watched { get; set; }

    /// <summary>When the row was last written (UTC); the cold start restores the most recent in-progress row by it.</summary>
    public DateTimeOffset UpdatedUtc { get; set; }

    internal static EpisodeProgressRecord From(
        PodcastEpisode episode,
        double positionSeconds,
        double durationSeconds,
        DateTimeOffset updatedUtc,
        bool watched = false) =>
        new()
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
            UpdatedUtc = updatedUtc,
        };

    /// <summary>The episode the row describes.</summary>
    public PodcastEpisode ToEpisode() => new(Id, ShowId, ShowName, Title, PublishedUtc, Duration, EnclosureUrl);
}
