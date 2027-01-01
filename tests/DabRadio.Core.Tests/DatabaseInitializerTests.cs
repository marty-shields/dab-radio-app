using DabRadio.Core.Data;
using SQLite;

namespace DabRadio.Core.Tests;

/// <summary>DatabaseInitializer creates tables and stamps version, adds missing tables on an existing v1 DB, and refuses a database stamped newer than the app.</summary>
public class DatabaseInitializerTests
{
    private string folder = "";
    private string path = "";

    [SetUp]
    public void SetUp()
    {
        folder = Path.Combine(Path.GetTempPath(), $"dabradio-init-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        path = Path.Combine(folder, "init.db3");
    }

    [TearDown]
    public void TearDown() => Directory.Delete(folder, recursive: true);

    [Test]
    public async Task InitializeAsync_creates_all_tables_and_stamps_version_on_fresh_db()
    {
        var connection = new SQLiteAsyncConnection(path);
        var initializer = new DatabaseInitializer(connection);

        await initializer.InitializeAsync();

        var version = await connection.ExecuteScalarAsync<int>("PRAGMA user_version");
        var episodeExists = await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM sqlite_master WHERE type='table' AND name='EpisodeProgressRecord'");
        var stationExists = await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM sqlite_master WHERE type='table' AND name='SavedStationRecord'");
        var showExists = await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM sqlite_master WHERE type='table' AND name='SavedPodcastShowRecord'");
        var downloadExists = await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM sqlite_master WHERE type='table' AND name='EpisodeDownloadRecord'");

        Assert.Multiple(() =>
        {
            Assert.That(version, Is.EqualTo(DatabaseInitializer.CurrentVersion));
            Assert.That(episodeExists, Is.EqualTo(1));
            Assert.That(stationExists, Is.EqualTo(1));
            Assert.That(showExists, Is.EqualTo(1));
            Assert.That(downloadExists, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task InitializeAsync_adds_missing_tables_to_existing_v1_db()
    {
        var connection = new SQLiteAsyncConnection(path);
        // Simulate an old v1 DB that only has EpisodeProgressRecord
        await connection.CreateTableAsync<EpisodeProgressRecord>();
        await connection.ExecuteAsync($"PRAGMA user_version = {DatabaseInitializer.CurrentVersion}");

        var initializer = new DatabaseInitializer(connection);
        await initializer.InitializeAsync();

        var version = await connection.ExecuteScalarAsync<int>("PRAGMA user_version");
        var stationExists = await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM sqlite_master WHERE type='table' AND name='SavedStationRecord'");
        var showExists = await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM sqlite_master WHERE type='table' AND name='SavedPodcastShowRecord'");
        var downloadExists = await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM sqlite_master WHERE type='table' AND name='EpisodeDownloadRecord'");

        Assert.Multiple(() =>
        {
            Assert.That(version, Is.EqualTo(DatabaseInitializer.CurrentVersion));
            Assert.That(stationExists, Is.EqualTo(1));
            Assert.That(showExists, Is.EqualTo(1));
            Assert.That(downloadExists, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task InitializeAsync_refuses_a_database_stamped_newer_than_the_app()
    {
        var connection = new SQLiteAsyncConnection(path);
        await connection.ExecuteAsync("PRAGMA user_version = 2");

        var initializer = new DatabaseInitializer(connection);

        var ex = await Assert.CatchAsync<InvalidOperationException>(() => initializer.InitializeAsync());
        Assert.That(ex.Message, Does.Contain("newer than the app's version"));
    }
}
