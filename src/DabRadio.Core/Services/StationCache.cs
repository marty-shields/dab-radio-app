using System.Text.Json;
using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using Microsoft.Extensions.Logging;

namespace DabRadio.Core.Services;

/// <summary>Keeps the station list on disk for a day: served from the cache inside the TTL, re-fetched after it, and a failed fetch falls back to the stale list. The last deserialized file is kept in a field, so a second load inside the TTL never touches the disk.</summary>
public sealed partial class StationCache : IStationCache
{
    /// <summary>How long a fetched list is served without being re-fetched.</summary>
    public static readonly TimeSpan Ttl = TimeSpan.FromHours(24);

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    private readonly string path;
    private readonly IRadioBrowserClient client;
    private readonly TimeProvider clock;
    private readonly ILogger<StationCache> logger;

    /// <summary>The last file read or stored, kept so a load inside the TTL needs no disk read; null before the first one.</summary>
    private CacheFile? memo;

    public StationCache(string path, IRadioBrowserClient client, TimeProvider clock, ILogger<StationCache> logger)
    {
        this.path = path;
        this.client = client;
        this.clock = clock;
        this.logger = logger;
    }

    public async Task<ReadResult<IReadOnlyList<Station>>> LoadAsync(CancellationToken cancellationToken = default)
    {
        var cached = memo is { } fresh && IsFresh(fresh) ? fresh : await ReadAsync();
        if (cached is not null && IsFresh(cached))
        {
            Log.CacheServed(logger, (int)(clock.GetUtcNow() - cached.FetchedAt).TotalHours);
            return new ReadResult<IReadOnlyList<Station>>(cached.Stations);
        }

        return await FetchAsync(cached, cancellationToken);
    }

    public async Task<ReadResult<IReadOnlyList<Station>>> RefreshAsync(CancellationToken cancellationToken = default) =>
        await FetchAsync(await ReadAsync(), cancellationToken);

    private bool IsFresh(CacheFile file) => clock.GetUtcNow() - file.FetchedAt < Ttl;

    private async Task<ReadResult<IReadOnlyList<Station>>> FetchAsync(CacheFile? cached, CancellationToken cancellationToken)
    {
        Log.FetchStarted(logger);
        var result = await client.SearchAsync(cancellationToken);
        if (result is not IReadOnlyList<Station> stations)
        {
            Log.FetchFailed(logger);
            return cached is null ? new ReadFailed() : new ReadResult<IReadOnlyList<Station>>(cached.Stations);
        }

        await StoreAsync(stations);
        Log.FetchDone(logger, stations.Count);
        return new ReadResult<IReadOnlyList<Station>>(stations);
    }

    private async Task<CacheFile?> ReadAsync()
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            var file = JsonSerializer.Deserialize<CacheFile>(await File.ReadAllTextAsync(path), Json);
            memo = file;
            return file;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            Log.CacheFailed(logger, e.Message);
            return null;
        }
    }

    private async Task StoreAsync(IReadOnlyList<Station> stations)
    {
        try
        {
            var file = new CacheFile(clock.GetUtcNow(), stations);
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(file, Json));
            memo = file;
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
