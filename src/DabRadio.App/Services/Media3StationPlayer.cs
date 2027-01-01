using Android.Content;
using Android.Media;
using AndroidX.Media3.Common;
using AndroidX.Media3.ExoPlayer;
using DabRadio.App.Logging;
using DabRadio.Core.Domain;
using DabRadio.Core.Services;
using Microsoft.Extensions.Logging;
using MediaMetadata = AndroidX.Media3.Common.MediaMetadata;

namespace DabRadio.App.Services;

/// <summary>
/// <see cref="IStationPlayer"/> on Media3 ExoPlayer: one player app-wide, so starting an episode stops the
/// radio and vice versa. It resolves the stream URL per station play and plays episodes local-first — their
/// downloaded file when one exists, else the enclosure — with audio focus, and retries resolve or playback
/// failures every five seconds for up to a minute before showing the error.
/// </summary>
public sealed partial class Media3StationPlayer : IStationPlayer, IDisposable
{
    private readonly IRadioBrowserClient client;
    private readonly IEpisodeDownloadStore downloads;
    private readonly LastPlayTargetStore lastTarget;
    private readonly ILogger<Media3StationPlayer> logger;
    private readonly PlaybackStateMachine machine;
    private readonly object sync = new();

    // Media3's Player.STATE_* values, the ones ExoPlayer reports through OnPlayerStateChanged.
    private const int StateBuffering = 1;
    private const int StateReady = 2;

    // A live stream buffers for seconds, not minutes; silence this long means the stream stalled and ExoPlayer will not say so.
    private const int BufferingWatchdogSeconds = 30;

    // Media3 throws IllegalStateException when a Player is touched off the thread it was built on, and the
    // progress tracker ticks on its own thread, so the main looper refreshes a cache of the position and
    // duration while the player lives; Position and Duration read the cache from any thread and Seek posts
    // the seek to the looper.
    private const long PositionCacheIntervalMs = 500;

    private IExoPlayer? player;
    private PlaybackListener? listener;
    private AudioManager? audio;
    private AudioFocusRequestClass? focusRequest;
    private FocusListener? focusListener;
    private CancellationTokenSource? retryCts;
    private CancellationTokenSource? watchdogCts;
    private bool notificationRequested;
    private Android.OS.Handler? positionHandler;
    private PositionCacheRunnable? positionRunnable;
    private long cachedPositionMs;
    private long cachedDurationMs;

    public Media3StationPlayer(IRadioBrowserClient client, IEpisodeDownloadStore downloads, LastPlayTargetStore lastTarget, ILogger<Media3StationPlayer> logger)
    {
        this.client = client;
        this.downloads = downloads;
        this.lastTarget = lastTarget;
        this.logger = logger;
        machine = new PlaybackStateMachine();
        machine.StateChanged += OnMachineStateChanged;
    }

    public Station? Current { get; private set; }

    public PodcastEpisode? CurrentEpisode { get; private set; }

    public PlayerState State => machine.State;

    public string? ErrorReason => machine.ErrorReason;

    public event Action? StateChanged;

    public event Action? PositionChanged;

    /// <summary>The live player the media session wraps, or null before the first play.</summary>
    internal IExoPlayer? NativePlayer
    {
        get { lock (sync) { return player; } }
    }

    // The cache lags the player by at most one refresh interval (PositionCacheIntervalMs); it is 0 before an
    // episode loads, as the interface promises.
    public TimeSpan Position => TimeSpan.FromMilliseconds(Volatile.Read(ref cachedPositionMs));

    /// <summary>ExoPlayer reports <c>C.TIME_UNSET</c>, a negative value, when the duration is unknown (a live stream or before prepare).</summary>
    public TimeSpan? Duration
    {
        get
        {
            var duration = Volatile.Read(ref cachedDurationMs);
            return duration > 0 ? TimeSpan.FromMilliseconds(duration) : null;
        }
    }

    public void Seek(TimeSpan position)
    {
        var handler = positionHandler;
        if (handler is null)
        {
            return;
        }

        _ = handler.Post(new SeekRunnable(this, (long)position.TotalMilliseconds));
    }

    public void Play(Station station)
    {
        Log.LogPlayRequested(logger);
        Current = station;
        CurrentEpisode = null;
        lastTarget.Save(station);
        RequestPostNotificationsOnce();
        machine.BeginPlay();
        var cts = NewRetryCts();
        _ = PlayAsync(station, cts.Token);
    }

    public void Play(PodcastEpisode episode)
    {
        Log.LogPlayRequested(logger);
        Current = null;
        CurrentEpisode = episode;
        lastTarget.Save(episode, null); // PlayEpisodeAsync replaces it with the resolved url once it has one.
        RequestPostNotificationsOnce();
        machine.BeginPlay();
        var cts = NewRetryCts();
        _ = PlayEpisodeAsync(episode, cts.Token);
    }

    public void Stop()
    {
        CancelRetry();
        CancelBufferingWatchdog();
        lock (sync) { player?.Stop(); }
        AbandonAudioFocus();
        machine.Reset();
        StopService();
    }

    public void Show(Station station)
    {
        CancelRetry();
        CancelBufferingWatchdog();
        lock (sync) { player?.Stop(); }
        machine.Reset();
        Current = station;
        CurrentEpisode = null;
    }

    public void Show(PodcastEpisode episode)
    {
        CancelRetry();
        CancelBufferingWatchdog();
        lock (sync) { player?.Stop(); }
        machine.Reset();
        Current = null;
        CurrentEpisode = episode;
    }

    public void Dispose()
    {
        CancelRetry();
        CancelBufferingWatchdog();
        StopPositionCache();
        lock (sync)
        {
            var player = this.player;
            this.player = null;
            if (player is not null)
            {
                if (listener is not null)
                {
                    player.RemoveListener(listener);
                    listener = null;
                }

                player.Release();
            }
        }

        AbandonAudioFocus();
        machine.StateChanged -= OnMachineStateChanged;
    }

    internal void OnPlaybackStateChanged(bool playWhenReady, int playbackState)
    {
        if (playbackState == StateBuffering)
        {
            machine.OnBuffering();
        }
        else if (playbackState == StateReady && playWhenReady)
        {
            CancelBufferingWatchdog();
            machine.OnPlaying();
            Log.LogPlaybackStarted(logger, TargetId());
        }
        else if (playbackState == StateReady && !playWhenReady)
        {
            CancelBufferingWatchdog();
            machine.OnStopped();
        }
    }

    internal void OnPlaybackError(PlaybackException? error) => FailPlayback(RootCause(error) ?? "Unknown error");

    // Media3's wrapper message is generic ("Source error"); the actionable detail (e.g. a blocked
    // cleartext host, a 403, a DNS failure) sits on the innermost cause.
    private static string? RootCause(Exception? error)
    {
        while (error?.InnerException is not null)
        {
            error = error.InnerException;
        }

        return error?.Message;
    }

    private static bool IsAbsoluteHttpUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private void FailPlayback(string reason)
    {
        CancelBufferingWatchdog();
        var delay = machine.OnFailure(reason);
        Log.LogPlaybackFailed(logger, TargetId(), reason);
        if (delay is not TimeSpan retryDelay)
        {
            return;
        }

        CancellationToken token;
        lock (sync) { token = retryCts?.Token ?? CancellationToken.None; }
        if (CurrentEpisode is { } episode)
        {
            _ = RetryEpisodeAsync(episode, retryDelay, token);
        }
        else if (Current is { } station)
        {
            _ = RetryAsync(station, retryDelay, token);
        }
    }

    /// <summary>What the player is working on, for the logs: the episode's id, or the tuned station's uuid.</summary>
    private string TargetId() => CurrentEpisode?.Id ?? Current?.StationUuid ?? string.Empty;

    internal void OnAudioFocusChange(AudioFocus focusChange)
    {
        if (focusChange == AudioFocus.Gain)
        {
            return;
        }

        lock (sync) { player?.Pause(); }
        if (focusChange == AudioFocus.Loss)
        {
            AbandonAudioFocus();
        }
    }

    private async Task PlayAsync(Station station, CancellationToken token)
    {
        while (true)
        {
            ReadResult<string> resolved;
            var player = EnsurePlayer();
            if (player is not null)
            {
                try
                {
                    resolved = await client.ResolveStreamAsync(station, token);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception e)
                {
                    // A timeout or socket failure must reach the retry path, not kill playback silently;
                    // HttpClient's timeout arrives as a TaskCanceledException, not a cancelled token.
                    resolved = new ReadFailed(e.Message);
                }

                if (resolved is string url)
                {
                    StartPlayback(player, station.Name, url);
                    return;
                }

                // radio-browser's resolve endpoint can fail (site down, station removed) while the
                // stream URL the list cached still works; fall back to it rather than failing playback.
                if (IsAbsoluteHttpUrl(station.StreamUrl))
                {
                    Log.LogStreamResolveFallback(logger, resolved is ReadFailed resolveFailed ? resolveFailed.Reason ?? "Unknown error" : "Unknown error", station.StationUuid);
                    StartPlayback(player, station.Name, station.StreamUrl);
                    return;
                }
            }
            else
            {
                resolved = new ReadFailed("Player unavailable");
            }

            var reason = resolved is ReadFailed failed ? failed.Reason ?? "Unknown error" : "Unknown error";
            var delay = machine.OnFailure(reason);
            Log.LogPlaybackFailed(logger, station.StationUuid, reason);
            if (delay is not TimeSpan retryDelay)
            {
                return;
            }

            try
            {
                await Task.Delay(retryDelay, token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task RetryAsync(Station station, TimeSpan delay, CancellationToken token)
    {
        try
        {
            await Task.Delay(delay, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (token.IsCancellationRequested)
        {
            return;
        }

        await PlayAsync(station, token);
    }

    /// <summary>An episode's stream url — its downloaded file when one exists, else the enclosure — is resolved
    /// once, so a retry only waits out the delay, then presents it again.</summary>
    private async Task RetryEpisodeAsync(PodcastEpisode episode, TimeSpan delay, CancellationToken token)
    {
        try
        {
            await Task.Delay(delay, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (token.IsCancellationRequested)
        {
            return;
        }

        await PlayEpisodeAsync(episode, token);
    }

    private async Task PlayEpisodeAsync(PodcastEpisode episode, CancellationToken token)
    {
        var url = await downloads.ResolvePlaybackUrlAsync(episode); // Local-first: the file when downloaded, else the stream.
        lastTarget.Save(episode, url); // Keep the resolved url so a session restored after process death plays local-first too.
        while (true)
        {
            var player = EnsurePlayer();
            if (player is not null)
            {
                StartPlayback(player, episode.Title, url);
                return;
            }

            var reason = "Player unavailable";
            var delay = machine.OnFailure(reason);
            Log.LogPlaybackFailed(logger, episode.Id, reason);
            if (delay is not TimeSpan retryDelay)
            {
                return;
            }

            try
            {
                await Task.Delay(retryDelay, token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private IExoPlayer? EnsurePlayer()
    {
        lock (sync)
        {
            if (player is not null)
            {
                return player;
            }

            var builder = new ExoPlayerBuilder(global::Android.App.Application.Context);
            var built = builder.Build();
            builder.Dispose();
            if (built is null)
            {
                return null;
            }

            listener = new PlaybackListener(this);
            built.AddListener(listener);
            player = built;
            StartPositionCache();
            return built;
        }
    }

    private void StartPlayback(IExoPlayer player, string title, string url)
    {
        using var item = BuildMediaItem(title, url);
        if (item is null)
        {
            return;
        }

        player.SetMediaItem(item);
        player.Prepare();
        player.PlayWhenReady = true;
        StartBufferingWatchdog();
        RequestAudioFocus();
        StartService();
    }

    /// <summary>The MediaItem playback and the session's resumption both present: title metadata over the
    /// resolved url. The caller owns and disposes the result.</summary>
    internal static MediaItem? BuildMediaItem(string title, string url)
    {
        using var metadataBuilder = new MediaMetadata.Builder();
        metadataBuilder.SetTitle(title);
        using var itemBuilder = new MediaItem.Builder();
        _ = itemBuilder.SetUri(ToUri(url));
        _ = itemBuilder.SetMediaMetadata(metadataBuilder.Build());
        return itemBuilder.Build();
    }

    /// <summary>Loads the last play target onto the player paused — MediaItem set, never prepared, no audio
    /// focus and no service start — so a session recreated after process death has something to show and a
    /// media button can resume it. Null when nothing is saved or the player can't be built.</summary>
    internal IExoPlayer? RestoreLastTarget()
    {
        var target = lastTarget.Load();
        if (target is null)
        {
            return null;
        }

        var player = EnsurePlayer();
        if (player is null)
        {
            return null;
        }

        MediaItem? item;
        if (target.Station is { } station)
        {
            Current = station;
            CurrentEpisode = null;
            item = BuildMediaItem(station.Name, station.StreamUrl);
        }
        else if (target.Episode is { } episode)
        {
            Current = null;
            CurrentEpisode = episode;
            item = BuildMediaItem(episode.Title, target.EpisodePlaybackUrl ?? episode.EnclosureUrl);
        }
        else
        {
            return null;
        }

        if (item is not null)
        {
            player.SetMediaItem(item);
        }

        return player;
    }

    /// <summary>An episode plays from its downloaded file or from the stream; Media3 takes a file as a file://
    /// uri and a stream by its http(s) uri. The bindings annotate both calls nullable, but Java's parse and
    /// fromFile never return null for a non-null input.</summary>
    private static global::Android.Net.Uri ToUri(string url) =>
        url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? global::Android.Net.Uri.Parse(url)!
            : global::Android.Net.Uri.FromFile(new Java.IO.File(url))!;

    /// <summary>The session's resumption plays through the session itself and never passes StartPlayback,
    /// so it asks for audio focus on the resumption callback's behalf.</summary>
    internal void RequestResumptionAudioFocus() => RequestAudioFocus();

    private void RequestAudioFocus()
    {
        audio ??= (AudioManager?)global::Android.App.Application.Context.GetSystemService(Context.AudioService);
        if (audio is null || focusRequest is not null)
        {
            return;
        }

        focusListener ??= new FocusListener(this);
        var builder = new AudioFocusRequestClass.Builder(AudioFocus.Gain).SetOnAudioFocusChangeListener(focusListener);
        var request = builder.Build();
        if (request is null)
        {
            return;
        }

        focusRequest = request;
        audio.RequestAudioFocus(request);
    }

    private void AbandonAudioFocus()
    {
        if (audio is not null && focusRequest is not null)
        {
            audio.AbandonAudioFocusRequest(focusRequest);
            focusRequest = null;
        }
    }

    private void StartService()
    {
        var context = global::Android.App.Application.Context;
        context.StartForegroundService(new Intent(context, typeof(PlaybackSessionService)));
        Log.LogServiceStarted(logger);
    }

    private void StopService()
    {
        var context = global::Android.App.Application.Context;
        context.StopService(new Intent(context, typeof(PlaybackSessionService)));
    }

    private void RequestPostNotificationsOnce()
    {
        if (notificationRequested)
        {
            return;
        }

        notificationRequested = true;
        _ = RequestPostNotificationsAsync();
    }

    private static async Task RequestPostNotificationsAsync()
    {
        var status = await Microsoft.Maui.ApplicationModel.Permissions.CheckStatusAsync<Microsoft.Maui.ApplicationModel.Permissions.PostNotifications>();
        if (status != Microsoft.Maui.ApplicationModel.PermissionStatus.Granted)
        {
            await Microsoft.Maui.ApplicationModel.Permissions.RequestAsync<Microsoft.Maui.ApplicationModel.Permissions.PostNotifications>();
        }
    }

    private CancellationTokenSource NewRetryCts()
    {
        lock (sync)
        {
            retryCts?.Cancel();
            retryCts?.Dispose();
            retryCts = new CancellationTokenSource();
            return retryCts;
        }
    }

    private void CancelRetry()
    {
        lock (sync)
        {
            retryCts?.Cancel();
            retryCts?.Dispose();
            retryCts = null;
        }
    }

    private void StartBufferingWatchdog()
    {
        CancelBufferingWatchdog();
        var cts = new CancellationTokenSource();
        lock (sync)
        {
            watchdogCts = cts;
        }

        _ = WatchdogAsync(cts.Token);
    }

    private async Task WatchdogAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(BufferingWatchdogSeconds), token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (token.IsCancellationRequested || State != PlayerState.Buffering)
        {
            return;
        }

        FailPlayback("Stream stalled while buffering");
    }

    private void CancelBufferingWatchdog()
    {
        CancellationTokenSource? cts;
        lock (sync)
        {
            cts = watchdogCts;
            watchdogCts = null;
        }

        cts?.Cancel();
        cts?.Dispose();
    }

    private void StartPositionCache()
    {
        var handler = new Android.OS.Handler(Android.OS.Looper.MainLooper!);
        positionRunnable = new PositionCacheRunnable(this);
        positionHandler = handler;
        handler.Post(positionRunnable);
    }

    private void StopPositionCache()
    {
        var handler = positionHandler;
        positionHandler = null;
        positionRunnable = null;
        handler?.RemoveCallbacksAndMessages(null);
    }

    // Runs on the main looper, the player's thread, so the reads are legal; a tick that finds the player
    // gone (disposed) stops the loop instead of rescheduling.
    private void OnPositionCacheTick()
    {
        var handler = positionHandler;
        var runnable = positionRunnable;
        if (handler is null || runnable is null)
        {
            return;
        }

        lock (sync)
        {
            if (player is null)
            {
                return;
            }

            Volatile.Write(ref cachedPositionMs, player.CurrentPosition);
            Volatile.Write(ref cachedDurationMs, player.Duration);
        }

        handler.PostDelayed(runnable, PositionCacheIntervalMs);
        PositionChanged?.Invoke();
    }

    private void OnSeek(long positionMs)
    {
        lock (sync) { player?.SeekTo(positionMs); }
    }

    private void OnMachineStateChanged() => StateChanged?.Invoke();

    private sealed class FocusListener : Java.Lang.Object, AudioManager.IOnAudioFocusChangeListener
    {
        private readonly Media3StationPlayer owner;

        public FocusListener(Media3StationPlayer owner) => this.owner = owner;

        public void OnAudioFocusChange(AudioFocus focusChange) => owner.OnAudioFocusChange(focusChange);
    }

    private sealed class PositionCacheRunnable : Java.Lang.Object, Java.Lang.IRunnable
    {
        private readonly Media3StationPlayer owner;

        public PositionCacheRunnable(Media3StationPlayer owner) => this.owner = owner;

        public void Run() => owner.OnPositionCacheTick();
    }

    private sealed class SeekRunnable : Java.Lang.Object, Java.Lang.IRunnable
    {
        private readonly Media3StationPlayer owner;
        private readonly long positionMs;

        public SeekRunnable(Media3StationPlayer owner, long positionMs)
        {
            this.owner = owner;
            this.positionMs = positionMs;
        }

        public void Run() => owner.OnSeek(positionMs);
    }

    private static partial class Log
    {
        [LoggerMessage((int)AppEvent.PlayRequested, LogLevel.Information, "Play requested")]
        public static partial void LogPlayRequested(ILogger logger);

        [LoggerMessage((int)AppEvent.PlaybackStarted, LogLevel.Information, "Playback started for {Target}")]
        public static partial void LogPlaybackStarted(ILogger logger, string target);

        [LoggerMessage((int)AppEvent.PlaybackFailed, LogLevel.Warning, "Playback failed for {Target} reason {Reason}")]
        public static partial void LogPlaybackFailed(ILogger logger, string target, string reason);

        [LoggerMessage((int)AppEvent.ServiceStarted, LogLevel.Information, "Media session service started")]
        public static partial void LogServiceStarted(ILogger logger);

        [LoggerMessage((int)AppEvent.StreamResolveFallback, LogLevel.Information, "Stream resolve failed ({Reason}); using the station's cached stream URL for {StationUuid}")]
        public static partial void LogStreamResolveFallback(ILogger logger, string reason, string stationUuid);
    }
}
