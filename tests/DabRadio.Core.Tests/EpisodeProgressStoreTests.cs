using DabRadio.Core.Data;
using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using DabRadio.Core.Tests.Fixtures;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using SQLite;

namespace DabRadio.Core.Tests;

/// <summary>The progress store: a save round-trips the episode and position, mark-watch removes the position, the
/// cold start's last-in-progress query, the schema on first use, and a failure that never throws at callers.</summary>
public class EpisodeProgressStoreTests
{
    private static readonly PodcastEpisode Episode = new(
        "ep-118",
        "show-daily-build",
        "The Daily Build",
        "Ep 118: Rethinking the cache",
        new DateTimeOffset(2026, 1, 28, 0, 0, 0, TimeSpan.Zero),
        "48:00",
        "https://feeds.example/ep-118.mp3");

    // Before the Last_in_progress rows' base time, so the schema-creating save there is the oldest row.
    private static readonly DateTimeOffset FixedNow = new(2027, 1, 1, 11, 0, 0, TimeSpan.Zero);

    private string folder = "";
    private string path = "";
    private SQLiteAsyncConnection connection = null!;
    private FakeLogger<EpisodeProgressStore> logger = null!;

    [SetUp]
    public void SetUp()
    {
        folder = Path.Combine(Path.GetTempPath(), $"dabradio-progress-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        path = Path.Combine(folder, "progress.db3");
        logger = new FakeLogger<EpisodeProgressStore>();
        connection = new SQLiteAsyncConnection(path);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(folder, recursive: true);

    [Test]
    public async Task Save_round_trips_episode_and_position()
    {
        await NewStore().SaveProgressAsync(Episode, TimeSpan.FromSeconds(2160), TimeSpan.FromSeconds(2880));

        var record = await NewStore().GetAsync(Episode.Id); // A later store, as a restart, reads what was saved.

        Assert.Multiple(() =>
        {
            Assert.That(record, Is.Not.Null);
            Assert.That(record!.ToEpisode(), Is.EqualTo(Episode), "the row rebuilds an equal episode");
            Assert.That(record.PositionSeconds, Is.EqualTo(2160));
            Assert.That(record.DurationSeconds, Is.EqualTo(2880));
            Assert.That(record.Watched, Is.False);
            Assert.That(record.UpdatedUtc, Is.Not.EqualTo(default(DateTimeOffset)), "the row carries when it was written");
        });
    }

    [Test]
    public async Task Mark_watch_removed()
    {
        var store = NewStore();
        await store.SaveProgressAsync(Episode, TimeSpan.FromSeconds(2160), TimeSpan.FromSeconds(2880));

        await store.MarkWatchedAsync(Episode);
        var record = await store.GetAsync(Episode.Id);

        Assert.Multiple(() =>
        {
            Assert.That(record!.Watched, Is.True);
            Assert.That(record.PositionSeconds, Is.EqualTo(0), "the watched row keeps no position");
        });
    }

    [Test]
    public async Task Mark_watch_creates_row_for_never_played()
    {
        var store = NewStore();

        await store.MarkWatchedAsync(Episode);
        var record = await store.GetAsync(Episode.Id);

        Assert.Multiple(() =>
        {
            Assert.That(record, Is.Not.Null, "marking an episode that was never played still creates its row");
            Assert.That(record!.Watched, Is.True);
            Assert.That(record.PositionSeconds, Is.EqualTo(0));
            Assert.That(record.ToEpisode(), Is.EqualTo(Episode));
        });
    }

    [Test]
    public async Task unmark_deletes_an_existing_row()
    {
        var store = NewStore();
        await store.MarkWatchedAsync(Episode);

        await store.UnmarkWatchedAsync(Episode);

        Assert.That(await store.GetAsync(Episode.Id), Is.Null, "the row goes entirely: unwatched, with no saved position");
    }

    [Test]
    public async Task unmark_on_a_rowless_episode_is_a_no_op()
    {
        var store = NewStore();

        await store.UnmarkWatchedAsync(Episode);

        Assert.That(await store.GetAsync(Episode.Id), Is.Null, "an episode with no row stays rowless, and nothing throws");
    }

    [Test]
    public async Task unmark_does_not_touch_other_rows()
    {
        var store = NewStore();
        var other = Episode with { Id = "ep-117" };
        await store.MarkWatchedAsync(Episode);
        await store.MarkWatchedAsync(other);

        await store.UnmarkWatchedAsync(Episode);
        var gone = await store.GetAsync(Episode.Id);
        var kept = await store.GetAsync(other.Id);

        Assert.Multiple(() =>
        {
            Assert.That(gone, Is.Null);
            Assert.That(kept, Is.Not.Null, "the other episode's row survives");
            Assert.That(kept!.Watched, Is.True);
        });
    }

    [Test]
    public async Task bulk_marks_every_episode_watched()
    {
        var store = NewStore();
        await store.SaveProgressAsync(Episode, TimeSpan.FromSeconds(2160), TimeSpan.FromSeconds(2880)); // An in-progress row the batch overwrites.
        await store.SaveProgressAsync(Episode with { Id = "ep-100" }, TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(2880)); // Not passed, so it keeps its place.

        await store.MarkWatchedBatchAsync([Episode, Episode with { Id = "ep-117" }, Episode with { Id = "ep-116" }]);

        var records = await NewStore().AllAsync();
        Assert.Multiple(() =>
        {
            Assert.That(records, Has.Count.EqualTo(4), "the three passed episodes watched, the untouched one still there");
            var watched = records.Where(r => r.Watched).ToList();
            Assert.That(watched.Select(r => r.Id), Is.EquivalentTo(new[] { "ep-118", "ep-117", "ep-116" }));
            Assert.That(watched.Select(r => r.PositionSeconds), Has.All.EqualTo(0), "a watched row keeps no position, overwriting any saved place");
            Assert.That(records.Single(r => r.Id == "ep-117").ToEpisode(), Is.EqualTo(Episode with { Id = "ep-117" }), "the row rebuilds the episode it was passed");
            var untouched = records.Single(r => r.Id == "ep-100");
            Assert.That(untouched.Watched, Is.False, "an episode the batch never saw keeps its own row");
            Assert.That(untouched.PositionSeconds, Is.EqualTo(60), "and its saved place");
        });
    }

    [Test]
    public async Task bulk_of_more_than_five_hundred_writes_all_batches()
    {
        var episodes = Enumerable.Range(0, 1200).Select(i => Episode with { Id = $"ep-{i:0000}" }).ToList();

        await NewStore().MarkWatchedBatchAsync(episodes);

        var records = await NewStore().AllAsync();
        Assert.Multiple(() =>
        {
            Assert.That(records, Has.Count.EqualTo(1200), "the batches — 500, 500 and 200 — all landed");
            Assert.That(records.Select(r => r.Watched), Has.All.True);
        });
    }

    [Test]
    public async Task bulk_empty_is_noop()
    {
        var store = NewStore();

        await store.MarkWatchedBatchAsync([]);

        var records = await store.AllAsync();
        Assert.Multiple(() =>
        {
            Assert.That(records, Is.Empty);
            Assert.That(LoggedEvents.Of(logger), Is.Empty, "nothing to write, nothing to log");
        });
    }

    [Test]
    public async Task bulk_failing_batch_logs_and_continues()
    {
        var store = NewStore();
        await connection.CreateTableAsync<EpisodeProgressRecord>(); // The schema the store's first use would create.
        // One row of the first batch aborts its insert, so the batch's whole transaction fails and rolls back.
        await connection.ExecuteAsync(
            "CREATE TRIGGER fail_bulk BEFORE INSERT ON EpisodeProgressRecord WHEN NEW.Id = 'ep-0010' " +
            "BEGIN SELECT RAISE(ABORT, 'bulk boom'); END;");

        await store.MarkWatchedBatchAsync(Enumerable.Range(0, 600).Select(i => Episode with { Id = $"ep-{i:0000}" }).ToList());

        var records = await NewStore().AllAsync();
        var logged = LoggedEvents.Of(logger);
        Assert.Multiple(() =>
        {
            Assert.That(logged, Has.Count.EqualTo(1), "one failed batch, one line");
            Assert.That(logged[0].Id, Is.EqualTo(CoreEvent.EpisodeProgressStoreFailed));
            Assert.That(logged[0].Message, Does.Contain("bulk boom"), "the log carries the cause");
            Assert.That(records, Has.Count.EqualTo(100), "the failed batch wrote nothing and the next batch still ran");
            Assert.That(records.Select(r => r.Id), Does.Not.Contain("ep-0000"), "the failed batch's transaction rolled back with its early rows");
            Assert.That(records.Select(r => r.Id), Does.Contain("ep-0599"), "the last batch's rows are all there");
        });
    }

    [Test]
    public async Task Last_in_progress_orders_by_updated_and_skips_watched_and_zero()
    {
        var baseTime = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        await NewStore().SaveProgressAsync(Episode, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60)); // Creates the schema, a row older than every seeded one.

        await connection.InsertOrReplaceAsync(EpisodeProgressRecord.From(Episode with { Id = "older" }, 100, 300, baseTime.AddMinutes(-5)));
        await connection.InsertOrReplaceAsync(EpisodeProgressRecord.From(Episode with { Id = "newer" }, 200, 300, baseTime));
        // The watched row is newer than "newer" and keeps a position, so dropping the watched skip would pick it.
        await connection.InsertOrReplaceAsync(EpisodeProgressRecord.From(Episode with { Id = "watched" }, 150, 300, baseTime.AddMinutes(5), watched: true));
        await connection.InsertOrReplaceAsync(EpisodeProgressRecord.From(Episode with { Id = "zero" }, 0, 300, baseTime.AddMinutes(10)));

        var last = await NewStore().LastInProgressAsync();

        Assert.That(last?.Id, Is.EqualTo("newer"), "the most recently updated unwatched row with a position wins");
    }

    [Test]
    public async Task Existing_database_keeps_rows()
    {
        await NewStore().SaveProgressAsync(Episode, TimeSpan.FromSeconds(2160), TimeSpan.FromSeconds(2880));

        var record = await NewStore().GetAsync(Episode.Id); // A second store on the same file, as a restart.
        var version = await connection.ExecuteScalarAsync<int>("PRAGMA user_version");

        Assert.Multiple(() =>
        {
            Assert.That(record!.PositionSeconds, Is.EqualTo(2160), "the restart reads the row, it is not recreated");
            Assert.That(version, Is.EqualTo(DatabaseInitializer.CurrentVersion));
        });
    }

    [Test]
    public async Task Unusable_path_logs_and_reads_empty()
    {
        var broken = new EpisodeProgressStore(
            new SQLiteAsyncConnection(Path.Combine(folder, "no-such-dir", "progress.db3")),
            new DatabaseGate(),
            TimeProvider.System,
            logger);

        var record = await broken.GetAsync(Episode.Id);
        var last = await broken.LastInProgressAsync();
        var all = await broken.AllAsync();
        await broken.SaveProgressAsync(Episode, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60));
        await broken.MarkWatchedAsync(Episode);

        var logged = LoggedEvents.Of(logger);
        Assert.Multiple(() =>
        {
            Assert.That(record, Is.Null);
            Assert.That(last, Is.Null);
            Assert.That(all, Is.Empty);
            Assert.That(logged, Has.Count.EqualTo(5), "every failed operation logs one line, the failure cached, not retried");
            Assert.That(logged.Select(e => e.Id), Has.All.EqualTo(CoreEvent.EpisodeProgressStoreFailed));
            Assert.That(logged.Select(e => e.Level), Has.All.EqualTo(LogLevel.Warning));
            Assert.That(logged.Select(e => e.Message), Has.All.StartsWith("Episode progress store failed"));
        });
    }

    [Test]
    public void Is_complete_at_the_threshold_line()
    {
        // A 600 s duration: the line is 600 − max(60, 30) = 540 s.
        Assert.Multiple(() =>
        {
            Assert.That(EpisodeProgress.IsComplete(540, 600), Is.True, "the line itself is complete");
            Assert.That(EpisodeProgress.IsComplete(541, 600), Is.True);
        });
    }

    [Test]
    public void Is_complete_only_above_it()
    {
        Assert.Multiple(() =>
        {
            Assert.That(EpisodeProgress.IsComplete(539.9, 600), Is.False, "just below the 60 s line is not complete");
            Assert.That(EpisodeProgress.IsComplete(0, 600), Is.False);
            Assert.That(EpisodeProgress.IsComplete(3419, 3600), Is.False, "just below the 5% line is not complete");
            Assert.That(EpisodeProgress.IsComplete(3420, 3600), Is.True, "the 5% line itself is complete");
        });
    }

    [Test]
    public void Unknown_duration_not_complete()
    {
        Assert.Multiple(() =>
        {
            Assert.That(EpisodeProgress.IsComplete(300, 0), Is.False, "a duration the player never reported");
            Assert.That(EpisodeProgress.IsComplete(300, -1), Is.False);
        });
    }

    private EpisodeProgressStore NewStore() => new(new SQLiteAsyncConnection(path), new DatabaseGate(), new FixedTimeProvider(FixedNow), logger);
}
