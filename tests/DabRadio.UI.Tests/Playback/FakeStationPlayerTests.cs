using DabRadio.Core.Domain;
using DabRadio.Core.Services;
using DabRadio.UI.Playback;
using DabRadio.UI.Stories.Samples;

namespace DabRadio.UI.Tests.Playback;

/// <summary>
/// The one-stream contract the pages and the real player hold: starting one kind of media clears the other's
/// current, so the radio and the podcast never hold the player at once. The real <c>Media3StationPlayer</c>
/// enforces this on the single ExoPlayer it owns; the fake mirrors it so the page tests can rely on it.
/// </summary>
public class FakeStationPlayerTests
{
    private static readonly Station Station = SampleData.Stations[0];
    private static readonly PodcastEpisode Episode = SampleData.PodcastEpisodes[0];

    [Test]
    public void Play_Episode_StopsTheStation()
    {
        var player = new FakeStationPlayer();
        player.Play(Station);

        player.Play(Episode);

        Assert.Multiple(() =>
        {
            Assert.That(player.Current, Is.Null);
            Assert.That(player.CurrentEpisode, Is.EqualTo(Episode));
        });
    }

    [Test]
    public void Play_Station_StopsTheEpisode()
    {
        var player = new FakeStationPlayer();
        player.Play(Episode);

        player.Play(Station);

        Assert.Multiple(() =>
        {
            Assert.That(player.CurrentEpisode, Is.Null);
            Assert.That(player.Current, Is.EqualTo(Station));
        });
    }

    [Test]
    public void Show_Episode_StopsTheStation()
    {
        var player = new FakeStationPlayer();
        player.Play(Station);

        player.Show(Episode);

        Assert.Multiple(() =>
        {
            Assert.That(player.Current, Is.Null);
            Assert.That(player.CurrentEpisode, Is.EqualTo(Episode));
            Assert.That(player.State, Is.EqualTo(PlayerState.Stopped), "Showing pauses; it never autoplays.");
        });
    }

    [Test]
    public void Show_Station_StopsTheEpisode()
    {
        var player = new FakeStationPlayer();
        player.Play(Episode);

        player.Show(Station);

        Assert.Multiple(() =>
        {
            Assert.That(player.CurrentEpisode, Is.Null);
            Assert.That(player.Current, Is.EqualTo(Station));
            Assert.That(player.State, Is.EqualTo(PlayerState.Stopped));
        });
    }

    [Test]
    public void Seek_moves_position()
    {
        var player = new FakeStationPlayer();

        player.Seek(TimeSpan.FromMinutes(5));

        Assert.That(player.Position, Is.EqualTo(TimeSpan.FromMinutes(5)));
    }

    [Test]
    public void Duration_null_before_load()
    {
        var player = new FakeStationPlayer();

        Assert.Multiple(() =>
        {
            Assert.That(player.Position, Is.EqualTo(TimeSpan.Zero));
            Assert.That(player.Duration, Is.Null, "the fake reports no duration until a test sets what the player would report");
        });
    }
}
