using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.Core.Tests.Services;

[TestFixture]
public class LastPlayTargetCodecTests
{
    private static readonly Station Station = new("uuid-test", "Test FM", "https://stream.example/test.mp3", null, "MP3", 128, false);

    private static readonly PodcastEpisode Episode = new(
        "ep-1", "show-1", "The Daily Build", "Ep 1",
        new DateTimeOffset(2026, 1, 28, 9, 0, 0, TimeSpan.Zero), "48:00", "https://feeds.example/ep-1.mp3");

    [Test]
    public void A_station_round_trips()
    {
        var loaded = LastPlayTargetCodec.Load(LastPlayTargetCodec.Save(Station));

        Assert.Multiple(() =>
        {
            Assert.That(loaded?.Station, Is.EqualTo(Station));
            Assert.That(loaded?.Episode, Is.Null);
            Assert.That(loaded?.EpisodePlaybackUrl, Is.Null);
            Assert.That(loaded?.ArtworkUrl, Is.Null);
        });
    }

    [Test]
    public void An_episode_carries_its_resolved_playback_and_artwork_urls()
    {
        var loaded = LastPlayTargetCodec.Load(LastPlayTargetCodec.Save(Episode, "file:///downloads/ep-1.mp3", "https://feeds.example/art.jpg"));

        Assert.Multiple(() =>
        {
            Assert.That(loaded?.Episode, Is.EqualTo(Episode));
            Assert.That(loaded?.Station, Is.Null);
            Assert.That(loaded?.EpisodePlaybackUrl, Is.EqualTo("file:///downloads/ep-1.mp3"));
            Assert.That(loaded?.ArtworkUrl, Is.EqualTo("https://feeds.example/art.jpg"));
        });
    }

    [Test]
    public void An_old_envelope_missing_the_url_fields_falls_back_to_null()
    {
        // Envelopes saved before the Url/ArtworkUrl fields: resumption falls back to the episode's enclosure
        // and to the cached artwork instead of failing to restore.
        var saved = """{"Kind":"episode","Episode":{"Id":"ep-1","ShowId":"show-1","ShowName":"The Daily Build","Title":"Ep 1","PublishedUtc":"2026-01-28T09:00:00+00:00","Duration":"48:00","EnclosureUrl":"https://feeds.example/ep-1.mp3"}}""";

        var loaded = LastPlayTargetCodec.Load(saved);

        Assert.Multiple(() =>
        {
            Assert.That(loaded?.Episode, Is.EqualTo(Episode));
            Assert.That(loaded?.EpisodePlaybackUrl, Is.Null);
            Assert.That(loaded?.ArtworkUrl, Is.Null);
        });
    }

    [Test]
    public void An_unknown_kind_loads_nothing() =>
        Assert.That(LastPlayTargetCodec.Load("""{"Kind":"widget","Station":{"StationUuid":"uuid-test","Name":"Test FM","StreamUrl":"https://stream.example/test.mp3","Favicon":null,"Codec":"MP3","Bitrate":128,"Hls":false}}"""), Is.Null);

    [Test]
    public void Corrupt_text_loads_nothing() =>
        Assert.That(LastPlayTargetCodec.Load("{not json"), Is.Null);

    [Test]
    public void Empty_and_null_text_load_nothing() =>
        Assert.Multiple(() =>
        {
            Assert.That(LastPlayTargetCodec.Load(null), Is.Null);
            Assert.That(LastPlayTargetCodec.Load(string.Empty), Is.Null);
        });

    [Test]
    public void An_envelope_missing_the_member_its_kind_names_loads_nothing() =>
        Assert.That(LastPlayTargetCodec.Load("""{"Kind":"station"}"""), Is.Null);
}
