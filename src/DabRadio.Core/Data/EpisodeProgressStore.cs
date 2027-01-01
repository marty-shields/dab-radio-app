using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using DabRadio.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SQLite;

namespace DabRadio.Core.Data;

/// <summary>
/// Reads and writes the <see cref="EpisodeProgressRecord"/> rows, each call through the <see cref="DatabaseGate"/>
/// after the schema is initialised on first use. A failed operation — an unusable path, a corrupt row — logs one
/// 1403 line and behaves as "no data"; the failure is cached, so later calls fail the same way without retrying.
/// </summary>
internal sealed partial class EpisodeProgressStore : IEpisodeProgressStore
{
    private const int BatchSize = 500;

    private readonly SQLiteAsyncConnection connection;
    private readonly DatabaseGate gate;
    private readonly TimeProvider clock;
    private readonly ILogger<EpisodeProgressStore> logger;
    private readonly object initLock = new();
    private Task? initialization;

    public EpisodeProgressStore(SQLiteAsyncConnection connection, DatabaseGate gate, TimeProvider clock, ILogger<EpisodeProgressStore> logger)
    {
        this.connection = connection;
        this.gate = gate;
        this.clock = clock;
        this.logger = logger;
    }

    /// <summary>Builds the store over a fresh connection to <paramref name="databasePath"/>; the connection is created
    /// here, once per process, so SQLite stays inside Data and the DI registration names no database type.</summary>
    internal static EpisodeProgressStore Create(IServiceProvider services, string databasePath) =>
        new(new SQLiteAsyncConnection(databasePath),
            services.GetRequiredService<DatabaseGate>(),
            services.GetRequiredService<TimeProvider>(),
            services.GetRequiredService<ILogger<EpisodeProgressStore>>());

    /// <summary>Initialises the schema on the first use; the result is kept, a failure included.</summary>
    private Task EnsureReadyAsync()
    {
        lock (initLock)
        {
            return initialization ??= gate.RunAsync(() => new DatabaseInitializer(connection).InitializeAsync());
        }
    }

    public async Task SaveProgressAsync(PodcastEpisode episode, TimeSpan position, TimeSpan duration)
    {
        try
        {
            await EnsureReadyAsync();
            await gate.RunAsync(async () =>
                await connection.InsertOrReplaceAsync(
                    EpisodeProgressRecord.From(episode, position.TotalSeconds, duration.TotalSeconds, clock.GetUtcNow())));
        }
        catch (Exception ex)
        {
            Log.StoreFailed(logger, ex.Message);
        }
    }

    public async Task<EpisodeProgressRecord?> GetAsync(string id)
    {
        try
        {
            await EnsureReadyAsync();
            return await gate.RunAsync(async () => await connection.FindAsync<EpisodeProgressRecord>(id));
        }
        catch (Exception ex)
        {
            Log.StoreFailed(logger, ex.Message);
            return null;
        }
    }

    public async Task MarkWatchedAsync(PodcastEpisode episode)
    {
        try
        {
            await EnsureReadyAsync();
            // Replace overwrites any saved position with the watched row's zero.
            await gate.RunAsync(async () =>
                await connection.InsertOrReplaceAsync(
                    EpisodeProgressRecord.From(episode, 0, 0, clock.GetUtcNow(), watched: true)));
        }
        catch (Exception ex)
        {
            Log.StoreFailed(logger, ex.Message);
        }
    }

    public async Task MarkWatchedBatchAsync(IReadOnlyList<PodcastEpisode> episodes)
    {
        if (episodes.Count == 0)
        {
            return;
        }

        try
        {
            await EnsureReadyAsync();
        }
        catch (Exception ex)
        {
            Log.StoreFailed(logger, ex.Message);
            return;
        }

        for (var start = 0; start < episodes.Count; start += BatchSize)
        {
            try
            {
                var rows = episodes.Skip(start).Take(BatchSize)
                    .Select(episode => EpisodeProgressRecord.From(episode, 0, 0, clock.GetUtcNow(), watched: true))
                    .ToList();
                await gate.RunAsync(() => connection.RunInTransactionAsync(db =>
                {
                    foreach (var row in rows)
                    {
                        db.InsertOrReplace(row);
                    }
                }));
            }
            catch (Exception ex)
            {
                // One failed batch logs its line; the batches after it still run.
                Log.StoreFailed(logger, ex.Message);
            }
        }
    }

    public async Task UnmarkWatchedAsync(PodcastEpisode episode)
    {
        try
        {
            await EnsureReadyAsync();
            await gate.RunAsync(async () => await connection.DeleteAsync<EpisodeProgressRecord>(episode.Id));
        }
        catch (Exception ex)
        {
            Log.StoreFailed(logger, ex.Message);
        }
    }

    public async Task<PodcastEpisode?> LastInProgressAsync()
    {
        try
        {
            await EnsureReadyAsync();
            var record = await gate.RunAsync(async () => await connection.Table<EpisodeProgressRecord>()
                .Where(r => !r.Watched && r.PositionSeconds > 0)
                .OrderByDescending(r => r.UpdatedUtc)
                .FirstOrDefaultAsync());
            return record?.ToEpisode();
        }
        catch (Exception ex)
        {
            Log.StoreFailed(logger, ex.Message);
            return null;
        }
    }

    public async Task<IReadOnlyList<EpisodeProgressRecord>> AllAsync()
    {
        try
        {
            await EnsureReadyAsync();
            return await gate.RunAsync(async () => await connection.Table<EpisodeProgressRecord>().ToListAsync());
        }
        catch (Exception ex)
        {
            Log.StoreFailed(logger, ex.Message);
            return [];
        }
    }

    private static partial class Log
    {
        [LoggerMessage((int)CoreEvent.EpisodeProgressStoreFailed, LogLevel.Warning, "Episode progress store failed: {Reason}")]
        public static partial void StoreFailed(ILogger logger, string reason);
    }
}
