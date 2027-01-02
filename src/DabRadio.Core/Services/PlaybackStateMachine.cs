namespace DabRadio.Core.Services;

/// <summary>
/// Playback state and retry-window bookkeeping for the station player: one state at a time, and a resolve
/// or playback failure retries every <see cref="RetryInterval"/> until the window runs out, then fails for good.
/// </summary>
public sealed class PlaybackStateMachine
{
    /// <summary>Gap between retries inside the window; the window is <see cref="MaxAttempts"/> of them, one minute in total.</summary>
    public static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(5);

    /// <summary>Failures tolerated before the window runs out and playback fails for good.</summary>
    private const int MaxAttempts = 12;

    private readonly object gate = new();
    private PlayerState state = PlayerState.Stopped;
    private string? errorReason;
    private int attempts;

    public PlayerState State
    {
        get { lock (gate) { return state; } }
    }

    /// <summary>Why the latest failure happened, or null while nothing has failed or the window has reset.</summary>
    public string? ErrorReason
    {
        get { lock (gate) { return errorReason; } }
    }

    public event Action? StateChanged;

    /// <summary>Starts a new play: clears the retry window and the error, and shows Buffering.</summary>
    public void BeginPlay()
    {
        lock (gate)
        {
            attempts = 0;
            errorReason = null;
            SetState(PlayerState.Buffering);
        }
    }

    /// <summary>Clears the retry window and the error for Stop or Show, and shows Stopped.</summary>
    public void Reset()
    {
        lock (gate)
        {
            attempts = 0;
            errorReason = null;
            SetState(PlayerState.Stopped);
        }
    }

    /// <summary>
    /// Records a resolve or playback failure: the delay before the next retry, or null once the window is
    /// out, in which case the state becomes Failed and keeps the reason.
    /// </summary>
    public TimeSpan? OnFailure(string reason)
    {
        lock (gate)
        {
            errorReason = reason;
            if (++attempts >= MaxAttempts)
            {
                SetState(PlayerState.Failed);
                return null;
            }

            return RetryInterval;
        }
    }

    /// <summary>Reports the player buffering; shows Buffering.</summary>
    public void OnBuffering()
    {
        lock (gate) { SetState(PlayerState.Buffering); }
    }

    /// <summary>Reports audio playing; shows Playing and clears the last failure's reason, so a success
    /// after failures leaves no stale error on the UI.</summary>
    public void OnPlaying()
    {
        lock (gate)
        {
            errorReason = null;
            SetState(PlayerState.Playing);
        }
    }

    /// <summary>Reports audio halted while the station stays tuned; shows Stopped.</summary>
    public void OnStopped()
    {
        lock (gate) { SetState(PlayerState.Stopped); }
    }

    private void SetState(PlayerState newState)
    {
        if (state == newState)
        {
            return;
        }

        state = newState;
        StateChanged?.Invoke();
    }
}
