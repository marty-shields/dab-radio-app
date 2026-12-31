using DabRadio.Core.Data;
using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using SQLite;

namespace DabRadio.Core.Tests;

/// <summary>SQLite saved stations: round-trip, upsert, removal, failure handling.</summary>
public class SavedStationStoreTests
{
    private static readonly Station Test = new("uuid-test", "Test FM", "https://stream.example/test.mp3", null, "MP3", 128, false);
    private static readonly Station Full = new("uuid-full", "Full FM", "https://stream.example/full.mp3", "https://art.example/full.png", "AAC", 320, true);

    private string folder = "";
    private string path = "";
    private FakeLogger<SavedStationStore> logger = null!;

    [SetUp]
    public void SetUp()
    {
        folder = Path.Combine(Path.GetTempPath(), $"dabradio-stations-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        path = Path.Combine(folder, "dab-radio.db3");
        logger = new FakeLogger<SavedStationStore>();
    }

    [TearDown]
    public void TearDown() => Directory.Delete(folder, recursive: true);

    [Test]
    public async Task Save_round_trips_through_the_database()
    {
        await NewStore().SaveAsync(Test);

        var saved = await NewStore().GetSavedAsync();
        Assert.That(saved, Is.EqualTo(new[] { Test }), "a later store, as a restart, reads what was saved");
    }

    [Test]
    public async Task Save_round_trips_the_favicon_and_hls_fields()
    {
        await NewStore().SaveAsync(Full);

        var saved = await NewStore().GetSavedAsync();
        Assert.That(saved, Is.EqualTo(new[] { Full }), "the favicon and HLS flag survive the record round-trip");
    }

    [Test]
    public async Task Save_upserts_one_row_per_uuid()
    {
        var store = NewStore();
        await store.SaveAsync(Test);
        await store.SaveAsync(Test with { Name = "Test FM HD" });

        var saved = await store.GetSavedAsync();
        Assert.That(saved, Is.EqualTo(new[] { Test with { Name = "Test FM HD" } }), "the newer entry replaces the saved one");

        var saved2 = await NewStore().GetSavedAsync();
        Assert.That(saved2, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Get_returns_what_was_saved()
    {
        var store = NewStore();
        await store.SaveAsync(Test);
        var saved = await store.GetSavedAsync();
        Assert.That(saved, Is.EqualTo(new[] { Test }));
    }

    [Test]
    public async Task Remove_deletes_the_saved_station()
    {
        var store = NewStore();
        await store.SaveAsync(Test);
        await store.RemoveAsync(Test);

        var saved = await store.GetSavedAsync();
        Assert.That(saved, Is.Empty);

        var saved2 = await NewStore().GetSavedAsync();
        Assert.That(saved2, Is.Empty, "the removal reached the database");
    }

    [Test]
    public async Task Remove_of_unsaved_does_nothing()
    {
        var store = NewStore();
        await store.RemoveAsync(Test);

        var saved = await store.GetSavedAsync();
        Assert.That(saved, Is.Empty);
    }

    [Test]
    public async Task Unusable_database_logs_and_reads_empty()
    {
        var (store, _) = NewStoreUnusable();
        var saved = await store.GetSavedAsync();

        Assert.Multiple(() =>
        {
            Assert.That(saved, Is.Empty);
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Does.Contain(CoreEvent.SavedStationsStoreFailed));
            Assert.That(LoggedEvents.Of(logger)[0].Level, Is.EqualTo(LogLevel.Warning));
        });
    }

    [Test]
    public async Task Failure_is_cached()
    {
        var (store, badPath) = NewStoreUnusable();
        await store.GetSavedAsync();

        Directory.CreateDirectory(Path.GetDirectoryName(badPath)!);
        var saved = await store.GetSavedAsync();

        Assert.Multiple(() =>
        {
            Assert.That(saved, Is.Empty, "the second call fails on the cached faulted init, even though the path is now usable");
            Assert.That(LoggedEvents.Of(logger).Count(e => e.Id == CoreEvent.SavedStationsStoreFailed), Is.EqualTo(2),
                "the faulted init task is reused, not retried against the now-usable path");
        });
    }

    private SavedStationStore NewStore() => new(new SQLiteAsyncConnection(path), new DatabaseGate(), logger);

    private (SavedStationStore store, string path) NewStoreUnusable()
    {
        var badPath = Path.Combine(Path.GetTempPath(), "no-such-dir", Guid.NewGuid().ToString(), "dab-radio.db3");
        return (new(new SQLiteAsyncConnection(badPath), new DatabaseGate(), logger), badPath);
    }
}
