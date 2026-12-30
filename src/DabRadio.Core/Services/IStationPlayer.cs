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

/// <summary>Plays the tuned station. A stub until the follow-up task wires a real player behind it.</summary>
public interface IStationPlayer
{
    Station? Current { get; }

    PlayerState State { get; }

    string? ErrorReason { get; }

    event Action? StateChanged;

    /// <summary>Starts the station: the only way sound begins.</summary>
    void Play(Station station);

    /// <summary>Stops the sound and keeps the station tuned.</summary>
    void Stop();

    /// <summary>Tunes the station without playing it, for a cold start restore.</summary>
    void Show(Station station);
}
