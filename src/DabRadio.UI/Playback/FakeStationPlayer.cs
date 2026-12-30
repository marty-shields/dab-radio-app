using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.UI.Playback;

/// <summary>The stub player: holds the tuned station and its state and makes no sound. The follow-up task replaces it with a real player behind <see cref="IStationPlayer"/>.</summary>
public sealed class FakeStationPlayer : IStationPlayer
{
    public Station? Current { get; private set; }

    public PlayerState State { get; private set; } = PlayerState.Stopped;

    public void Play(Station station)
    {
        Current = station;
        State = PlayerState.Playing;
    }

    public void Stop() => State = PlayerState.Stopped;

    public void Show(Station station)
    {
        Current = station;
        State = PlayerState.Stopped;
    }
}
