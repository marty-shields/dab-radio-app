using DabRadio.Core.Services;

namespace DabRadio.Core.Tests;

[TestFixture]
public class PlaybackStateTests
{
    [Test]
    public void Begin_play_shows_buffering_and_raises_state_changed()
    {
        var machine = new PlaybackStateMachine();
        var raised = 0;
        machine.StateChanged += () => raised++;

        machine.BeginPlay();

        Assert.Multiple(() =>
        {
            Assert.That(machine.State, Is.EqualTo(PlayerState.Buffering));
            Assert.That(machine.ErrorReason, Is.Null);
            Assert.That(raised, Is.EqualTo(1));
        });
    }

    [Test]
    public void Failures_retry_every_five_seconds_then_fail_with_the_reason()
    {
        var machine = new PlaybackStateMachine();

        for (var attempt = 1; attempt <= 11; attempt++)
        {
            Assert.That(machine.OnFailure($"boom {attempt}"), Is.EqualTo(PlaybackStateMachine.RetryInterval), $"attempt {attempt}");
        }

        Assert.That(machine.OnFailure("boom 12"), Is.Null);
        Assert.Multiple(() =>
        {
            Assert.That(machine.State, Is.EqualTo(PlayerState.Failed));
            Assert.That(machine.ErrorReason, Is.EqualTo("boom 12"));
        });
    }

    [Test]
    public void A_new_play_resets_the_retry_window_and_the_error()
    {
        var machine = new PlaybackStateMachine();
        machine.OnFailure("one");
        machine.OnFailure("two");

        machine.BeginPlay();

        Assert.Multiple(() =>
        {
            Assert.That(machine.State, Is.EqualTo(PlayerState.Buffering));
            Assert.That(machine.ErrorReason, Is.Null);
        });

        for (var attempt = 1; attempt <= 11; attempt++)
        {
            Assert.That(machine.OnFailure($"x{attempt}"), Is.EqualTo(PlaybackStateMachine.RetryInterval));
        }

        Assert.That(machine.OnFailure("x12"), Is.Null);
        Assert.That(machine.State, Is.EqualTo(PlayerState.Failed));
    }

    [Test]
    public void Reset_shows_stopped_and_clears_the_error()
    {
        var machine = new PlaybackStateMachine();
        machine.BeginPlay();
        machine.OnFailure("boom");

        machine.Reset();

        Assert.Multiple(() =>
        {
            Assert.That(machine.State, Is.EqualTo(PlayerState.Stopped));
            Assert.That(machine.ErrorReason, Is.Null);
        });
    }

    [Test]
    public void OnPlaying_clears_error_and_state()
    {
        var machine = new PlaybackStateMachine();
        machine.BeginPlay();
        machine.OnFailure("boom");
        machine.OnFailure("boom 2");

        machine.OnPlaying();

        Assert.Multiple(() =>
        {
            Assert.That(machine.State, Is.EqualTo(PlayerState.Playing));
            Assert.That(machine.ErrorReason, Is.Null, "A success after failures must not leave the stale reason on the error UI.");
        });
    }

    [Test]
    public void Reset_clears_the_retry_window()
    {
        var machine = new PlaybackStateMachine();
        for (var attempt = 1; attempt <= 11; attempt++)
        {
            machine.OnFailure($"boom {attempt}");
        }

        machine.Reset();

        // The window starts over: a full twelve failures follow before the failure sticks.
        for (var attempt = 1; attempt <= 11; attempt++)
        {
            Assert.That(machine.OnFailure($"x{attempt}"), Is.EqualTo(PlaybackStateMachine.RetryInterval), $"attempt {attempt}");
        }

        Assert.That(machine.OnFailure("x12"), Is.Null);
    }

    // On a device the retry window closed into Failed and a late Media3 buffering callback from the
    // re-armed play overwrote it: the card stuck on Buffering forever. Failed holds until BeginPlay or
    // Reset, so late callbacks cannot resurrect a state the terminal failure replaced.
    [Test]
    public void Once_the_window_closes_Failed_holds_until_a_new_play_or_reset()
    {
        var machine = new PlaybackStateMachine();
        for (var attempt = 1; attempt <= 12; attempt++)
        {
            machine.OnFailure($"boom {attempt}");
        }

        var raised = 0;
        machine.StateChanged += () => raised++;

        machine.OnBuffering();
        machine.OnPlaying();
        machine.OnStopped();

        Assert.Multiple(() =>
        {
            Assert.That(machine.State, Is.EqualTo(PlayerState.Failed));
            Assert.That(machine.ErrorReason, Is.EqualTo("boom 12"), "A late callback must not clear the terminal failure's reason either.");
            Assert.That(raised, Is.EqualTo(0), "A late callback that changes nothing must not raise StateChanged.");
        });

        machine.BeginPlay();

        Assert.Multiple(() =>
        {
            Assert.That(machine.State, Is.EqualTo(PlayerState.Buffering));
            Assert.That(machine.ErrorReason, Is.Null);
            Assert.That(raised, Is.EqualTo(1));
        });

        // Reset re-opens the window from Failed too.
        for (var attempt = 1; attempt <= 12; attempt++)
        {
            machine.OnFailure($"x{attempt}");
        }

        Assert.That(machine.State, Is.EqualTo(PlayerState.Failed));
        machine.Reset();
        Assert.That(machine.State, Is.EqualTo(PlayerState.Stopped));
    }

    [Test]
    public void Player_reports_drive_state_and_raise_only_on_change()
    {
        var machine = new PlaybackStateMachine();
        var raised = 0;
        machine.StateChanged += () => raised++;

        machine.BeginPlay();
        machine.OnBuffering();
        machine.OnPlaying();
        machine.OnPlaying();
        machine.OnStopped();

        Assert.Multiple(() =>
        {
            Assert.That(machine.State, Is.EqualTo(PlayerState.Stopped));
            Assert.That(raised, Is.EqualTo(3));
        });
    }
}
