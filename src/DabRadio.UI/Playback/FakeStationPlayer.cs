using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.UI.Playback;

/// <summary>The stub player: holds the tuned station or episode and its state and makes no sound; one stream at a time, each replacing the other.</summary>
public sealed class FakeStationPlayer : IStationPlayer
{
    private readonly IEpisodeProgressStore? progress;

    /// <param name="progress">The progress store an episode play resumes from, mirroring the real player; without one a play leaves the position alone, as the stories run it.</param>
    public FakeStationPlayer(IEpisodeProgressStore? progress = null) => this.progress = progress;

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
        _ = ResumeAsync(episode);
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

    /// <summary>Where the real player resumes an episode: its saved position when the row is unwatched with one,
    /// 0 otherwise. The test store's reads complete synchronously, so the position lands before Play returns.</summary>
    private async Task ResumeAsync(PodcastEpisode episode)
    {
        if (progress is null)
        {
            return;
        }

        var saved = await progress.GetAsync(episode.Id);
        Position = saved is { Watched: false, PositionSeconds: > 0 }
            ? TimeSpan.FromSeconds(saved.PositionSeconds)
            : TimeSpan.Zero;
    }

    // Test helpers
    public void SetState(PlayerState state, string? errorReason = null)
    {
        State = state;
        ErrorReason = errorReason;
        StateChanged?.Invoke();
    }
}
