using DabRadio.Core.Domain;

namespace DabRadio.Core.Tests.Domain;

/// <summary>The card and row texts: the published date as "d MMM yyyy" and the duration as "48 min", each omitted when the feed lacks it.</summary>
public class PodcastEpisodeTests
{
    private static PodcastEpisode Episode(string? duration) =>
        new("ep-1", "show-1", "The Daily Build", "Ep 118", new DateTimeOffset(2026, 1, 28, 9, 0, 0, TimeSpan.Zero), duration, "https://media.example/ep-1.mp3");

    [Test]
    public void PublishedText_is_d_MMM_yyyy()
    {
        Assert.That(Episode(null).PublishedText, Is.EqualTo("28 Jan 2026"));
    }

    [Test]
    public void PublishedText_is_null_without_a_date()
    {
        var episode = Episode(null) with { PublishedUtc = null };

        Assert.That(episode.PublishedText, Is.Null);
    }

    [TestCase("48:00", "48 min")]
    [TestCase("00:48:00", "48 min")]
    [TestCase("2880", "48 min")]
    [TestCase("90", "1 min")]
    [TestCase("48", null, TestName = "Under a minute shows no duration")]
    [TestCase("0:48", null)]
    [TestCase("", null)]
    [TestCase(null, null)]
    [TestCase("about an hour", null, TestName = "Unparseable durations show no duration")]
    [TestCase("1:2:3:4", null, TestName = "More than three parts show no duration")]
    public void DurationText_is_minutes_or_null(string? duration, string? expected)
    {
        Assert.That(Episode(duration).DurationText, Is.EqualTo(expected));
    }
}
