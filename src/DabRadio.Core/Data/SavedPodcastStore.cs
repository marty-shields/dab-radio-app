using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using DabRadio.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SQLite;

namespace DabRadio.Core.Data;

/// <summary>Reads and writes the <see cref="SavedPodcastShowRecord"/> rows; a failed operation logs one 1303 line.</summary>
internal sealed partial class SavedPodcastStore : StoreBase, ISavedPodcastStore
{
    private readonly ILogger<SavedPodcastStore> logger;

    public SavedPodcastStore(SQLiteAsyncConnection connection, DatabaseGate gate, ILogger<SavedPodcastStore> logger)
        : base(connection, gate)
    {
        this.logger = logger;
    }

    internal static SavedPodcastStore Create(IServiceProvider services, string databasePath) =>
        new(new SQLiteAsyncConnection(databasePath),
            services.GetRequiredService<DatabaseGate>(),
            services.GetRequiredService<ILogger<SavedPodcastStore>>());

    protected override void LogStoreFailed(Exception error) => Log.StoreFailed(logger, error.Message);

    public Task SaveAsync(PodcastShow show) =>
        RunSafelyAsync(() => Connection.InsertOrReplaceAsync(SavedPodcastShowRecord.From(show)));

    public Task RemoveAsync(PodcastShow show) =>
        RunSafelyAsync(() => Connection.DeleteAsync<SavedPodcastShowRecord>(show.Id));

    public Task<IReadOnlyList<PodcastShow>> GetSavedAsync() =>
        RunSafelyAsync<IReadOnlyList<PodcastShow>>(async () =>
        {
            var records = await Connection.Table<SavedPodcastShowRecord>().ToListAsync();
            return records.Select(r => r.ToShow()).ToList();
        }, []);

    private static partial class Log
    {
        [LoggerMessage((int)CoreEvent.SavedPodcastsStoreFailed, LogLevel.Warning, "Saved podcasts store failed: {Reason}")]
        public static partial void StoreFailed(ILogger logger, string reason);
    }
}
