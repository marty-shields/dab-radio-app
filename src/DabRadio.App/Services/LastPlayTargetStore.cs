using System.Text.Json;
using DabRadio.Core.Domain;

namespace DabRadio.App.Services;

/// <summary>The last thing played — a station or an episode — for the session to restore after the process died.</summary>
/// <param name="Station">The last play target was a station; null when it was an episode.</param>
/// <param name="Episode">The last play target was an episode; null when it was a station.</param>
/// <param name="EpisodePlaybackUrl">The episode's playback url resolved at play time — its downloaded file when
/// one existed, else the enclosure — or null (an old envelope, or a play whose resolution had not finished);
/// a null falls back to the episode's enclosure url on restore.</param>
public sealed record LastPlayTarget(Station? Station, PodcastEpisode? Episode, string? EpisodePlaybackUrl);

/// <summary>
/// Keeps the last play target in MAUI preferences, so a session recreated after process death can restore it
/// paused. The podcast tab's cold start reads <c>IEpisodeProgressStore</c> instead; this store is only the
/// session's resumption source.
/// </summary>
public sealed class LastPlayTargetStore
{
    private const string Key = "last-play-target";

    /// <summary>The saved target, or null when none is saved or the saved text can't be read.</summary>
    public LastPlayTarget? Load()
    {
        var saved = Preferences.Get(Key, string.Empty);
        if (string.IsNullOrEmpty(saved))
        {
            return null;
        }

        try
        {
            var envelope = JsonSerializer.Deserialize<Envelope>(saved);
            return envelope?.Kind switch
            {
                "station" => envelope.Station is { } station ? new LastPlayTarget(station, null, null) : null,
                "episode" => envelope.Episode is { } episode ? new LastPlayTarget(null, episode, envelope.Url) : null,
                _ => null,
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void Save(Station station) => Preferences.Set(Key, JsonSerializer.Serialize(new Envelope { Kind = KindStation, Station = station }));

    public void Save(PodcastEpisode episode, string? playbackUrl) => Preferences.Set(Key, JsonSerializer.Serialize(new Envelope { Kind = KindEpisode, Episode = episode, Url = playbackUrl }));

    private const string KindStation = "station";
    private const string KindEpisode = "episode";

    private sealed class Envelope
    {
        public string Kind { get; set; } = string.Empty;

        public Station? Station { get; set; }

        public PodcastEpisode? Episode { get; set; }

        /// <summary>The episode's resolved playback url (the downloaded file when one exists); absent on
        /// station envelopes and on envelopes saved before this field, which fall back to the enclosure.</summary>
        public string? Url { get; set; }
    }
}
