using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using Microsoft.Extensions.Logging;

namespace DabRadio.Core.Services;

/// <summary>
/// Saves the playing episode's position on a loop and marks it watched once it reaches its end, which deletes the
/// episode's download at once; the loop runs for the app's lifetime and <see cref="Dispose"/> stops it. Whenever
/// playback leaves Playing — a pause, a stop, a switch away — the tracked episode's position is saved at once too,
/// position-only: a state-change save never marks watched and never overwrites a watched row. A failed tick never
/// stops the loop: it logs and the next tick runs; a store failure logs inside the store and behaves as "no data".
/// </summary>
public sealed partial class EpisodeProgressTracker : IDisposable
{
    /// <summary>How often the loop saves the playing episode's position.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    private readonly IStationPlayer player;
    private readonly IEpisodeProgressStore store;
    private readonly IEpisodeDownloader downloader;
    private readonly ILogger<EpisodeProgressTracker> logger;
    private readonly TimeSpan interval;
    private readonly CancellationTokenSource cancellation = new();

    /// <summary>The episode the player's cached <see cref="IStationPlayer.Position"/> belongs to; on a real switch
    /// the event fires with the new episode already set, so the tracker cannot read it from the player at that moment.</summary>
    private PodcastEpisode? tracked;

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
        player.StateChanged += OnStateChanged;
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

        tracked = episode;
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

    /// <summary>Fires on every player state change: playback leaving Playing saves the tracked episode's place at
    /// once (a pause, a stop, a switch to a station), and an episode switch saves the old episode before tracking
    /// the new one. Fire-and-forget: it must not block the player's thread, and neither the store read nor the
    /// save throws — a failure logs inside the store and behaves as "no data". A duplicate save alongside a tick is
    /// harmless: the store replaces the row at the same position.</summary>
    private void OnStateChanged()
    {
        if (player.State != PlayerState.Playing)
        {
            if (tracked is { } episode)
            {
                _ = SaveUnlessWatchedAsync(episode);
                tracked = null;
            }

            return;
        }

        if (player.CurrentEpisode is not { } current)
        {
            return;
        }

        if (tracked is { } old && old.Id != current.Id)
        {
            _ = SaveUnlessWatchedAsync(old);
        }

        tracked = current;
    }

    /// <summary>Position-only save of <paramref name="episode"/> at the player's cached position: skipped at a zero
    /// position and over a watched row, which keeps no position. Never marks watched, never deletes a download,
    /// never runs the completion check — that stays the playing tick's job.</summary>
    private async Task SaveUnlessWatchedAsync(PodcastEpisode episode)
    {
        var position = player.Position;
        if (position <= TimeSpan.Zero)
        {
            return;
        }

        var row = await store.GetAsync(episode.Id);
        if (row is { Watched: true })
        {
            return;
        }

        await store.SaveProgressAsync(episode, position, player.Duration ?? TimeSpan.Zero);
        Log.Saved(logger, episode.Id, position.TotalSeconds);
    }

    public void Dispose()
    {
        player.StateChanged -= OnStateChanged;
        cancellation.Cancel();
    }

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
