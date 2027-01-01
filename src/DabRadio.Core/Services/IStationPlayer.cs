using DabRadio.Core.Domain;

namespace DabRadio.Core.Services;

/// <summary>What the player is doing with the tuned station.</summary>
public enum PlayerState
{
    Stopped,
    Buffering,
    Playing,
    Failed,
}

/// <summary>Plays the tuned station or podcast episode; one stream at a time, each replacing the other.</summary>
public interface IStationPlayer
{
    Station? Current { get; }

    PodcastEpisode? CurrentEpisode { get; }

    PlayerState State { get; }

    string? ErrorReason { get; }

    event Action? StateChanged;

    /// <summary>Fires on each position-cache refresh, about every 500 ms while the player lives.</summary>
    event Action? PositionChanged;

    /// <summary>Starts the station: the only way sound begins; any playing episode stops.</summary>
    void Play(Station station);

    /// <summary>Starts the episode: the only way sound begins; any tuned station stops.</summary>
    void Play(PodcastEpisode episode);

    /// <summary>Stops the sound and keeps the station tuned.</summary>
    void Stop();

    /// <summary>Tunes the station without playing it, for a cold start restore.</summary>
    void Show(Station station);

    /// <summary>Tunes the episode without playing it, for a cold start restore.</summary>
    void Show(PodcastEpisode episode);

    /// <summary>Where playback has reached; 0 before an episode loads. The progress tracker saves it while the episode plays.</summary>
    TimeSpan Position { get; }

    /// <summary>The loaded episode's duration as the player reports it; null before load or when unknown (a live stream).</summary>
    TimeSpan? Duration { get; }

    /// <summary>Moves playback to <paramref name="position"/>, for resuming an episode at its saved place.</summary>
    void Seek(TimeSpan position);
}
