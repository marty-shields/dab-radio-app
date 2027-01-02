using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using DabRadio.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SQLite;

namespace DabRadio.Core.Data;

/// <summary>Reads and writes the <see cref="EpisodeProgressRecord"/> rows; a failed operation logs a 1403 line —
/// one per failed batch in the batch write.</summary>
internal sealed partial class EpisodeProgressStore : StoreBase, IEpisodeProgressStore
{
    private const int BatchSize = 500;

    private readonly TimeProvider clock;
    private readonly ILogger<EpisodeProgressStore> logger;

    public EpisodeProgressStore(SQLiteAsyncConnection connection, DatabaseGate gate, TimeProvider clock, ILogger<EpisodeProgressStore> logger)
        : base(connection, gate)
    {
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

    protected override void LogStoreFailed(Exception error) => Log.StoreFailed(logger, error.Message);

    public Task SaveProgressAsync(PodcastEpisode episode, TimeSpan position, TimeSpan duration) =>
        RunSafelyAsync(() => Connection.InsertOrReplaceAsync(
            EpisodeProgressRecord.From(episode, position.TotalSeconds, duration.TotalSeconds, clock.GetUtcNow())));

    public Task<EpisodeProgressRecord?> GetAsync(string id) =>
        RunSafelyAsync<EpisodeProgressRecord?>(async () => await Connection.FindAsync<EpisodeProgressRecord>(id), null);

    public Task MarkWatchedAsync(PodcastEpisode episode) =>
        // Replace overwrites any saved position with the watched row's zero.
        RunSafelyAsync(() => Connection.InsertOrReplaceAsync(
            EpisodeProgressRecord.From(episode, 0, 0, clock.GetUtcNow(), watched: true)));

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
            await MarkBatchAsync(episodes, start);
        }
    }

    public Task UnmarkWatchedAsync(PodcastEpisode episode) =>
        RunSafelyAsync(() => Connection.DeleteAsync<EpisodeProgressRecord>(episode.Id));

    public Task<PodcastEpisode?> LastInProgressAsync() =>
        RunSafelyAsync<PodcastEpisode?>(async () =>
        {
            var record = await Connection.Table<EpisodeProgressRecord>()
                .Where(r => !r.Watched && r.PositionSeconds > 0)
                .OrderByDescending(r => r.UpdatedUtc)
                .FirstOrDefaultAsync();
            return record?.ToEpisode();
        }, null);

    public Task<IReadOnlyList<EpisodeProgressRecord>> AllAsync() =>
        RunSafelyAsync<IReadOnlyList<EpisodeProgressRecord>>(async () => await Connection.Table<EpisodeProgressRecord>().ToListAsync(), []);

    /// <summary>Writes one batch of watched rows in a single transaction; one failed batch logs its line, and the
    /// batches after it still run.</summary>
    private async Task MarkBatchAsync(IReadOnlyList<PodcastEpisode> episodes, int start)
    {
        try
        {
            var rows = episodes.Skip(start).Take(BatchSize)
                .Select(episode => EpisodeProgressRecord.From(episode, 0, 0, clock.GetUtcNow(), watched: true))
                .ToList();
            await Gate.RunAsync(() => Connection.RunInTransactionAsync(db =>
            {
                foreach (var row in rows)
                {
                    db.InsertOrReplace(row);
                }
            }));
        }
        catch (Exception ex)
        {
            Log.StoreFailed(logger, ex.Message);
        }
    }

    private static partial class Log
    {
        [LoggerMessage((int)CoreEvent.EpisodeProgressStoreFailed, LogLevel.Warning, "Episode progress store failed: {Reason}")]
        public static partial void StoreFailed(ILogger logger, string reason);
    }
}
