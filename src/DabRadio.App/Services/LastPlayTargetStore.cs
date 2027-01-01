using System.Text.Json;
using DabRadio.Core.Domain;

namespace DabRadio.App.Services;

/// <summary>The last thing played — a station or an episode — for the session to restore after the process died.</summary>
/// <param name="Station">The last play target was a station; null when it was an episode.</param>
/// <param name="Episode">The last play target was an episode; null when it was a station.</param>
public sealed record LastPlayTarget(Station? Station, PodcastEpisode? Episode);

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
                "station" => envelope.Station is { } station ? new LastPlayTarget(station, null) : null,
                "episode" => envelope.Episode is { } episode ? new LastPlayTarget(null, episode) : null,
                _ => null,
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void Save(Station station) => Preferences.Set(Key, JsonSerializer.Serialize(new Envelope { Kind = KindStation, Station = station }));

    public void Save(PodcastEpisode episode) => Preferences.Set(Key, JsonSerializer.Serialize(new Envelope { Kind = KindEpisode, Episode = episode }));

    private const string KindStation = "station";
    private const string KindEpisode = "episode";

    private sealed class Envelope
    {
        public string Kind { get; set; } = string.Empty;

        public Station? Station { get; set; }

        public PodcastEpisode? Episode { get; set; }
    }
}
