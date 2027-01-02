using System.Security.Cryptography;
using System.Text;
using DabRadio.Core.Data;
using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using Microsoft.Extensions.Logging;

namespace DabRadio.Core.Services;

/// <summary>
/// <see cref="IEpisodeDownloader"/> over <see cref="HttpClient"/>: one download at a time, the rest queued in request
/// order. A failure or a cancel deletes the partial file; a completed download saves its record, then evicts the
/// oldest downloads until the total fits the cap. Orphan partial files — a download the app was killed mid — are
/// cleaned on first use.
/// </summary>
public sealed partial class EpisodeDownloader : IEpisodeDownloader, IDisposable
{
    /// <summary>The downloads cap in bytes: an episode at or above it is refused, and a completing download evicts
    /// oldest-first until the total is at or below it.</summary>
    public const long MaxBytes = 1_000_000_000;

    /// <summary>How long a removed episode's file stays on disk for the Undo snackbar before it is deleted.</summary>
    public static readonly TimeSpan RemoveGrace = TimeSpan.FromSeconds(10);

    /// <summary>The named client the app's registration configures; the factory pool resolves it by this name.</summary>
    public const string HttpClientName = "episode-downloader";

    /// <summary>The read buffer for the download stream.</summary>
    private const int BufferSize = 81_920;

    /// <summary>The file system's file-name limit in bytes; a longer name becomes the id's hash.</summary>
    private const int MaxNameBytes = 255;

    private readonly string downloadsDirectory;
    private readonly IEpisodeDownloadStore store;
    private readonly TimeProvider clock;
    private readonly ILogger<EpisodeDownloader> logger;
    private readonly HttpClient http;
    private readonly TimeSpan removeGrace;
    private readonly object sync = new();

    // How the five public methods move an episode between the three collections:
    // queue — DownloadAsync appends, the pump takes the head, CancelAsync drops a queued entry.
    // waiting — the caller's completion: DownloadAsync adds, Complete resolves, CancelAsync marks a
    // queued one Cancelled, DeleteAsync awaits the in-flight one.
    // pendingRemovals — a file held for Undo: RemoveAsync adds, UndoRemoveAsync takes back,
    // DownloadAsync supersedes (cancels the deferred delete), DeleteAfterGraceAsync deletes only
    // while still held.
    private readonly List<PodcastEpisode> queue = [];
    private readonly Dictionary<string, TaskCompletionSource<ReadResult<EpisodeDownloadResult>>> waiting = new();
    private readonly Dictionary<string, PendingRemoval> pendingRemovals = new();
    private bool pumpRunning;
    private string? activeId;
    private int? percent;
    private CancellationTokenSource? activeCancellation;
    private bool orphansCleaned;

    /// <summary>Builds the downloader over an HttpClient the app's registration configures; its connection
    /// comes from the shared factory pool.</summary>
    public EpisodeDownloader(HttpClient http, string downloadsDirectory, IEpisodeDownloadStore store, TimeProvider clock, ILogger<EpisodeDownloader> logger)
    {
        this.http = http;
        this.downloadsDirectory = downloadsDirectory;
        this.store = store;
        this.clock = clock;
        this.logger = logger;
    }

    /// <param name="handler">The download transport; tests swap in a fake, the app uses the default handler.</param>
    /// <param name="removeGrace">How long a removed file stays for Undo; the app uses <see cref="RemoveGrace"/>, tests a short one.</param>
    internal EpisodeDownloader(HttpMessageHandler handler, string downloadsDirectory, IEpisodeDownloadStore store, TimeProvider clock, ILogger<EpisodeDownloader> logger, TimeSpan removeGrace)
        : this(new HttpClient(handler), downloadsDirectory, store, clock, logger)
    {
        this.removeGrace = removeGrace;
        // The 100 s default would time an episode's whole body, not just its headers, so a long one would fail
        // mid-stream; progress rides callbacks and a stalled download stays user-cancellable, so none applies.
        http.Timeout = Timeout.InfiniteTimeSpan;
    }

    /// <inheritdoc />
    public string? ActiveId
    {
        get
        {
            lock (sync)
            {
                return activeId;
            }
        }
    }

    /// <inheritdoc />
    public int? Percent
    {
        get
        {
            lock (sync)
            {
                return percent;
            }
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<string> QueuedIds
    {
        get
        {
            lock (sync)
            {
                return queue.Select(e => e.Id).ToArray();
            }
        }
    }

    /// <inheritdoc />
    public event Action? StateChanged;

    /// <inheritdoc />
    public event Action<EpisodeDownloadRecord>? Evicted;

    /// <inheritdoc />
    public async Task<ReadResult<EpisodeDownloadResult>> DownloadAsync(PodcastEpisode episode)
    {
        if (await store.GetAsync(episode.Id) is not null)
        {
            return new ReadResult<EpisodeDownloadResult>(EpisodeDownloadResult.Completed);
        }

        Task<ReadResult<EpisodeDownloadResult>> download;
        CancellationTokenSource? supersededRemoval = null;
        lock (sync)
        {
            // A re-download inside the Undo window takes the file back, so the deferred delete that would unlink it
            // stops here rather than deleting the file this download is writing.
            if (pendingRemovals.Remove(episode.Id, out var superseded))
            {
                supersededRemoval = superseded.Cancellation;
            }

            if (waiting.TryGetValue(episode.Id, out var existing))
            {
                download = existing.Task;
            }
            else
            {
                var completion = new TaskCompletionSource<ReadResult<EpisodeDownloadResult>>(TaskCreationOptions.RunContinuationsAsynchronously);
                waiting[episode.Id] = completion;
                queue.Add(episode);
                StartPump();
                download = completion.Task;
            }
        }

        supersededRemoval?.Cancel();
        return await download;
    }

    /// <inheritdoc />
    public Task CancelAsync(string episodeId)
    {
        lock (sync)
        {
            if (activeId == episodeId)
            {
                activeCancellation?.Cancel();
                return Task.CompletedTask;
            }

            var index = queue.FindIndex(e => e.Id == episodeId);
            if (index >= 0)
            {
                queue.RemoveAt(index);
                if (waiting.Remove(episodeId, out var completion))
                {
                    completion.TrySetResult(new ReadResult<EpisodeDownloadResult>(EpisodeDownloadResult.Cancelled));
                }
            }
        }

        StateChanged?.Invoke();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task RemoveAsync(string episodeId)
    {
        var record = await store.GetAsync(episodeId);
        if (record is null)
        {
            return;
        }

        await store.RemoveAsync(episodeId);
        var removal = new CancellationTokenSource();
        lock (sync)
        {
            pendingRemovals[episodeId] = new PendingRemoval(record, removal);
        }

        _ = DeleteAfterGraceAsync(record.FilePath, episodeId, removal.Token);
    }

    /// <inheritdoc />
    public async Task UndoRemoveAsync(string episodeId)
    {
        EpisodeDownloadRecord? record = null;
        CancellationTokenSource? cancellation = null;
        lock (sync)
        {
            if (pendingRemovals.TryGetValue(episodeId, out var pending))
            {
                pendingRemovals.Remove(episodeId);
                record = pending.Record;
                cancellation = pending.Cancellation;
            }
        }

        if (record is null)
        {
            return;
        }

        cancellation!.Cancel();
        await store.SaveAsync(record);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(string episodeId)
    {
        await CancelAsync(episodeId);
        Task<ReadResult<EpisodeDownloadResult>>? inFlight = null;
        CancellationTokenSource? removal = null;
        lock (sync)
        {
            if (waiting.TryGetValue(episodeId, out var completion))
            {
                inFlight = completion.Task;
            }

            if (pendingRemovals.TryGetValue(episodeId, out var pending))
            {
                removal = pending.Cancellation;
                pendingRemovals.Remove(episodeId);
            }
        }

        removal?.Cancel();
        if (inFlight is not null)
        {
            // The download can sit between its last read and its record's save; waiting for it — bounded by the
            // cancellation above — keeps that save from landing after the record goes and recreating it.
            await inFlight;
        }

        var record = await store.GetAsync(episodeId);
        await store.RemoveAsync(episodeId);
        if (record is not null)
        {
            TryDeleteFile(record.FilePath);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (sync)
        {
            activeCancellation?.Cancel();
            foreach (var pending in pendingRemovals.Values)
            {
                pending.Cancellation.Cancel();
            }
        }

        http.Dispose();
    }

    /// <summary>Starts the pump when none runs; the flag clears in the pump's own empty-queue section, under the
    /// same lock the queue is added to, so an item added just after the pump's last check always gets a pump.</summary>
    private void StartPump()
    {
        if (pumpRunning)
        {
            return;
        }

        pumpRunning = true;
        _ = Task.Run(RunPumpAsync);
    }

    private async Task RunPumpAsync()
    {
        await CleanOrphansAsync();
        while (true)
        {
            PodcastEpisode episode;
            CancellationToken token;
            lock (sync)
            {
                if (queue.Count == 0)
                {
                    pumpRunning = false;
                    return;
                }

                episode = queue[0];
                queue.RemoveAt(0);
                activeId = episode.Id;
                percent = null;
                activeCancellation = new CancellationTokenSource();
                token = activeCancellation.Token;
            }

            StateChanged?.Invoke();
            Log.Started(logger, episode.Id);
            Complete(episode.Id, await DownloadOneAsync(episode, token));

            lock (sync)
            {
                activeId = null;
                percent = null;
                activeCancellation?.Dispose();
                activeCancellation = null;
            }

            StateChanged?.Invoke();
        }
    }

    private async Task<ReadResult<EpisodeDownloadResult>> DownloadOneAsync(PodcastEpisode episode, CancellationToken token)
    {
        var path = FilePathFor(episode);
        try
        {
            using var response = await http.GetAsync(episode.EnclosureUrl, HttpCompletionOption.ResponseHeadersRead, token);
            response.EnsureSuccessStatusCode();

            var total = response.Content.Headers.ContentLength;
            if (total >= MaxBytes)
            {
                return new ReadResult<EpisodeDownloadResult>(EpisodeDownloadResult.TooLarge);
            }

            long received = 0;
            long loggedMegabytes = 0;
            await using (var output = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            await using (var input = await response.Content.ReadAsStreamAsync(token))
            {
                var buffer = new byte[BufferSize];
                int read;
                while ((read = await input.ReadAsync(buffer, token)) > 0)
                {
                    received += read;
                    if (received >= MaxBytes)
                    {
                        TryDeleteFile(path);
                        Log.Failed(logger, episode.Id, "the download reached the size cap");
                        return new ReadResult<EpisodeDownloadResult>(EpisodeDownloadResult.TooLarge);
                    }

                    await output.WriteAsync(buffer.AsMemory(0, read), token);
                    ReportProgress(received, total);
                    var megabytes = received / (1024 * 1024);
                    if (megabytes > loggedMegabytes)
                    {
                        loggedMegabytes = megabytes;
                        Log.Progress(logger, episode.Id, received);
                    }
                }
            }

            await store.SaveAsync(new EpisodeDownloadRecord
            {
                Id = episode.Id,
                Title = episode.Title,
                FilePath = path,
                SizeBytes = received,
                CompletedUtc = clock.GetUtcNow(),
            });
            Log.Completed(logger, episode.Id, received);
            await EvictToFitAsync();
            return new ReadResult<EpisodeDownloadResult>(EpisodeDownloadResult.Completed);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            TryDeleteFile(path);
            return new ReadResult<EpisodeDownloadResult>(EpisodeDownloadResult.Cancelled);
        }
        catch (Exception ex)
        {
            TryDeleteFile(path);
            Log.Failed(logger, episode.Id, ex.Message);
            return new ReadFailed(ex.Message);
        }
    }

    private async Task EvictToFitAsync()
    {
        var records = (await store.AllAsync()).ToList();
        var total = records.Sum(r => r.SizeBytes);
        while (total > MaxBytes)
        {
            string? active;
            lock (sync)
            {
                active = activeId;
            }

            var victim = records.Where(r => r.Id != active)
                .OrderBy(r => r.CompletedUtc)
                .ThenBy(r => r.Id)
                .FirstOrDefault();
            if (victim is null)
            {
                return;
            }

            records.Remove(victim);
            total -= victim.SizeBytes;
            TryDeleteFile(victim.FilePath);
            await store.RemoveAsync(victim.Id);
            Log.Evicted(logger, victim.Id, victim.Title);
            Evicted?.Invoke(victim);
        }
    }

    /// <summary>Deletes partial files no record knows about — a download the app was killed mid — once per process,
    /// skipping files a deferred remove is still holding for Undo.</summary>
    private async Task CleanOrphansAsync()
    {
        lock (sync)
        {
            if (orphansCleaned)
            {
                return;
            }

            orphansCleaned = true;
        }

        try
        {
            Directory.CreateDirectory(downloadsDirectory);
            var records = await store.AllAsync();
            var known = records.Select(r => r.FilePath).ToHashSet(StringComparer.Ordinal);
            lock (sync)
            {
                foreach (var pending in pendingRemovals.Values)
                {
                    known.Add(pending.Record.FilePath);
                }
            }

            foreach (var file in Directory.GetFiles(downloadsDirectory))
            {
                if (!known.Contains(file))
                {
                    TryDeleteFile(file);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Failed(logger, "", $"the downloads folder could not be cleaned: {ex.Message}");
        }
    }

    private void ReportProgress(long received, long? total)
    {
        int? next = total is > 0 ? (int)(received * 100 / total.Value) : null;
        lock (sync)
        {
            if (next == percent)
            {
                return;
            }

            percent = next;
        }

        StateChanged?.Invoke();
    }

    private async Task DeleteAfterGraceAsync(string path, string episodeId, CancellationToken token)
    {
        try
        {
            await Task.Delay(removeGrace, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        lock (sync)
        {
            // An undo or a re-download cleared the entry: the file is restored or being written again, not this
            // remove's to delete.
            if (!pendingRemovals.Remove(episodeId))
            {
                return;
            }
        }

        TryDeleteFile(path);
    }

    private void Complete(string episodeId, ReadResult<EpisodeDownloadResult> result)
    {
        TaskCompletionSource<ReadResult<EpisodeDownloadResult>>? completion;
        lock (sync)
        {
            waiting.Remove(episodeId, out completion);
        }

        completion?.TrySetResult(result);
    }

    private string FilePathFor(PodcastEpisode episode)
    {
        var extension = ExtensionFor(episode);
        var name = string.Concat(episode.Id.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        if (Encoding.UTF8.GetByteCount(name + extension) > MaxNameBytes)
        {
            // An id without a guid is the enclosure url, and signed urls routinely outgrow the file system's
            // limit; the hash of the id keeps one stable name that always fits.
            name = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(episode.Id))).ToLowerInvariant();
        }

        return Path.Combine(downloadsDirectory, name + extension);
    }

    private static string ExtensionFor(PodcastEpisode episode)
    {
        if (Uri.TryCreate(episode.EnclosureUrl, UriKind.Absolute, out var uri))
        {
            var extension = Path.GetExtension(uri.AbsolutePath);
            if (extension.Length is > 1 and <= 5 && extension[1..].All(char.IsLetterOrDigit))
            {
                return extension.ToLowerInvariant();
            }
        }

        return ".mp3";
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // The file is gone or locked; nothing else to do — a stale file is cleaned as an orphan on next use.
        }
    }

    private sealed record PendingRemoval(EpisodeDownloadRecord Record, CancellationTokenSource Cancellation);

    private static partial class Log
    {
        [LoggerMessage((int)CoreEvent.DownloadStarted, LogLevel.Debug, "Download started: {EpisodeId}")]
        public static partial void Started(ILogger logger, string episodeId);

        [LoggerMessage((int)CoreEvent.DownloadProgress, LogLevel.Debug, "Download progress: {EpisodeId} {BytesReceived} bytes")]
        public static partial void Progress(ILogger logger, string episodeId, long bytesReceived);

        [LoggerMessage((int)CoreEvent.DownloadCompleted, LogLevel.Information, "Download completed: {EpisodeId} ({SizeBytes} bytes)")]
        public static partial void Completed(ILogger logger, string episodeId, long sizeBytes);

        [LoggerMessage((int)CoreEvent.DownloadFailed, LogLevel.Warning, "Download failed: {EpisodeId}: {Reason}")]
        public static partial void Failed(ILogger logger, string episodeId, string reason);

        [LoggerMessage((int)CoreEvent.DownloadEvicted, LogLevel.Information, "Download evicted for space: {EpisodeId} ({Title})")]
        public static partial void Evicted(ILogger logger, string episodeId, string title);
    }
}
