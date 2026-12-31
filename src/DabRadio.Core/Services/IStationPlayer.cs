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
}
