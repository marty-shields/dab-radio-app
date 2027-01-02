using SQLite;

namespace DabRadio.Core.Data;

/// <summary>
/// The shell every SQLite store shares. The schema initialises on first use — the result kept, a failure included —
/// and every call runs through the <see cref="DatabaseGate"/> inside a safe-run wrapper, so a failed operation logs
/// the store's own failed line and behaves as "no data". The gate caches a failure, so later calls fail the same way
/// without retrying. Each store keeps only its queries and its failed-line event.
/// </summary>
internal abstract class StoreBase
{
    private readonly object initLock = new();
    private Task? initialization;

    protected StoreBase(SQLiteAsyncConnection connection, DatabaseGate gate)
    {
        Connection = connection;
        Gate = gate;
    }

    /// <summary>The store's connection to the database file.</summary>
    protected SQLiteAsyncConnection Connection { get; }

    /// <summary>The gate every database call of the store runs through.</summary>
    protected DatabaseGate Gate { get; }

    /// <summary>Initialises the schema on the first use; the result is kept, a failure included.</summary>
    protected Task EnsureReadyAsync()
    {
        lock (initLock)
        {
            return initialization ??= Gate.RunAsync(() => new DatabaseInitializer(Connection).InitializeAsync());
        }
    }

    /// <summary>Runs one store operation — the schema first, then the query through the gate — and returns its
    /// result, or <paramref name="fallback"/> ("no data") when it fails, logged through the store's own line.</summary>
    protected async Task<T> RunSafelyAsync<T>(Func<Task<T>> query, T fallback)
    {
        try
        {
            await EnsureReadyAsync();
            return await Gate.RunAsync(query);
        }
        catch (Exception ex)
        {
            LogStoreFailed(ex);
            return fallback;
        }
    }

    /// <summary>Runs one write — a row insert or delete whose affected-row count nobody reads — safely.</summary>
    protected Task RunSafelyAsync(Func<Task<int>> write) => RunSafelyAsync(write, 0);

    /// <summary>Logs one failed store operation through the store's own failed-line event.</summary>
    protected abstract void LogStoreFailed(Exception error);
}
