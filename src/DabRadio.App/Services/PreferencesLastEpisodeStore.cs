using System.Text.Json;
using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.App.Services;

/// <summary>Keeps the last played episode in MAUI preferences, so a cold start can restore it paused.</summary>
public sealed class PreferencesLastEpisodeStore : ILastEpisodeStore
{
    private const string Key = "last-episode";

    /// <summary>The saved episode, or null when none is saved or the saved text can't be read.</summary>
    public PodcastEpisode? LastEpisode
    {
        get
        {
            var saved = Preferences.Get(Key, string.Empty);
            if (string.IsNullOrEmpty(saved))
            {
                return null;
            }

            try
            {
                return JsonSerializer.Deserialize<PodcastEpisode>(saved);
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }

    public void Save(PodcastEpisode episode) => Preferences.Set(Key, JsonSerializer.Serialize(episode));
}
