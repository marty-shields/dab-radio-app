using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using Microsoft.Extensions.Logging;

namespace DabRadio.Core.Services;

/// <summary>
/// Saves the playing episode's position on a loop and marks it watched once it reaches its end, which deletes the
/// episode's download at once; the loop runs for the app's lifetime and <see cref="Dispose"/> stops it. A failed
/// tick never stops the loop: it logs and the next tick runs; a store failure logs inside the store and behaves as
/// "no data".
/// </summary>
public sealed partial class EpisodeProgressTracker : IDisposable
{
    /// <summary>How often the loop saves the playing episode's position.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

    private readonly IStationPlayer player;
    private readonly IEpisodeProgressStore store;
    private readonly IEpisodeDownloader downloader;
    private readonly ILogger<EpisodeProgressTracker> logger;
    private readonly TimeSpan interval;
    private readonly CancellationTokenSource cancellation = new();

    public EpisodeProgressTracker(IStationPlayer player, IEpisodeProgressStore store, IEpisodeDownloader downloader, ILogger<EpisodeProgressTracker> logger)
        : this(player, store, downloader, logger, Interval)
    {
    }

    /// <param name="interval">How often the loop ticks; the app uses <see cref="Interval"/>, tests use a short one.</param>
    internal EpisodeProgressTracker(IStationPlayer player, IEpisodeProgressStore store, IEpisodeDownloader downloader, ILogger<EpisodeProgressTracker> logger, TimeSpan interval)
    {
        this.player = player;
        this.store = store;
        this.downloader = downloader;
        this.logger = logger;
        this.interval = interval;
        _ = Task.Run(() => RunAsync(cancellation.Token));
    }

    /// <summary>One pass of the loop: the playing episode is saved, or marked watched at its end — and its download
    /// deleted; nothing happens when no episode plays — no save, no flush, no watch.</summary>
    public async Task TickAsync()
    {
        if (player.State != PlayerState.Playing || player.CurrentEpisode is not { } episode)
        {
            return;
        }

        var position = player.Position;
        var duration = player.Duration;
        if (duration is { } length && EpisodeProgress.IsComplete(position.TotalSeconds, length.TotalSeconds))
        {
            await store.MarkWatchedAsync(episode);
            await downloader.DeleteAsync(episode.Id); // Watching frees the download at once; watched and downloaded never coexist.
            Log.MarkedWatched(logger, episode.Id);
        }
        else if (position > TimeSpan.Zero)
        {
            await store.SaveProgressAsync(episode, position, duration ?? TimeSpan.Zero);
            Log.Saved(logger, episode.Id, position.TotalSeconds);
        }
    }

    private async Task RunAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(interval);
        try
        {
            while (await timer.WaitForNextTickAsync(token))
            {
                try
                {
                    await TickAsync();
                }
                catch (Exception ex)
                {
                    // A released player or an unexpected failure must not kill the loop silently; log it and tick again.
                    Log.TickFailed(logger, ex.Message);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Disposed: the app is shutting down.
        }
    }

    public void Dispose() => cancellation.Cancel();

    private static partial class Log
    {
        [LoggerMessage((int)CoreEvent.EpisodeProgressSaved, LogLevel.Debug, "Episode progress saved for {EpisodeId} at {PositionSeconds:F0}s")]
        public static partial void Saved(ILogger logger, string episodeId, double positionSeconds);

        [LoggerMessage((int)CoreEvent.EpisodeProgressMarkedWatched, LogLevel.Information, "Episode marked watched: {EpisodeId}")]
        public static partial void MarkedWatched(ILogger logger, string episodeId);

        [LoggerMessage((int)CoreEvent.EpisodeProgressTickFailed, LogLevel.Warning, "Episode progress tick failed: {Reason}")]
        public static partial void TickFailed(ILogger logger, string reason);
    }
}
