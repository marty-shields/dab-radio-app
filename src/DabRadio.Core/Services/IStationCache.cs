using DabRadio.Core.Domain;

namespace DabRadio.Core.Services;

/// <summary>The station list, cached on disk for a day so the app opens fast and works offline.</summary>
public interface IStationCache
{
    /// <summary>The cached list while it is inside its TTL, a fresh one otherwise; a failed fetch falls back to the stale list.</summary>
    Task<ReadResult<IReadOnlyList<Station>>> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>Forces a re-fetch, for pull to refresh; a failed fetch falls back to the cached list, or fails when there is none.</summary>
    Task<ReadResult<IReadOnlyList<Station>>> RefreshAsync(CancellationToken cancellationToken = default);
}
