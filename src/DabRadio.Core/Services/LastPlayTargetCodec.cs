using System.Text.Json;
using DabRadio.Core.Domain;

namespace DabRadio.Core.Services;

/// <summary>The last thing played — a station or an episode — for the session to restore after the process died.</summary>
/// <param name="Station">The last play target was a station; null when it was an episode.</param>
/// <param name="Episode">The last play target was an episode; null when it was a station.</param>
/// <param name="EpisodePlaybackUrl">The episode's playback url resolved at play time — its downloaded file when
/// one existed, else the enclosure — or null (an old envelope, or a play whose resolution had not finished);
/// a null falls back to the episode's enclosure url on restore.</param>
/// <param name="ArtworkUrl">The episode's show artwork url resolved at play time, or null (a station target, an
/// old envelope, or a play whose artwork had not been resolved); resumption presents the cached artwork for it
/// when there is one.</param>
public sealed record LastPlayTarget(Station? Station, PodcastEpisode? Episode, string? EpisodePlaybackUrl, string? ArtworkUrl);

/// <summary>
/// The serialise/deserialise half of the last-play-target store: the envelope text <c>LastPlayTargetStore</c>
/// keeps in preferences, read back with the backward compatibility an old envelope needs. The store keeps the
/// preferences I/O.
/// </summary>
public static class LastPlayTargetCodec
{
    private const string KindStation = "station";
    private const string KindEpisode = "episode";

    /// <summary>The saved target, or null when the text is empty, corrupt, of an unknown kind, or missing the
    /// member its kind names.</summary>
    public static LastPlayTarget? Load(string? saved)
    {
        if (string.IsNullOrEmpty(saved))
        {
            return null;
        }

        try
        {
            var envelope = JsonSerializer.Deserialize<Envelope>(saved);
            return envelope?.Kind switch
            {
                KindStation => envelope.Station is { } station ? new LastPlayTarget(station, null, null, null) : null,
                KindEpisode => envelope.Episode is { } episode ? new LastPlayTarget(null, episode, envelope.Url, envelope.ArtworkUrl) : null,
                _ => null,
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string Save(Station station) => JsonSerializer.Serialize(new Envelope { Kind = KindStation, Station = station });

    public static string Save(PodcastEpisode episode, string? playbackUrl, string? artworkUrl) => JsonSerializer.Serialize(new Envelope { Kind = KindEpisode, Episode = episode, Url = playbackUrl, ArtworkUrl = artworkUrl });

    private sealed class Envelope
    {
        public string Kind { get; set; } = string.Empty;

        public Station? Station { get; set; }

        public PodcastEpisode? Episode { get; set; }

        /// <summary>The episode's resolved playback url (the downloaded file when one exists); absent on
        /// station envelopes and on envelopes saved before this field, which fall back to the enclosure.</summary>
        public string? Url { get; set; }

        /// <summary>The episode's resolved show artwork url; absent on station envelopes and on envelopes saved
        /// before this field, which present no explicit artwork.</summary>
        public string? ArtworkUrl { get; set; }
    }
}
