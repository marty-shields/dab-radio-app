using DabRadio.Core.Data;
using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using SQLite;

namespace DabRadio.Core.Tests;

/// <summary>The download store: a save round-trips the record, remove deletes it, the schema lands on first use, the
/// playback URL choice prefers an existing file and clears a stale record, and a failure never throws at callers.</summary>
public class EpisodeDownloadStoreTests
{
    private static readonly PodcastEpisode Episode = new(
        "ep-118",
        "show-daily-build",
        "The Daily Build",
        "Ep 118: Rethinking the cache",
        new DateTimeOffset(2026, 1, 28, 0, 0, 0, TimeSpan.Zero),
        "48:00",
        "https://feeds.example/ep-118.mp3");

    private static readonly DateTimeOffset Completed = new(2027, 1, 1, 11, 0, 0, TimeSpan.Zero);

    private string folder = "";
    private string path = "";
    private SQLiteAsyncConnection connection = null!;
    private FakeLogger<EpisodeDownloadStore> logger = null!;

    [SetUp]
    public void SetUp()
    {
        folder = Path.Combine(Path.GetTempPath(), $"dabradio-downloads-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        path = Path.Combine(folder, "downloads.db3");
        logger = new FakeLogger<EpisodeDownloadStore>();
        connection = new SQLiteAsyncConnection(path);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(folder, recursive: true);

    [Test]
    public async Task Save_round_trips_record()
    {
        await NewStore().SaveAsync(Record());

        var record = await NewStore().GetAsync(Episode.Id); // A later store, as a restart, reads what was saved.

        Assert.Multiple(() =>
        {
            Assert.That(record, Is.Not.Null);
            Assert.That(record!.Id, Is.EqualTo(Episode.Id));
            Assert.That(record.Title, Is.EqualTo(Episode.Title));
            Assert.That(record.FilePath, Is.EqualTo(Path.Combine(folder, "ep-118.mp3")));
            Assert.That(record.SizeBytes, Is.EqualTo(1234));
            Assert.That(record.CompletedUtc, Is.EqualTo(Completed));
        });
    }

    [Test]
    public async Task Remove_deletes_record()
    {
        var store = NewStore();
        await store.SaveAsync(Record());

        await store.RemoveAsync(Episode.Id);

        Assert.That(await store.GetAsync(Episode.Id), Is.Null);
    }

    [Test]
    public async Task All_lists_every_record()
    {
        var store = NewStore();
        await store.SaveAsync(Record());
        await store.SaveAsync(Record(id: "ep-117"));

        var all = await store.AllAsync();

        Assert.That(all.Select(r => r.Id), Is.EquivalentTo(new[] { Episode.Id, "ep-117" }));
    }

    [Test]
    public async Task Resolve_prefers_an_existing_file()
    {
        var file = WriteFile();
        await NewStore().SaveAsync(Record(filePath: file));

        var url = await NewStore().ResolvePlaybackUrlAsync(Episode);

        Assert.That(url, Is.EqualTo(file), "a complete download plays from its file");
    }

    [Test]
    public async Task Resolve_clears_a_record_whose_file_is_gone()
    {
        await NewStore().SaveAsync(Record()); // The file was never written, so the record is stale.

        var url = await NewStore().ResolvePlaybackUrlAsync(Episode);
        var record = await NewStore().GetAsync(Episode.Id);

        Assert.Multiple(() =>
        {
            Assert.That(url, Is.EqualTo(Episode.EnclosureUrl), "the missing file falls back to the enclosure");
            Assert.That(record, Is.Null, "the stale record is cleared");
        });
    }

    [Test]
    public async Task Resolve_falls_back_to_the_enclosure_without_a_record()
    {
        var url = await NewStore().ResolvePlaybackUrlAsync(Episode);

        Assert.That(url, Is.EqualTo(Episode.EnclosureUrl));
    }

    [Test]
    public async Task Unusable_path_logs_and_reads_empty()
    {
        var broken = new EpisodeDownloadStore(
            new SQLiteAsyncConnection(Path.Combine(folder, "no-such-dir", "downloads.db3")),
            new DatabaseGate(),
            logger);

        var record = await broken.GetAsync(Episode.Id);
        var all = await broken.AllAsync();
        await broken.SaveAsync(Record());
        await broken.RemoveAsync(Episode.Id);
        var url = await broken.ResolvePlaybackUrlAsync(Episode);

        var logged = LoggedEvents.Of(logger);
        Assert.Multiple(() =>
        {
            Assert.That(record, Is.Null);
            Assert.That(all, Is.Empty);
            Assert.That(url, Is.EqualTo(Episode.EnclosureUrl), "a store failure never breaks playback");
            Assert.That(logged, Has.Count.EqualTo(5), "every failed operation logs one line, the failure cached, not retried");
            Assert.That(logged.Select(e => e.Id), Has.All.EqualTo(CoreEvent.DownloadStoreFailed));
            Assert.That(logged.Select(e => e.Level), Has.All.EqualTo(LogLevel.Warning));
            Assert.That(logged.Select(e => e.Message), Has.All.StartsWith("Episode download store failed"));
        });
    }

    private string WriteFile()
    {
        var file = Path.Combine(folder, "ep-118.mp3");
        File.WriteAllText(file, "audio");
        return file;
    }

    private EpisodeDownloadRecord Record(string? id = null, string? filePath = null) => new()
    {
        Id = id ?? Episode.Id,
        Title = Episode.Title,
        FilePath = filePath ?? Path.Combine(folder, "ep-118.mp3"),
        SizeBytes = 1234,
        CompletedUtc = Completed,
    };

    private EpisodeDownloadStore NewStore() => new(new SQLiteAsyncConnection(path), new DatabaseGate(), logger);
}
