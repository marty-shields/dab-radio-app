using System.Net;
using System.Text;
using DabRadio.Core.Data;
using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using DabRadio.Core.Services;
using DabRadio.Core.Tests.Fixtures;
using Microsoft.Extensions.Logging.Testing;
using SQLite;

namespace DabRadio.Core.Tests;

/// <summary>The downloader: one download at a time in request order, progress, cancel that deletes the partial and
/// starts the next, failure that deletes the partial and reports, the cap's refusal and oldest-first eviction, the
/// deferred remove with its Undo window (a re-download inside it keeps the file), a delete that waits for an
/// in-flight download, a file name that always fits, and the orphan partial a killed download leaves behind.</summary>
public class EpisodeDownloaderTests
{
    private static readonly DateTimeOffset FixedNow = new(2027, 1, 1, 11, 0, 0, TimeSpan.Zero);

    private string folder = "";
    private string downloadsFolder = "";
    private IEpisodeDownloadStore store = null!;
    private FakeLogger<EpisodeDownloader> logger = null!;
    private FakeLogger<EpisodeDownloadStore> storeLogger = null!;
    private EpisodeDownloader downloader = null!;

    [SetUp]
    public void SetUp()
    {
        folder = Path.Combine(Path.GetTempPath(), $"dabradio-downloader-{Guid.NewGuid():N}");
        downloadsFolder = Path.Combine(folder, "downloads");
        Directory.CreateDirectory(downloadsFolder);
        logger = new FakeLogger<EpisodeDownloader>();
        storeLogger = new FakeLogger<EpisodeDownloadStore>();
        store = new EpisodeDownloadStore(new SQLiteAsyncConnection(Path.Combine(folder, "downloads.db3")), new DatabaseGate(), storeLogger);
    }

    [TearDown]
    public void TearDown()
    {
        downloader.Dispose();
        Directory.Delete(folder, recursive: true);
    }

    [Test]
    public async Task download_saves_record_and_file()
    {
        var handler = new FakeHandler(_ => Ok(new MemoryStream(Bytes(1000)), 1000));
        downloader = NewDownloader(handler);

        var result = await downloader.DownloadAsync(Episode("ep-1"));

        var record = await store.GetAsync("ep-1");
        Assert.Multiple(() =>
        {
            Assert.That(result.Loaded(), Is.EqualTo(EpisodeDownloadResult.Completed));
            Assert.That(record, Is.Not.Null);
            Assert.That(record!.FilePath, Is.EqualTo(Path.Combine(downloadsFolder, "ep-1.mp3")));
            Assert.That(record.SizeBytes, Is.EqualTo(1000));
            Assert.That(record.CompletedUtc, Is.EqualTo(FixedNow));
            Assert.That(File.Exists(record.FilePath), Is.True);
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Is.EquivalentTo(new[] { CoreEvent.DownloadStarted, CoreEvent.DownloadCompleted }));
        });
    }

    [Test]
    public async Task second_request_queues_fifo()
    {
        var gated = new GatedStream(200, 100);
        var handler = new FakeHandler(request => request.RequestUri!.ToString().Contains("ep-a")
            ? Ok(gated, 200)
            : Ok(new MemoryStream(Bytes(10)), 10));
        downloader = NewDownloader(handler);

        var first = downloader.DownloadAsync(Episode("ep-a"));
        await WaitUntilAsync(() => downloader.ActiveId == "ep-a");
        var second = downloader.DownloadAsync(Episode("ep-b"));
        await WaitUntilAsync(() => downloader.QueuedIds.Contains("ep-b"));
        var third = downloader.DownloadAsync(Episode("ep-c"));
        await WaitUntilAsync(() => downloader.QueuedIds.Contains("ep-c"));
        Assert.That(downloader.QueuedIds, Is.EqualTo(new[] { "ep-b", "ep-c" }), "the queue holds the later requests, in order");

        gated.Release();

        var firstResult = await first;
        var secondResult = await second;
        var thirdResult = await third;
        Assert.Multiple(() =>
        {
            Assert.That(firstResult.Loaded(), Is.EqualTo(EpisodeDownloadResult.Completed));
            Assert.That(secondResult.Loaded(), Is.EqualTo(EpisodeDownloadResult.Completed));
            Assert.That(thirdResult.Loaded(), Is.EqualTo(EpisodeDownloadResult.Completed));
            Assert.That(handler.Requested.Select(UriSuffix), Is.EqualTo(new[] { "ep-a.mp3", "ep-b.mp3", "ep-c.mp3" }), "downloads run in request order");
        });
    }

    [Test]
    public async Task duplicate_request_downloads_once()
    {
        var gated = new GatedStream(200, 100);
        var handler = new FakeHandler(_ => Ok(gated, 200));
        downloader = NewDownloader(handler);

        var first = downloader.DownloadAsync(Episode("ep-1"));
        await WaitUntilAsync(() => downloader.ActiveId == "ep-1");
        var second = downloader.DownloadAsync(Episode("ep-1"));
        gated.Release();

        var firstResult = await first;
        var secondResult = await second;
        Assert.Multiple(() =>
        {
            Assert.That(firstResult.Loaded(), Is.EqualTo(EpisodeDownloadResult.Completed));
            Assert.That(secondResult.Loaded(), Is.EqualTo(EpisodeDownloadResult.Completed));
            Assert.That(handler.Requested, Has.Count.EqualTo(1), "the second request joins the first, it does not download again");
        });
    }

    [Test]
    public async Task progress_reports_percent()
    {
        var gated = new GatedStream(200, 100);
        downloader = NewDownloader(new FakeHandler(_ => Ok(gated, 200)));

        var download = downloader.DownloadAsync(Episode("ep-1"));
        await WaitUntilAsync(() => downloader.Percent == 50);
        gated.Release();
        await download;

        Assert.That(downloader.Percent, Is.Null, "the percent clears when the download ends");
    }

    [Test]
    public async Task no_content_length_means_no_percent()
    {
        var gated = new GatedStream(200, 100);
        downloader = NewDownloader(new FakeHandler(_ => Ok(gated)));

        var download = downloader.DownloadAsync(Episode("ep-1"));
        await WaitUntilAsync(() => File.Exists(Path.Combine(downloadsFolder, "ep-1.mp3")));

        Assert.That(downloader.Percent, Is.Null, "without a Content-Length the row shows no percent");
        gated.Release();
        await download;
    }

    [Test]
    public async Task cancel_deletes_partial_and_starts_next()
    {
        var gated = new GatedStream(200, 100);
        var handler = new FakeHandler(request => request.RequestUri!.ToString().Contains("ep-a")
            ? Ok(gated, 200)
            : Ok(new MemoryStream(Bytes(10)), 10));
        downloader = NewDownloader(handler);

        var first = downloader.DownloadAsync(Episode("ep-a"));
        await WaitUntilAsync(() => downloader.ActiveId == "ep-a");
        var second = downloader.DownloadAsync(Episode("ep-b"));
        await WaitUntilAsync(() => downloader.Percent == 50);

        await downloader.CancelAsync("ep-a");

        var firstResult = await first;
        var secondResult = await second;
        Assert.Multiple(() =>
        {
            Assert.That(firstResult.Loaded(), Is.EqualTo(EpisodeDownloadResult.Cancelled));
            Assert.That(File.Exists(Path.Combine(downloadsFolder, "ep-a.mp3")), Is.False, "the partial file is deleted");
            Assert.That(secondResult.Loaded(), Is.EqualTo(EpisodeDownloadResult.Completed), "the next queued download starts");
            Assert.That(handler.Requested.Select(UriSuffix), Does.Contain("ep-b.mp3"));
        });
    }

    [Test]
    public async Task cancel_a_queued_episode()
    {
        var gated = new GatedStream(200, 100);
        var handler = new FakeHandler(request => request.RequestUri!.ToString().Contains("ep-a")
            ? Ok(gated, 200)
            : Ok(new MemoryStream(Bytes(10)), 10));
        downloader = NewDownloader(handler);

        var first = downloader.DownloadAsync(Episode("ep-a"));
        await WaitUntilAsync(() => downloader.ActiveId == "ep-a");
        var second = downloader.DownloadAsync(Episode("ep-b"));
        await WaitUntilAsync(() => downloader.QueuedIds.Contains("ep-b"));

        await downloader.CancelAsync("ep-b");

        Assert.Multiple(() =>
        {
            Assert.That(downloader.QueuedIds, Is.Empty);
            Assert.That(handler.Requested.Select(UriSuffix), Does.Not.Contain("ep-b.mp3"), "the queued episode never downloads");
        });
        var secondResult = await second;
        Assert.That(secondResult.Loaded(), Is.EqualTo(EpisodeDownloadResult.Cancelled));

        gated.Release();
        var firstResult = await first;
        Assert.That(firstResult.Loaded(), Is.EqualTo(EpisodeDownloadResult.Completed));
    }

    [Test]
    public async Task failure_deletes_partial_and_reports()
    {
        downloader = NewDownloader(new FakeHandler(_ => throw new HttpRequestException("no such host")));

        var result = await downloader.DownloadAsync(Episode("ep-1"));

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<ReadFailed>());
            Assert.That(Directory.GetFiles(downloadsFolder), Is.Empty, "nothing is left of a failed download");
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Does.Contain(CoreEvent.DownloadFailed));
        });
    }

    [Test]
    public async Task mid_stream_failure_deletes_partial()
    {
        downloader = NewDownloader(new FakeHandler(_ => Ok(new ThrowingStream(200), 200)));

        var result = await downloader.DownloadAsync(Episode("ep-1"));
        var record = await store.GetAsync("ep-1");

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<ReadFailed>());
            Assert.That(record, Is.Null, "only complete downloads get a record");
            Assert.That(Directory.GetFiles(downloadsFolder), Is.Empty, "the partial file is deleted");
        });
    }

    [Test]
    public async Task refuses_episode_at_cap()
    {
        downloader = NewDownloader(new FakeHandler(_ => Ok(new MemoryStream(), EpisodeDownloader.MaxBytes)));

        var result = await downloader.DownloadAsync(Episode("ep-1"));
        var record = await store.GetAsync("ep-1");

        Assert.Multiple(() =>
        {
            Assert.That(result.Loaded(), Is.EqualTo(EpisodeDownloadResult.TooLarge));
            Assert.That(record, Is.Null);
            Assert.That(Directory.GetFiles(downloadsFolder), Is.Empty, "a refused episode writes nothing");
        });
    }

    [Test]
    public async Task evicts_oldest_first()
    {
        await Seed("ep-old", 400_000_000, FixedNow.AddDays(-3));
        await Seed("ep-mid", 350_000_000, FixedNow.AddDays(-2));
        await Seed("ep-new", 350_000_000, FixedNow.AddDays(-1));
        var evicted = new List<EpisodeDownloadRecord>();
        downloader = NewDownloader(new FakeHandler(_ => Ok(new MemoryStream(Bytes(1000)), 1000)));
        downloader.Evicted += record => evicted.Add(record);

        var result = await downloader.DownloadAsync(Episode("ep-tiny"));
        var oldRecord = await store.GetAsync("ep-old");
        var midRecord = await store.GetAsync("ep-mid");

        Assert.Multiple(() =>
        {
            Assert.That(result.Loaded(), Is.EqualTo(EpisodeDownloadResult.Completed));
            Assert.That(evicted.Select(r => r.Id), Is.EqualTo(new[] { "ep-old" }), "the oldest download goes first, until the total fits");
            Assert.That(oldRecord, Is.Null);
            Assert.That(File.Exists(Path.Combine(downloadsFolder, "ep-old.mp3")), Is.False, "the evicted file is deleted");
            Assert.That(midRecord, Is.Not.Null, "the total fits after one eviction, so no more go");
            Assert.That(midRecord!.SizeBytes, Is.EqualTo(350_000_000), "the mid record survives with its size intact");
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Does.Contain(CoreEvent.DownloadEvicted));
        });
    }

    [Test]
    public async Task eviction_stops_when_the_only_candidate_is_the_active_episode()
    {
        // The store's only row carries the active episode's id and is oversized; eviction skips the active
        // episode, so there is no victim and the early return leaves the row and its file alone.
        var seeded = new EpisodeDownloadRecord
        {
            Id = "ep-1",
            Title = "Ep ep-1",
            FilePath = Path.Combine(downloadsFolder, "seeded.mp3"),
            SizeBytes = EpisodeDownloader.MaxBytes + 1,
            CompletedUtc = FixedNow,
        };
        await File.WriteAllBytesAsync(seeded.FilePath, Bytes(1));
        downloader = new EpisodeDownloader(new FakeHandler(_ => Ok(new MemoryStream(Bytes(10)), 10)),
            downloadsFolder, new ActiveIdOnlyStore(seeded), new FixedTimeProvider(FixedNow), logger, EpisodeDownloader.RemoveGrace);
        var evicted = new List<EpisodeDownloadRecord>();
        downloader.Evicted += record => evicted.Add(record);

        var result = await downloader.DownloadAsync(Episode("ep-1"));

        Assert.Multiple(() =>
        {
            Assert.That(result.Loaded(), Is.EqualTo(EpisodeDownloadResult.Completed));
            Assert.That(evicted, Is.Empty, "the only candidate is the active episode, so nothing is evicted");
            Assert.That(File.Exists(seeded.FilePath), Is.True, "the early return deletes no file");
            Assert.That(File.Exists(Path.Combine(downloadsFolder, "ep-1.mp3")), Is.True, "the download itself still completed");
        });
    }

    [Test]
    public async Task existing_record_completes_without_downloading()
    {
        await store.SaveAsync(new EpisodeDownloadRecord { Id = "ep-1", Title = "Ep 1", FilePath = Path.Combine(downloadsFolder, "ep-1.mp3"), SizeBytes = 5, CompletedUtc = FixedNow });
        var handler = new FakeHandler(_ => Ok(new MemoryStream(Bytes(10)), 10));
        downloader = NewDownloader(handler);

        var result = await downloader.DownloadAsync(Episode("ep-1"));

        Assert.Multiple(() =>
        {
            Assert.That(result.Loaded(), Is.EqualTo(EpisodeDownloadResult.Completed));
            Assert.That(handler.Requested, Is.Empty, "an episode with a record never downloads again");
        });
    }

    [Test]
    public async Task long_id_gets_a_file_name_that_fits()
    {
        // Without a guid the id is the enclosure url, and a signed podcast url routinely outgrows the file system's limit.
        var longId = "https://media.example/full/" + new string('x', 300) + "/episode.mp3?token=abc123";
        var episode = new PodcastEpisode(longId, "show-daily-build", "The Daily Build", "Ep: A long one", null, "48:00", "https://feeds.example/long.mp3");
        downloader = NewDownloader(new FakeHandler(_ => Ok(new MemoryStream(Bytes(10)), 10)));

        var result = await downloader.DownloadAsync(episode);
        var record = await store.GetAsync(longId);

        Assert.Multiple(() =>
        {
            Assert.That(result.Loaded(), Is.EqualTo(EpisodeDownloadResult.Completed));
            Assert.That(record, Is.Not.Null);
            Assert.That(Encoding.UTF8.GetByteCount(Path.GetFileName(record!.FilePath)), Is.LessThanOrEqualTo(255), "the file name always fits the file system's limit");
            Assert.That(File.Exists(record.FilePath), Is.True);
        });
    }

    [Test]
    public async Task remove_defers_the_file_delete_and_undo_restores()
    {
        var record = await Seed("ep-1", 500);
        downloader = NewDownloader(new FakeHandler(_ => Ok(new MemoryStream(Bytes(10)), 10)));

        await downloader.RemoveAsync("ep-1");
        Assert.That(await store.GetAsync("ep-1"), Is.Null, "the record goes at once, so the ⬇ disappears");
        Assert.That(File.Exists(record.FilePath), Is.True, "the file waits for the Undo window");

        await downloader.UndoRemoveAsync("ep-1");
        var restored = await store.GetAsync("ep-1");

        Assert.Multiple(() =>
        {
            Assert.That(restored, Is.Not.Null, "Undo brings the record back");
            Assert.That(restored!.Id, Is.EqualTo("ep-1"));
            Assert.That(restored.FilePath, Is.EqualTo(record.FilePath), "Undo restores the same record, pointing at the same file");
            Assert.That(File.Exists(record.FilePath), Is.True);
        });
    }

    [Test]
    public async Task remove_timeout_deletes_the_file()
    {
        var record = await Seed("ep-1", 500);
        downloader = NewDownloader(new FakeHandler(_ => Ok(new MemoryStream(Bytes(10)), 10)), TimeSpan.FromMilliseconds(50));

        await downloader.RemoveAsync("ep-1");
        await WaitUntilAsync(() => !File.Exists(record.FilePath));
        var recordAfter = await store.GetAsync("ep-1");

        Assert.Multiple(() =>
        {
            Assert.That(recordAfter, Is.Null);
            Assert.That(File.Exists(record.FilePath), Is.False, "with no Undo the file is deleted for good");
        });
    }

    [Test]
    public async Task re_download_inside_the_undo_window_keeps_the_file()
    {
        var removed = await Seed("ep-1", 500);
        var window = await Seed("ep-2", 500); // The clock: a second deferred remove whose file's gone shows the window has passed.
        downloader = NewDownloader(new FakeHandler(_ => Ok(new MemoryStream(Bytes(10)), 10)), TimeSpan.FromMilliseconds(100));

        await downloader.RemoveAsync("ep-1");
        var redownload = downloader.DownloadAsync(Episode("ep-1"));
        await downloader.RemoveAsync("ep-2");
        await redownload;
        await WaitUntilAsync(() => !File.Exists(window.FilePath));
        var record = await store.GetAsync("ep-1");

        Assert.Multiple(() =>
        {
            Assert.That(record, Is.Not.Null, "the re-download completes and saves its record");
            Assert.That(record!.FilePath, Is.EqualTo(removed.FilePath), "the new record points at the same file");
            Assert.That(record.SizeBytes, Is.EqualTo(10), "the record holds the re-download's size, not the removed one's");
            Assert.That(File.Exists(removed.FilePath), Is.True, "the deferred delete must not unlink the file the re-download wrote");
        });
    }

    [Test]
    public async Task delete_removes_record_and_file_at_once()
    {
        var record = await Seed("ep-1", 500);
        downloader = NewDownloader(new FakeHandler(_ => Ok(new MemoryStream(Bytes(10)), 10)));

        await downloader.DeleteAsync("ep-1");
        var deleted = await store.GetAsync("ep-1");

        Assert.Multiple(() =>
        {
            Assert.That(deleted, Is.Null);
            Assert.That(File.Exists(record.FilePath), Is.False, "marking watched frees the file at once");
        });
    }

    [Test]
    public async Task delete_waits_for_an_in_flight_download_so_a_watched_episode_keeps_no_record()
    {
        var gatedStore = new GatedSaveStore();
        downloader = new EpisodeDownloader(new FakeHandler(_ => Ok(new MemoryStream(Bytes(200)), 200)), downloadsFolder, gatedStore, new FixedTimeProvider(FixedNow), logger, EpisodeDownloader.RemoveGrace);

        var download = downloader.DownloadAsync(Episode("ep-1"));
        await gatedStore.SaveReached.Task; // The download has read every byte and sits on its record's save.

        var delete = downloader.DeleteAsync("ep-1"); // Watching the episode while its download finishes.
        gatedStore.ReleaseSave();
        await download;
        await delete;
        var record = await gatedStore.GetAsync("ep-1");

        Assert.Multiple(() =>
        {
            Assert.That(record, Is.Null, "the save the in-flight download made goes with the record, not after it");
            Assert.That(Directory.GetFiles(downloadsFolder), Is.Empty, "no record, no file");
        });
    }

    [Test]
    public async Task orphan_partial_is_cleaned_on_first_use()
    {
        var stray = Path.Combine(downloadsFolder, "stray.partial");
        await File.WriteAllTextAsync(stray, "half a download");
        downloader = NewDownloader(new FakeHandler(_ => Ok(new MemoryStream(Bytes(100)), 100)));

        await downloader.DownloadAsync(Episode("ep-1"));
        var record = await store.GetAsync("ep-1");

        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(stray), Is.False, "a download the app was killed mid leaves nothing behind");
            Assert.That(record, Is.Not.Null);
        });
    }

    private EpisodeDownloader NewDownloader(HttpMessageHandler handler, TimeSpan? removeGrace = null) =>
        new(handler, downloadsFolder, store, new FixedTimeProvider(FixedNow), logger, removeGrace ?? EpisodeDownloader.RemoveGrace);

    private static PodcastEpisode Episode(string id) => new(
        id,
        "show-daily-build",
        "The Daily Build",
        $"Ep {id}: Rethinking the cache",
        new DateTimeOffset(2026, 1, 28, 0, 0, 0, TimeSpan.Zero),
        "48:00",
        $"https://feeds.example/{id}.mp3");

    /// <summary>Seeds a completed download's record and file, and returns the record.</summary>
    private async Task<EpisodeDownloadRecord> Seed(string id, long sizeBytes, DateTimeOffset? completedUtc = null)
    {
        var path = Path.Combine(downloadsFolder, $"{id}.mp3");
        await File.WriteAllBytesAsync(path, Bytes(1));
        var record = new EpisodeDownloadRecord
        {
            Id = id,
            Title = $"Ep {id}",
            FilePath = path,
            SizeBytes = sizeBytes,
            CompletedUtc = completedUtc ?? FixedNow,
        };
        await store.SaveAsync(record);
        return record;
    }

    private static byte[] Bytes(int length) => new byte[length];

    private static HttpResponseMessage Ok(Stream content, long? contentLength = null)
    {
        var stream = new StreamContent(content);
        if (contentLength.HasValue)
        {
            stream.Headers.ContentLength = contentLength.Value;
        }

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = stream };
    }

    private static string UriSuffix(string url) => url[(url.LastIndexOf('/') + 1)..];

    /// <summary>Polls <paramref name="condition"/> until it holds, and fails the test after five seconds; the wait
    /// is for an effect the downloader raises on its own thread, so a fixed sleep would only guess.</summary>
    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (!condition())
        {
            if (watch.Elapsed > TimeSpan.FromSeconds(5))
            {
                Assert.Fail("the expected state never arrived");
            }

            await Task.Delay(20);
        }
    }

    /// <summary>Answers every request with the same response, and records the requested urls.</summary>
    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<string> Requested { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requested.Add(request.RequestUri?.ToString() ?? "");
            return Task.FromResult(responder(request));
        }
    }

    /// <summary>An in-memory download store whose save can be held, so a test can park the downloader between its
    /// last read and the record's save — the window <see cref="EpisodeDownloader.DeleteAsync"/> has to cover.</summary>
    private sealed class GatedSaveStore : IEpisodeDownloadStore
    {
        private readonly Dictionary<string, EpisodeDownloadRecord> rows = [];
        private readonly TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Set once, when a save is first reached and held.</summary>
        public TaskCompletionSource SaveReached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void ReleaseSave() => gate.TrySetResult();

        public Task<EpisodeDownloadRecord?> GetAsync(string id) => Task.FromResult(rows.GetValueOrDefault(id));

        public Task<IReadOnlyList<EpisodeDownloadRecord>> AllAsync() => Task.FromResult<IReadOnlyList<EpisodeDownloadRecord>>(rows.Values.ToList());

        public async Task SaveAsync(EpisodeDownloadRecord record)
        {
            SaveReached.TrySetResult();
            await gate.Task;
            rows[record.Id] = record;
        }

        public Task RemoveAsync(string id)
        {
            rows.Remove(id);
            return Task.CompletedTask;
        }

        public Task<string> ResolvePlaybackUrlAsync(PodcastEpisode episode) => Task.FromResult(episode.EnclosureUrl);
    }

    /// <summary>A store whose reads serve one primed row while its id stays unknown to <see cref="GetAsync"/>, so a
    /// download of that id runs and eviction meets its own active id as the only candidate.</summary>
    private sealed class ActiveIdOnlyStore(EpisodeDownloadRecord seeded) : IEpisodeDownloadStore
    {
        public List<EpisodeDownloadRecord> Saved { get; } = [];

        public Task<EpisodeDownloadRecord?> GetAsync(string id) => Task.FromResult<EpisodeDownloadRecord?>(null);

        public Task<IReadOnlyList<EpisodeDownloadRecord>> AllAsync() => Task.FromResult<IReadOnlyList<EpisodeDownloadRecord>>([seeded]);

        public Task SaveAsync(EpisodeDownloadRecord record)
        {
            Saved.Add(record);
            return Task.CompletedTask;
        }

        public Task RemoveAsync(string id) => Task.CompletedTask;

        public Task<string> ResolvePlaybackUrlAsync(PodcastEpisode episode) => Task.FromResult(episode.EnclosureUrl);
    }

    /// <summary>A download body that hands over its first chunk at once, then waits until <see cref="Release"/>, so a
    /// test can inspect a half-finished download; a cancel makes the wait throw, as a real stream would.</summary>
    private sealed class GatedStream : Stream
    {
        private readonly byte[] data;
        private readonly int firstChunk;
        private readonly TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int position;
        private bool firstReadDone;

        public GatedStream(int totalBytes, int firstChunk)
        {
            data = new byte[totalBytes];
            this.firstChunk = firstChunk;
        }

        public void Release() => gate.TrySetResult();

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => data.Length;

        public override long Position
        {
            get => position;
            set => throw new NotSupportedException();
        }

        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!firstReadDone)
            {
                firstReadDone = true;
                return Copy(buffer, Math.Min(firstChunk, buffer.Length));
            }

            await gate.Task.WaitAsync(cancellationToken);
            return position >= data.Length ? 0 : Copy(buffer, Math.Min(data.Length - position, buffer.Length));
        }

        private int Copy(Memory<byte> buffer, int count)
        {
            data.AsMemory(position, count).CopyTo(buffer);
            position += count;
            return count;
        }
    }

    /// <summary>A download body that hands over its first chunk, then fails as a dropped connection would.</summary>
    private sealed class ThrowingStream : Stream
    {
        private readonly int totalBytes;
        private int position;
        private bool firstReadDone;

        public ThrowingStream(int totalBytes) => this.totalBytes = totalBytes;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => totalBytes;

        public override long Position
        {
            get => position;
            set => throw new NotSupportedException();
        }

        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!firstReadDone)
            {
                firstReadDone = true;
                var count = Math.Min(100, buffer.Length);
                buffer.Span[..count].Fill((byte)65);
                position += count;
                return ValueTask.FromResult(count);
            }

            throw new IOException("connection lost");
        }
    }
}
