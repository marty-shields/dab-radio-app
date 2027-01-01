using SQLite;

namespace DabRadio.Core.Data;

/// <summary>Stamps the schema version in SQLite <c>user_version</c> and creates missing tables. Version 1 is the
/// first schema; a database stamped newer than the app's is refused rather than rewritten.</summary>
internal sealed class DatabaseInitializer
{
    /// <summary>The schema version this app writes; a new database is stamped with it.</summary>
    public const int CurrentVersion = 1;

    private readonly SQLiteAsyncConnection connection;

    public DatabaseInitializer(SQLiteAsyncConnection connection) => this.connection = connection;

    /// <summary>Creates a new database's tables and stamps <see cref="CurrentVersion"/>; an existing database at or
    /// below the app's version gets any table it lacks, and a newer one throws.</summary>
    public async Task InitializeAsync()
    {
        var stored = await connection.ExecuteScalarAsync<int>("PRAGMA user_version");
        if (stored > CurrentVersion)
        {
            throw new InvalidOperationException($"Database schema version {stored} is newer than the app's version {CurrentVersion}");
        }

        await connection.CreateTableAsync<EpisodeProgressRecord>();
        await connection.CreateTableAsync<SavedStationRecord>();
        await connection.CreateTableAsync<SavedPodcastShowRecord>();
        await connection.CreateTableAsync<EpisodeDownloadRecord>();
        if (stored == 0)
        {
            await connection.ExecuteAsync($"PRAGMA user_version = {CurrentVersion}");
        }
    }
}
