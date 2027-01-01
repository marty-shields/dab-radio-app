using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.Core.Tests.Fixtures;

/// <summary>The stub player the tracker tests drive: holds the state, episode, position and duration the tracker
/// reads, and enforces the one-stream contract of the real player.</summary>
internal sealed class FakeStationPlayer : IStationPlayer
{
    public Station? Current { get; set; }

    public PodcastEpisode? CurrentEpisode { get; set; }

    public PlayerState State { get; set; } = PlayerState.Stopped;

    public string? ErrorReason { get; set; }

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

    public TimeSpan? Duration { get; set; }

    public event Action? StateChanged;

    public event Action? PositionChanged;

    public void Play(Station station)
    {
        Current = station;
        CurrentEpisode = null;
        State = PlayerState.Playing;
        StateChanged?.Invoke();
    }

    public void Play(PodcastEpisode episode)
    {
        Current = null;
        CurrentEpisode = episode;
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
        State = PlayerState.Stopped;
        StateChanged?.Invoke();
    }

    public void Show(PodcastEpisode episode)
    {
        Current = null;
        CurrentEpisode = episode;
        State = PlayerState.Stopped;
        StateChanged?.Invoke();
    }

    public void Seek(TimeSpan position) => Position = position;
}
