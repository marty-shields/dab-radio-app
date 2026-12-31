using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.UI.Stories.Samples;

/// <summary>An in-memory saved-station store that starts empty; the stories pass their own values as parameters.</summary>
public sealed class SampleSavedStationStore : ISavedStationStore
{
    private readonly List<Station> saved = [];

    public Task<IReadOnlyList<Station>> GetSavedAsync() => Task.FromResult<IReadOnlyList<Station>>(saved);

    public Task SaveAsync(Station station)
    {
        var index = saved.FindIndex(s => s.StationUuid == station.StationUuid);
        if (index >= 0)
        {
            saved[index] = station;
        }
        else
        {
            saved.Add(station);
        }
        return Task.CompletedTask;
    }

    public Task RemoveAsync(Station station)
    {
        saved.RemoveAll(s => s.StationUuid == station.StationUuid);
        return Task.CompletedTask;
    }
}
