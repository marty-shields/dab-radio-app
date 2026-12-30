using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.Core.Tests;

public class PlaybackStateTests
{
    private static readonly Station StationA = new("uuid-a", "A", "https://a", null, null, null, false);

    private sealed class SimpleFake : IStationPlayer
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

        public void SetState(PlayerState state, string? error = null)
        {
            State = state;
            ErrorReason = error;
            StateChanged?.Invoke();
        }
    }

    [Test]
    public void FakeStationPlayer_RaisesStateChanged_OnPlay()
    {
        var player = new SimpleFake();
        var raised = false;
        player.StateChanged += () => raised = true;

        player.Play(StationA);

        Assert.Multiple(() =>
        {
            Assert.That(player.Current, Is.EqualTo(StationA));
            Assert.That(player.State, Is.EqualTo(PlayerState.Playing));
            Assert.That(raised, Is.True);
        });
    }

    [Test]
    public void FakeStationPlayer_RaisesStateChanged_OnStop()
    {
        var player = new SimpleFake();
        player.Play(StationA);
        var raised = false;
        player.StateChanged += () => raised = true;

        player.Stop();

        Assert.Multiple(() =>
        {
            Assert.That(player.State, Is.EqualTo(PlayerState.Stopped));
            Assert.That(player.Current, Is.EqualTo(StationA));
            Assert.That(raised, Is.True);
        });
    }

    [Test]
    public void FakeStationPlayer_RaisesStateChanged_OnShow()
    {
        var player = new SimpleFake();
        var raised = false;
        player.StateChanged += () => raised = true;

        player.Show(StationA);

        Assert.Multiple(() =>
        {
            Assert.That(player.Current, Is.EqualTo(StationA));
            Assert.That(player.State, Is.EqualTo(PlayerState.Stopped));
            Assert.That(raised, Is.True);
        });
    }

    [Test]
    public void FakeStationPlayer_ErrorReason_Cleared_OnPlay()
    {
        var player = new SimpleFake();
        player.SetState(PlayerState.Failed, "boom");

        player.Play(StationA);

        Assert.That(player.ErrorReason, Is.Null);
        Assert.That(player.State, Is.EqualTo(PlayerState.Playing));
    }
}
