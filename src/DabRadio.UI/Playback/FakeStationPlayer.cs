using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.UI.Playback;

/// <summary>The stub player: holds the tuned station and its state and makes no sound. The follow-up task replaces it with a real player behind <see cref="IStationPlayer"/>.</summary>
public sealed class FakeStationPlayer : IStationPlayer
{
    public Station? Current { get; private set; }

    public PlayerState State { get; private set; } = PlayerState.Stopped;

    public string? ErrorReason { get; private set; }

    public event Action? StateChanged;

    public void Play(Station station)
    {
        Current = station;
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
        ErrorReason = null;
        State = PlayerState.Stopped;
        StateChanged?.Invoke();
    }

    // Test helpers
    public void SetState(PlayerState state, string? errorReason = null)
    {
        State = state;
        ErrorReason = errorReason;
        StateChanged?.Invoke();
    }
}
