using DabRadio.Core.Data;

namespace DabRadio.Core.Domain;

/// <summary>When a played position counts as the episode finished: at or past duration − max(60 s, 5% of the duration).</summary>
public static class EpisodeProgress
{
    /// <summary>True when <paramref name="positionSeconds"/> is at or past the completion line of
    /// <paramref name="durationSeconds"/> (the line is complete); false when the duration is unknown (≤ 0).</summary>
    public static bool IsComplete(double positionSeconds, double durationSeconds) =>
        durationSeconds > 0 && positionSeconds >= durationSeconds - Math.Max(60, durationSeconds * 5 / 100);

    /// <summary>Where an episode resumes from a saved row: the row's position when the row is unwatched with one,
    /// zero otherwise — a watched or missing row starts at the beginning.</summary>
    public static TimeSpan RecordResumePosition(EpisodeProgressRecord? saved) =>
        saved is { Watched: false, PositionSeconds: > 0 }
            ? TimeSpan.FromSeconds(saved.PositionSeconds)
            : TimeSpan.Zero;

    /// <summary>True when a saved row sits past the episode's end — the same completion line <see cref="IsComplete"/>
    /// draws, so the list's past-its-end tap and the tracker's tick judge a finished episode identically.</summary>
    public static bool IsPastEnd(EpisodeProgressRecord? saved) =>
        saved is { Watched: false, PositionSeconds: > 0 } row && IsComplete(row.PositionSeconds, row.DurationSeconds);
}
