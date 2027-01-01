using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.UI.Playback;

/// <summary>The stub player: holds the tuned station or episode and its state and makes no sound; one stream at a time, each replacing the other.</summary>
public sealed class FakeStationPlayer : IStationPlayer
{
    public Station? Current { get; private set; }

    public PodcastEpisode? CurrentEpisode { get; private set; }

    public PlayerState State { get; private set; } = PlayerState.Stopped;

    public string? ErrorReason { get; private set; }

    private TimeSpan position;

    /// <summary>Where playback has reached; a test sets it (raising <see cref="PositionChanged"/>) and
    /// <see cref="Seek"/> moves it.</summary>
    public TimeSpan Position
    {
        get => position;
        set
        {
            position = value;
            PositionChanged?.Invoke();
        }
    }

    /// <summary>The duration the player would report; null until a test sets it.</summary>
    public TimeSpan? Duration { get; set; }

    public event Action? StateChanged;

    public event Action? PositionChanged;

    public void Play(Station station)
    {
        Current = station;
        CurrentEpisode = null;
        ErrorReason = null;
        State = PlayerState.Playing;
        StateChanged?.Invoke();
    }

    public void Play(PodcastEpisode episode)
    {
        Current = null;
        CurrentEpisode = episode;
        ErrorReason = null;
        State = PlayerState.Playing;
        StateChanged?.Invoke();
    }

    public void Stop()
    {
        State = PlayerState.Stopped;
        StateChanged?.Invoke();
    }

    public void Show(Station station)
    {
        Current = station;
        CurrentEpisode = null;
        ErrorReason = null;
        State = PlayerState.Stopped;
        StateChanged?.Invoke();
    }

    public void Show(PodcastEpisode episode)
    {
        Current = null;
        CurrentEpisode = episode;
        ErrorReason = null;
        State = PlayerState.Stopped;
        StateChanged?.Invoke();
    }

    public void Seek(TimeSpan position) => Position = position;

    // Test helpers
    public void SetState(PlayerState state, string? errorReason = null)
    {
        State = state;
        ErrorReason = errorReason;
        StateChanged?.Invoke();
    }
}
