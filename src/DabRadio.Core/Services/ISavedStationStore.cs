using DabRadio.Core.Domain;

namespace DabRadio.Core.Services;

/// <summary>Stations the listener saved as favourites, keyed by station uuid so they survive changes to station data.</summary>
public interface ISavedStationStore
{
    /// <summary>Saves a station; saving one already saved replaces its entry, so one uuid keeps one entry.</summary>
    Task SaveAsync(Station station);

    /// <summary>Removes a station; removing one that is not saved does nothing.</summary>
    Task RemoveAsync(Station station);

    /// <summary>The saved stations; order is unspecified.</summary>
    Task<IReadOnlyList<Station>> GetSavedAsync();
}
