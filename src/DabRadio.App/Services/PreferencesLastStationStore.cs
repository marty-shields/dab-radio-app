using System.Text.Json;
using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.App.Services;

/// <summary>Keeps the last tuned station in MAUI preferences, so a cold start can restore it paused.</summary>
public sealed class PreferencesLastStationStore : ILastStationStore
{
    private const string Key = "last-station";

    /// <summary>The saved station, or null when none is saved or the saved text can't be read.</summary>
    public Station? LastStation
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
                return JsonSerializer.Deserialize<Station>(saved);
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }

    public void Save(Station station) => Preferences.Set(Key, JsonSerializer.Serialize(station));
}
