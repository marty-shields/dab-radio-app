using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using DabRadio.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SQLite;

namespace DabRadio.Core.Data;

/// <summary>
/// Reads and writes the <see cref="EpisodeDownloadRecord"/> rows, each call through the <see cref="DatabaseGate"/>
/// after the schema is initialised on first use. A failed operation — an unusable path, a corrupt row — logs one
/// 1506 line and behaves as "no data"; the failure is cached, so later calls fail the same way without retrying.
/// </summary>
internal sealed partial class EpisodeDownloadStore : IEpisodeDownloadStore
{
    private readonly SQLiteAsyncConnection connection;
    private readonly DatabaseGate gate;
    private readonly ILogger<EpisodeDownloadStore> logger;
    private readonly object initLock = new();
    private Task? initialization;

    public EpisodeDownloadStore(SQLiteAsyncConnection connection, DatabaseGate gate, ILogger<EpisodeDownloadStore> logger)
    {
        this.connection = connection;
        this.gate = gate;
        this.logger = logger;
    }

    /// <summary>Builds the store over a fresh connection to <paramref name="databasePath"/>; the connection is created
    /// here, once per process, so SQLite stays inside Data and the DI registration names no database type.</summary>
    internal static EpisodeDownloadStore Create(IServiceProvider services, string databasePath) =>
        new(new SQLiteAsyncConnection(databasePath),
            services.GetRequiredService<DatabaseGate>(),
            services.GetRequiredService<ILogger<EpisodeDownloadStore>>());

    /// <summary>Initialises the schema on the first use; the result is kept, a failure included.</summary>
    private Task EnsureReadyAsync()
    {
        lock (initLock)
        {
            return initialization ??= gate.RunAsync(() => new DatabaseInitializer(connection).InitializeAsync());
        }
    }

    public async Task<EpisodeDownloadRecord?> GetAsync(string id)
    {
        try
        {
            await EnsureReadyAsync();
            return await gate.RunAsync(async () => await connection.FindAsync<EpisodeDownloadRecord>(id));
        }
        catch (Exception ex)
        {
            Log.StoreFailed(logger, ex.Message);
            return null;
        }
    }

    public async Task<IReadOnlyList<EpisodeDownloadRecord>> AllAsync()
    {
        try
        {
            await EnsureReadyAsync();
            return await gate.RunAsync(async () => await connection.Table<EpisodeDownloadRecord>().ToListAsync());
        }
        catch (Exception ex)
        {
            Log.StoreFailed(logger, ex.Message);
            return [];
        }
    }

    public async Task SaveAsync(EpisodeDownloadRecord record)
    {
        try
        {
            await EnsureReadyAsync();
            await gate.RunAsync(async () => await connection.InsertOrReplaceAsync(record));
        }
        catch (Exception ex)
        {
            Log.StoreFailed(logger, ex.Message);
        }
    }

    public async Task RemoveAsync(string id)
    {
        try
        {
            await EnsureReadyAsync();
            await gate.RunAsync(async () => await connection.DeleteAsync<EpisodeDownloadRecord>(id));
        }
        catch (Exception ex)
        {
            Log.StoreFailed(logger, ex.Message);
        }
    }

    public async Task<string> ResolvePlaybackUrlAsync(PodcastEpisode episode)
    {
        var record = await GetAsync(episode.Id);
        if (record is null)
        {
            return episode.EnclosureUrl;
        }

        if (File.Exists(record.FilePath))
        {
            return record.FilePath;
        }

        await RemoveAsync(episode.Id);
        return episode.EnclosureUrl;
    }

    private static partial class Log
    {
        [LoggerMessage((int)CoreEvent.DownloadStoreFailed, LogLevel.Warning, "Episode download store failed: {Reason}")]
        public static partial void StoreFailed(ILogger logger, string reason);
    }
}
