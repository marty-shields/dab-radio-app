using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using DabRadio.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SQLite;

namespace DabRadio.Core.Data;

/// <summary>Reads and writes the <see cref="EpisodeDownloadRecord"/> rows; a failed operation logs one 1506 line.</summary>
internal sealed partial class EpisodeDownloadStore : StoreBase, IEpisodeDownloadStore
{
    private readonly ILogger<EpisodeDownloadStore> logger;

    public EpisodeDownloadStore(SQLiteAsyncConnection connection, DatabaseGate gate, ILogger<EpisodeDownloadStore> logger)
        : base(connection, gate)
    {
        this.logger = logger;
    }

    /// <summary>Builds the store over a fresh connection to <paramref name="databasePath"/>; the connection is created
    /// here, once per process, so SQLite stays inside Data and the DI registration names no database type.</summary>
    internal static EpisodeDownloadStore Create(IServiceProvider services, string databasePath) =>
        new(new SQLiteAsyncConnection(databasePath),
            services.GetRequiredService<DatabaseGate>(),
            services.GetRequiredService<ILogger<EpisodeDownloadStore>>());

    protected override void LogStoreFailed(Exception error) => Log.StoreFailed(logger, error.Message);

    public Task<EpisodeDownloadRecord?> GetAsync(string id) =>
        RunSafelyAsync<EpisodeDownloadRecord?>(async () => await Connection.FindAsync<EpisodeDownloadRecord>(id), null);

    public Task<IReadOnlyList<EpisodeDownloadRecord>> AllAsync() =>
        RunSafelyAsync<IReadOnlyList<EpisodeDownloadRecord>>(async () => await Connection.Table<EpisodeDownloadRecord>().ToListAsync(), []);

    public Task SaveAsync(EpisodeDownloadRecord record) =>
        RunSafelyAsync(() => Connection.InsertOrReplaceAsync(record));

    public Task RemoveAsync(string id) =>
        RunSafelyAsync(() => Connection.DeleteAsync<EpisodeDownloadRecord>(id));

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
