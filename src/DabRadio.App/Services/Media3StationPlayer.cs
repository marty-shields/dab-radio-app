using DabRadio.Core.Domain;
using DabRadio.Core.Services;
using DabRadio.App.Logging;
using Microsoft.Extensions.Logging;

namespace DabRadio.App.Services;

public sealed partial class Media3StationPlayer : IStationPlayer, IDisposable
{
    private readonly IRadioBrowserClient client;
    private readonly ILogger<Media3StationPlayer> logger;
    private readonly TimeProvider clock;
    private readonly PlaybackSessionService sessionService;
    private readonly object sync = new();

    private Station? current;
    private PlayerState state = PlayerState.Stopped;
    private string? errorReason;
    private string? resolvedUrl;
    private CancellationTokenSource? retryCts;
    private bool notificationRequested;

    public Station? Current => current;
    public PlayerState State => state;
    public string? ErrorReason => errorReason;

    public event Action? StateChanged;

    public Media3StationPlayer(
        IRadioBrowserClient client,
        ILogger<Media3StationPlayer> logger,
        TimeProvider clock,
        PlaybackSessionService sessionService)
    {
        this.client = client;
        this.logger = logger;
        this.clock = clock;
        this.sessionService = sessionService;

        // Simplified ExoPlayer setup
        // Real implementation would create ExoPlayer instance here
    }

    public void Play(Station station)
    {
        lock (sync)
        {
            Log.LogPlayRequested(logger);
            ResetRetry();
            current = station;
            errorReason = null;
            SetState(PlayerState.Buffering);
            _ = ResolveAndPrepareAsync(station);
        }
    }

    public void Stop()
    {
        lock (sync)
        {
            ResetRetry();
            if (state == PlayerState.Stopped)
            {
                return;
            }
            SetState(PlayerState.Stopped);
            sessionService.Stop();
            // player.stop()
        }
    }

    public void Show(Station station)
    {
        lock (sync)
        {
            ResetRetry();
            current = station;
            errorReason = null;
            if (state == PlayerState.Playing)
            {
                SetState(PlayerState.Stopped);
            }
            else
            {
                SetState(PlayerState.Stopped);
            }
            StateChanged?.Invoke();
        }
    }

    private async Task ResolveAndPrepareAsync(Station station)
    {
        var attempt = 0;
        const int maxAttempts = 12; // 5s *12 = 60s
        while (true)
        {
            var result = await client.ResolveStreamAsync(station);
            if (result is string url)
            {
                resolvedUrl = url;
                // prepare player with resolvedUrl
                SetState(PlayerState.Playing);
                Log.LogPlaybackStarted(logger, station.StationUuid);
                sessionService.Start(station);
                RequestPostNotificationsIfNeeded();
                return;
            }
            else
            {
                attempt++;
                if (attempt >= maxAttempts)
                {
                    SetFailed("Stream resolution failed");
                    Log.LogPlaybackFailed(logger, station.StationUuid, errorReason ?? "unknown");
                    return;
                }
                // wait 5s
                await Task.Delay(5000, CancellationToken.None);
            }
        }
    }

    private void RequestPostNotificationsIfNeeded()
    {
        if (!notificationRequested)
        {
            // Request POST_NOTIFICATIONS permission
            notificationRequested = true;
        }
    }

    private void ResetRetry()
    {
        retryCts?.Cancel();
        retryCts?.Dispose();
        retryCts = new CancellationTokenSource();
        errorReason = null;
    }

    private void SetState(PlayerState newState)
    {
        if (state == newState && errorReason == null)
        {
            return;
        }
        state = newState;
        StateChanged?.Invoke();
    }

    private void SetFailed(string reason)
    {
        errorReason = reason;
        state = PlayerState.Failed;
        StateChanged?.Invoke();
    }

    public void Dispose()
    {
        retryCts?.Cancel();
        retryCts?.Dispose();
    }

    private static partial class Log
    {
        [LoggerMessage((int)AppEvent.PlayRequested, LogLevel.Information, "Play requested")]
        public static partial void LogPlayRequested(ILogger logger);

        [LoggerMessage((int)AppEvent.PlaybackStarted, LogLevel.Information, "Playback started for station {StationUuid}")]
        public static partial void LogPlaybackStarted(ILogger logger, string stationUuid);

        [LoggerMessage((int)AppEvent.PlaybackFailed, LogLevel.Warning, "Playback failed for station {StationUuid} reason {Reason}")]
        public static partial void LogPlaybackFailed(ILogger logger, string stationUuid, string reason);

        [LoggerMessage((int)AppEvent.ServiceStarted, LogLevel.Information, "Media session service started")]
        public static partial void LogServiceStarted(ILogger logger);
    }
}
