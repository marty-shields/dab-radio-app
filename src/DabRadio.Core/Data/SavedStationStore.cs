using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using DabRadio.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SQLite;

namespace DabRadio.Core.Data;

/// <summary>
/// Reads and writes the <see cref="SavedStationRecord"/> rows, each call through the <see cref="DatabaseGate"/>
/// after the schema is initialised on first use. A failed operation logs one 1203 line and behaves as "no data";
/// the failure is cached, so later calls fail the same way without retrying.
/// </summary>
internal sealed partial class SavedStationStore : ISavedStationStore
{
    private readonly SQLiteAsyncConnection connection;
    private readonly DatabaseGate gate;
    private readonly ILogger<SavedStationStore> logger;
    private readonly object initLock = new();
    private Task? initialization;

    public SavedStationStore(SQLiteAsyncConnection connection, DatabaseGate gate, ILogger<SavedStationStore> logger)
    {
        this.connection = connection;
        this.gate = gate;
        this.logger = logger;
    }

    internal static SavedStationStore Create(IServiceProvider services, string databasePath) =>
        new(new SQLiteAsyncConnection(databasePath),
            services.GetRequiredService<DatabaseGate>(),
            services.GetRequiredService<ILogger<SavedStationStore>>());

    private Task EnsureReadyAsync()
    {
        lock (initLock)
        {
            return initialization ??= gate.RunAsync(() => new DatabaseInitializer(connection).InitializeAsync());
        }
    }

    public async Task SaveAsync(Station station)
    {
        try
        {
            await EnsureReadyAsync();
            await gate.RunAsync(async () =>
                await connection.InsertOrReplaceAsync(SavedStationRecord.From(station)));
        }
        catch (Exception ex)
        {
            Log.StoreFailed(logger, ex.Message);
        }
    }

    public async Task RemoveAsync(Station station)
    {
        try
        {
            await EnsureReadyAsync();
            await gate.RunAsync(async () =>
                await connection.DeleteAsync<SavedStationRecord>(station.StationUuid));
        }
        catch (Exception ex)
        {
            Log.StoreFailed(logger, ex.Message);
        }
    }

    public async Task<IReadOnlyList<Station>> GetSavedAsync()
    {
        try
        {
            await EnsureReadyAsync();
            var records = await gate.RunAsync(async () => await connection.Table<SavedStationRecord>().ToListAsync());
            return records.Select(r => r.ToStation()).ToList();
        }
        catch (Exception ex)
        {
            Log.StoreFailed(logger, ex.Message);
            return [];
        }
    }

    private static partial class Log
    {
        [LoggerMessage((int)CoreEvent.SavedStationsStoreFailed, LogLevel.Warning, "Saved stations store failed: {Reason}")]
        public static partial void StoreFailed(ILogger logger, string reason);
    }
}
