using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using DabRadio.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SQLite;

namespace DabRadio.Core.Data;

/// <summary>Reads and writes the <see cref="SavedStationRecord"/> rows; a failed operation logs one 1203 line.</summary>
internal sealed partial class SavedStationStore : StoreBase, ISavedStationStore
{
    private readonly ILogger<SavedStationStore> logger;

    public SavedStationStore(SQLiteAsyncConnection connection, DatabaseGate gate, ILogger<SavedStationStore> logger)
        : base(connection, gate)
    {
        this.logger = logger;
    }

    internal static SavedStationStore Create(IServiceProvider services, string databasePath) =>
        new(new SQLiteAsyncConnection(databasePath),
            services.GetRequiredService<DatabaseGate>(),
            services.GetRequiredService<ILogger<SavedStationStore>>());

    protected override void LogStoreFailed(Exception error) => Log.StoreFailed(logger, error.Message);

    public Task SaveAsync(Station station) =>
        RunSafelyAsync(() => Connection.InsertOrReplaceAsync(SavedStationRecord.From(station)));

    public Task RemoveAsync(Station station) =>
        RunSafelyAsync(() => Connection.DeleteAsync<SavedStationRecord>(station.StationUuid));

    public Task<IReadOnlyList<Station>> GetSavedAsync() =>
        RunSafelyAsync<IReadOnlyList<Station>>(async () =>
        {
            var records = await Connection.Table<SavedStationRecord>().ToListAsync();
            return records.Select(r => r.ToStation()).ToList();
        }, []);

    private static partial class Log
    {
        [LoggerMessage((int)CoreEvent.SavedStationsStoreFailed, LogLevel.Warning, "Saved stations store failed: {Reason}")]
        public static partial void StoreFailed(ILogger logger, string reason);
    }
}
