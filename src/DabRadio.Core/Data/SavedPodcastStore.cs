using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using DabRadio.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SQLite;

namespace DabRadio.Core.Data;

/// <summary>
/// Reads and writes the <see cref="SavedPodcastShowRecord"/> rows, each call through the <see cref="DatabaseGate"/>
/// after the schema is initialised on first use. A failed operation logs one 1303 line and behaves as "no data";
/// the failure is cached, so later calls fail the same way without retrying.
/// </summary>
internal sealed partial class SavedPodcastStore : ISavedPodcastStore
{
    private readonly SQLiteAsyncConnection connection;
    private readonly DatabaseGate gate;
    private readonly ILogger<SavedPodcastStore> logger;
    private readonly object initLock = new();
    private Task? initialization;

    public SavedPodcastStore(SQLiteAsyncConnection connection, DatabaseGate gate, ILogger<SavedPodcastStore> logger)
    {
        this.connection = connection;
        this.gate = gate;
        this.logger = logger;
    }

    internal static SavedPodcastStore Create(IServiceProvider services, string databasePath) =>
        new(new SQLiteAsyncConnection(databasePath),
            services.GetRequiredService<DatabaseGate>(),
            services.GetRequiredService<ILogger<SavedPodcastStore>>());

    private Task EnsureReadyAsync()
    {
        lock (initLock)
        {
            return initialization ??= gate.RunAsync(() => new DatabaseInitializer(connection).InitializeAsync());
        }
    }

    public async Task SaveAsync(PodcastShow show)
    {
        try
        {
            await EnsureReadyAsync();
            await gate.RunAsync(async () =>
                await connection.InsertOrReplaceAsync(SavedPodcastShowRecord.From(show)));
        }
        catch (Exception ex)
        {
            Log.StoreFailed(logger, ex.Message);
        }
    }

    public async Task RemoveAsync(PodcastShow show)
    {
        try
        {
            await EnsureReadyAsync();
            await gate.RunAsync(async () =>
                await connection.DeleteAsync<SavedPodcastShowRecord>(show.Id));
        }
        catch (Exception ex)
        {
            Log.StoreFailed(logger, ex.Message);
        }
    }

    public async Task<IReadOnlyList<PodcastShow>> GetSavedAsync()
    {
        try
        {
            await EnsureReadyAsync();
            var records = await gate.RunAsync(async () => await connection.Table<SavedPodcastShowRecord>().ToListAsync());
            return records.Select(r => r.ToShow()).ToList();
        }
        catch (Exception ex)
        {
            Log.StoreFailed(logger, ex.Message);
            return [];
        }
    }

    private static partial class Log
    {
        [LoggerMessage((int)CoreEvent.SavedPodcastsStoreFailed, LogLevel.Warning, "Saved podcasts store failed: {Reason}")]
        public static partial void StoreFailed(ILogger logger, string reason);
    }
}
