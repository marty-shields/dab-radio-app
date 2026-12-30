using System.Text.Json;
using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using Microsoft.Extensions.Logging;

namespace DabRadio.Core.Services;

/// <summary>Keeps the station list on disk for a day: served from the cache inside the TTL, re-fetched after it, and a failed fetch falls back to the stale list.</summary>
public sealed partial class StationCache : IStationCache
{
    /// <summary>How long a fetched list is served without being re-fetched.</summary>
    public static readonly TimeSpan Ttl = TimeSpan.FromHours(24);

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    private readonly string path;
    private readonly IRadioBrowserClient client;
    private readonly TimeProvider clock;
    private readonly ILogger<StationCache> logger;

    public StationCache(string path, IRadioBrowserClient client, TimeProvider clock, ILogger<StationCache> logger)
    {
        this.path = path;
        this.client = client;
        this.clock = clock;
        this.logger = logger;
    }

    public async Task<ReadResult<IReadOnlyList<Station>>> LoadAsync(CancellationToken cancellationToken = default)
    {
        var cached = Read();
        if (cached is not null && clock.GetUtcNow() - cached.FetchedAt < Ttl)
        {
            Log.CacheServed(logger, (int)(clock.GetUtcNow() - cached.FetchedAt).TotalHours);
            return new ReadResult<IReadOnlyList<Station>>(cached.Stations);
        }

        return await FetchAsync(cached, cancellationToken);
    }

    public async Task<ReadResult<IReadOnlyList<Station>>> RefreshAsync(CancellationToken cancellationToken = default) =>
        await FetchAsync(Read(), cancellationToken);

    private async Task<ReadResult<IReadOnlyList<Station>>> FetchAsync(CacheFile? cached, CancellationToken cancellationToken)
    {
        Log.FetchStarted(logger);
        var result = await client.SearchAsync(cancellationToken);
        if (result is not IReadOnlyList<Station> stations)
        {
            Log.FetchFailed(logger);
            return cached is null ? new ReadFailed() : new ReadResult<IReadOnlyList<Station>>(cached.Stations);
        }

        Store(stations);
        Log.FetchDone(logger, stations.Count);
        return new ReadResult<IReadOnlyList<Station>>(stations);
    }

    private CacheFile? Read()
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<CacheFile>(File.ReadAllText(path), Json) : null;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            Log.CacheFailed(logger, e.Message);
            return null;
        }
    }

    private void Store(IReadOnlyList<Station> stations)
    {
        try
        {
            File.WriteAllText(path, JsonSerializer.Serialize(new CacheFile(clock.GetUtcNow(), stations), Json));
            Log.CacheStored(logger);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.CacheFailed(logger, e.Message);
        }
    }

    private sealed record CacheFile(DateTimeOffset FetchedAt, IReadOnlyList<Station> Stations);

    private static partial class Log
    {
        [LoggerMessage((int)CoreEvent.StationsFetchStarted, LogLevel.Information, "Station list fetch started")]
        public static partial void FetchStarted(ILogger logger);

        [LoggerMessage((int)CoreEvent.StationsFetched, LogLevel.Information, "Station list fetched with {Count} stations")]
        public static partial void FetchDone(ILogger logger, int count);

        [LoggerMessage((int)CoreEvent.StationsFetchFailed, LogLevel.Warning, "Station list fetch failed")]
        public static partial void FetchFailed(ILogger logger);

        [LoggerMessage((int)CoreEvent.CacheServed, LogLevel.Debug, "Station list served from cache, {Hours} h old")]
        public static partial void CacheServed(ILogger logger, int hours);

        [LoggerMessage((int)CoreEvent.CacheStored, LogLevel.Debug, "Station list stored in the cache")]
        public static partial void CacheStored(ILogger logger);

        [LoggerMessage((int)CoreEvent.CacheFailed, LogLevel.Warning, "Station cache read or write failed: {Reason}")]
        public static partial void CacheFailed(ILogger logger, string reason);
    }
}
