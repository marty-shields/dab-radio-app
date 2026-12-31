namespace DabRadio.Core.Domain;

/// <summary>When a played position counts as the episode finished: at or past duration − max(60 s, 5% of the duration).</summary>
public static class EpisodeProgress
{
    /// <summary>True when <paramref name="positionSeconds"/> is at or past the completion line of
    /// <paramref name="durationSeconds"/> (the line is complete); false when the duration is unknown (≤ 0).</summary>
    public static bool IsComplete(double positionSeconds, double durationSeconds) =>
        durationSeconds > 0 && positionSeconds >= durationSeconds - Math.Max(60, durationSeconds * 5 / 100);
}
