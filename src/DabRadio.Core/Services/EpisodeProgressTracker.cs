using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using Microsoft.Extensions.Logging;

namespace DabRadio.Core.Services;

/// <summary>
/// Saves the playing episode's position every <see cref="Interval"/> and marks it watched once it reaches its end;
/// the loop runs for the app's lifetime and <see cref="Dispose"/> stops it. A store failure never stops the loop:
/// the store logs it and behaves as "no data".
/// </summary>
public sealed partial class EpisodeProgressTracker : IDisposable
{
    /// <summary>How often the loop saves the playing episode's position.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

    private readonly IStationPlayer player;
    private readonly IEpisodeProgressStore store;
    private readonly ILogger<EpisodeProgressTracker> logger;
    private readonly CancellationTokenSource cancellation = new();

    public EpisodeProgressTracker(IStationPlayer player, IEpisodeProgressStore store, ILogger<EpisodeProgressTracker> logger)
    {
        this.player = player;
        this.store = store;
        this.logger = logger;
        _ = Task.Run(() => RunAsync(cancellation.Token));
    }

    /// <summary>One pass of the loop: the playing episode is saved, or marked watched at its end; nothing happens
    /// when no episode plays — no save, no flush, no watch.</summary>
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
        using var timer = new PeriodicTimer(Interval);
        try
        {
            while (await timer.WaitForNextTickAsync(token))
            {
                await TickAsync();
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
    }
}
