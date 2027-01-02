using DabRadio.Core.Data;
using DabRadio.Core.Domain;

namespace DabRadio.Core.Tests.Domain;

/// <summary>The resume rule every playback entry point shares — the saved position when the row is unwatched with
/// one, zero otherwise — and the shared past-its-end line the episode list and the tracker's tick both judge by.</summary>
public class EpisodeProgressTests
{
    private static EpisodeProgressRecord Row(double positionSeconds, double durationSeconds, bool watched = false) =>
        new() { PositionSeconds = positionSeconds, DurationSeconds = durationSeconds, Watched = watched };

    [Test]
    public void Resume_takes_the_saved_position_of_an_unwatched_row()
    {
        Assert.That(EpisodeProgress.RecordResumePosition(Row(1200, 2880)), Is.EqualTo(TimeSpan.FromSeconds(1200)));
    }

    [Test]
    public void Resume_is_zero_for_a_watched_row()
    {
        Assert.That(EpisodeProgress.RecordResumePosition(Row(1200, 2880, watched: true)), Is.EqualTo(TimeSpan.Zero));
    }

    [Test]
    public void Resume_is_zero_for_a_missing_row()
    {
        Assert.That(EpisodeProgress.RecordResumePosition(null), Is.EqualTo(TimeSpan.Zero));
    }

    [Test]
    public void Resume_is_zero_for_a_row_without_a_position()
    {
        Assert.That(EpisodeProgress.RecordResumePosition(Row(0, 2880)), Is.EqualTo(TimeSpan.Zero));
    }

    [Test]
    public void Past_end_starts_at_the_completion_line()
    {
        // A 48 min episode's line is 2880 − max(60, 144) = 2736 s; the tracker marks watched from there on.
        Assert.That(EpisodeProgress.IsPastEnd(Row(2736, 2880)), Is.True);
    }

    [Test]
    public void Past_end_is_false_just_before_the_completion_line()
    {
        Assert.That(EpisodeProgress.IsPastEnd(Row(2735, 2880)), Is.False);
    }

    [Test]
    public void Past_end_is_false_without_a_duration()
    {
        Assert.That(EpisodeProgress.IsPastEnd(Row(1200, 0)), Is.False);
    }

    [Test]
    public void Past_end_is_false_for_a_watched_row()
    {
        Assert.That(EpisodeProgress.IsPastEnd(Row(3000, 2880, watched: true)), Is.False);
    }
}
