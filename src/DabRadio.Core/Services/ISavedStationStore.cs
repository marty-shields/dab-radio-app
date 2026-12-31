using DabRadio.Core.Domain;

namespace DabRadio.Core.Services;

/// <summary>Stations the listener saved as favourites, keyed by station uuid so they survive changes to station data.</summary>
public interface ISavedStationStore
{
    /// <summary>The saved stations, in the order they were saved.</summary>
    IReadOnlyList<Station> Saved { get; }

    /// <summary>Saves a station; saving one already saved replaces its entry, so one uuid keeps one entry.</summary>
    void Save(Station station);

    /// <summary>Removes a station; removing one that is not saved does nothing.</summary>
    void Remove(Station station);
}
