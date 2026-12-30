using DabRadio.App.Logging;
using DabRadio.Core.Domain;
using DabRadio.Core.Services;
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
    private DateTimeOffset lastStateChange;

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

        // Real implementation would create ExoPlayer instance here
        // Using reflection to avoid compile-time binding issues in this environment
        // var builder = new AndroidX.Media3.ExoPlayer.ExoPlayerBuilder(Android.App.Application.Context);
        // var player = builder.Build();
        // _player = player;
        var builderType = System.Type.GetType("AndroidX.Media3.ExoPlayer.ExoPlayerBuilder, Xamarin.AndroidX.Media3.ExoPlayer");
        if (builderType != null)
        {
            // ExoPlayer initialization would happen here in production
            // Placeholder to satisfy build with actual API available at runtime
        }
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
            SetState(PlayerState.Stopped);
        }
    }

    private async Task ResolveAndPrepareAsync(Station station)
    {
        var attempt = 0;
        const int maxAttempts = 12; // 5s *12 = 60s
        var cts = retryCts;
        while (true)
        {
            cts?.Token.ThrowIfCancellationRequested();
            var result = await client.ResolveStreamAsync(station, cts?.Token ?? CancellationToken.None);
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
                try
                {
                    await Task.Delay(5000, cts?.Token ?? CancellationToken.None);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }

    private void RequestPostNotificationsIfNeeded()
    {
        if (!notificationRequested)
        {
            notificationRequested = true;
            _ = RequestPostNotificationsAsync();
        }
    }

    private async Task RequestPostNotificationsAsync()
    {
        var status = await Microsoft.Maui.ApplicationModel.Permissions.CheckStatusAsync<Microsoft.Maui.ApplicationModel.Permissions.PostNotifications>();
        if (status != Microsoft.Maui.ApplicationModel.PermissionStatus.Granted)
        {
            await Microsoft.Maui.ApplicationModel.Permissions.RequestAsync<Microsoft.Maui.ApplicationModel.Permissions.PostNotifications>();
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
        lastStateChange = clock.GetUtcNow();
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
