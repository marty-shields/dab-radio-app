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
/// downloaded file when one exists, else the enclosure — resumed at their stored position, with audio focus,
/// and retries resolve or playback failures every five seconds for up to a minute before showing the error.
/// The media notification shows the episode's show artwork or the station's favicon once they have downloaded,
/// never delaying audio start.
/// </summary>
public sealed partial class Media3StationPlayer : IStationPlayer, IDisposable
{
    private readonly IRadioBrowserClient client;
    private readonly IEpisodeDownloadStore downloads;
    private readonly ISavedPodcastStore savedPodcasts;
    private readonly IPodcastSearchClient search;
    private readonly IEpisodeProgressStore progress;
    private readonly LastPlayTargetStore lastTarget;
    private readonly NotificationArtwork artwork;
    private readonly ILogger<Media3StationPlayer> logger;
    private readonly PlaybackStateMachine machine;
    private readonly object sync = new();

    // Media3's Player.STATE_* values, the ones ExoPlayer reports through OnPlayerStateChanged.
    private const int StateBuffering = 1;
    private const int StateReady = 2;

    // Media3's MediaMetadata.PICTURE_TYPE_FRONT_COVER, which the binding does not expose as a constant.
    private const int FrontCoverPictureType = 3;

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

    // The last state the position tick re-published; see OnPositionCacheTick for why the tick re-publishes.
    private PlayerState lastPublishedState;

    /// <summary>The playing episode's resolved show artwork url, set once the artwork pipeline resolves it, so
    /// a (re)start can present the cached artwork; null for a station or before the resolution lands.</summary>
    private string? currentArtworkUrl;

    public Media3StationPlayer(
        IRadioBrowserClient client,
        IEpisodeDownloadStore downloads,
        ISavedPodcastStore savedPodcasts,
        IPodcastSearchClient search,
        IEpisodeProgressStore progress,
        LastPlayTargetStore lastTarget,
        NotificationArtwork artwork,
        ILogger<Media3StationPlayer> logger)
    {
        this.client = client;
        this.downloads = downloads;
        this.savedPodcasts = savedPodcasts;
        this.search = search;
        this.progress = progress;
        this.lastTarget = lastTarget;
        this.artwork = artwork;
        this.logger = logger;
        machine = new PlaybackStateMachine();
        machine.StateChanged += OnMachineStateChanged;
        lastPublishedState = machine.State;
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
        currentArtworkUrl = null;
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
        currentArtworkUrl = null;
        lastTarget.Save(episode, null, null); // PlayEpisodeAsync replaces it with the resolved url and artwork url once it has them.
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

    internal void OnPlaybackError(PlaybackException? error) => FailPlayback(RootCause(error) ?? ReadFailed.FallbackReason);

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

    private void FailPlayback(string reason)
    {
        CancelBufferingWatchdog();
        var delay = machine.OnFailure(reason);
        Log.LogPlaybackFailed(logger, TargetId(), reason);
        if (delay is not TimeSpan retryDelay)
        {
            // The retry window closed into Failed for good: cancel the retry CTS so a RetryAsync armed by an
            // earlier failure cannot start a play behind the closed window, and re-publish the state from
            // this path itself, so the screen hears the terminal state even when the machine's event
            // delivery was lost in interop and no further state change will follow.
            CancelRetry();
            Log.LogStateChangedRepublished(logger, "terminal failure", machine.State.ToString());
            RepublishState(machine.State);
            return;
        }

        CancellationToken token;
        lock (sync) { token = retryCts?.Token ?? CancellationToken.None; }
        _ = RetryAsync(retryDelay, token);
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
        var player = EnsurePlayer();
        if (player is null)
        {
            FailPlayback("Player unavailable");
            return;
        }

        ReadResult<string> resolved;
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

        switch (resolved)
        {
            case string url:
                StartPlayback(player, station.Name, url, station.Favicon);
                _ = ApplyStationArtworkAsync(station, url, token);
                return;
            case ReadFailed resolveFailed:
                // radio-browser's resolve endpoint can fail (site down, station removed) while the
                // stream URL the list cached still works; fall back to it rather than failing playback.
                if (HttpRead.IsHttpUrl(station.StreamUrl))
                {
                    Log.LogStreamResolveFallback(logger, resolveFailed.ReasonOrDefault, station.StationUuid);
                    StartPlayback(player, station.Name, station.StreamUrl, station.Favicon);
                    _ = ApplyStationArtworkAsync(station, station.StreamUrl, token);
                    return;
                }

                FailPlayback(resolveFailed.ReasonOrDefault);
                return;
        }
    }

    /// <summary>Waits out the retry delay, then plays the current target again — the episode when one is
    /// current, else the station — so every failure retries the same way.</summary>
    private async Task RetryAsync(TimeSpan delay, CancellationToken token)
    {
        if (!await DelayOrCanceledAsync(delay, token))
        {
            return;
        }

        if (CurrentEpisode is { } episode)
        {
            await PlayEpisodeAsync(episode, token);
        }
        else if (Current is { } station)
        {
            await PlayAsync(station, token);
        }
    }

    /// <summary>Waits out <paramref name="delay"/>, reporting false when the play was cancelled meanwhile, so
    /// the caller stops instead of retrying into a stopped player.</summary>
    private static async Task<bool> DelayOrCanceledAsync(TimeSpan delay, CancellationToken token)
    {
        try
        {
            await Task.Delay(delay, token);
        }
        catch (OperationCanceledException)
        {
            return false;
        }

        return !token.IsCancellationRequested;
    }

    private async Task PlayEpisodeAsync(PodcastEpisode episode, CancellationToken token)
    {
        var url = await downloads.ResolvePlaybackUrlAsync(episode); // Local-first: the file when downloaded, else the stream.
        lastTarget.Save(episode, url, currentArtworkUrl); // Keep the resolved url so a session restored after process death plays local-first too; a retry re-save keeps the artwork url an earlier attempt resolved instead of clearing it until the pipeline resolves one again.
        _ = ApplyEpisodeArtworkAsync(episode, url, token); // Fire-and-forget: audio start never waits on the artwork.
        var resumeAt = await SavedPositionAsync(episode); // Every entry point — the list, the card's play button — starts the episode here, so all resume alike.
        var player = EnsurePlayer();
        if (player is null)
        {
            FailPlayback("Player unavailable"); // One failure through the single path; the retry path decides when to try again.
            return;
        }

        StartPlayback(player, episode.Title, url, currentArtworkUrl);
        if (resumeAt > TimeSpan.Zero)
        {
            Seek(resumeAt); // Posts to the player's thread; ExoPlayer applies the seek as it becomes ready.
        }
    }

    /// <summary>Where the episode's stored row left playback: the saved position when the row is unwatched
    /// with one, 0 otherwise — a watched or missing row starts at the beginning. The list's past-its-end tap
    /// marks the row watched before playing, so an episode past its end never resumes there.</summary>
    private async Task<TimeSpan> SavedPositionAsync(PodcastEpisode episode)
    {
        var saved = await progress.GetAsync(episode.Id);
        return EpisodeProgress.RecordResumePosition(saved);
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

    private void StartPlayback(IExoPlayer player, string title, string url, string? artworkUrl)
    {
        // The cached artwork of a previous play of the same target is there already; a first play applies
        // its art later, when the download lands (or carries on without it).
        using var item = BuildMediaItem(title, url, artwork.LoadCached(artworkUrl));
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
    /// resolved url, plus the artwork bytes when the caller has them — the notification shows those, while
    /// without bytes the audio file's embedded ID3 art keeps showing. The caller owns and disposes the result.</summary>
    internal static MediaItem? BuildMediaItem(string title, string url, byte[]? artwork = null)
    {
        using var metadataBuilder = new MediaMetadata.Builder();
        metadataBuilder.SetTitle(title);
        if (artwork is { Length: > 0 })
        {
            // MaybeSetArtworkData, the int overload of setArtworkData: on a fresh builder the artwork is
            // unset, so it always sets, and Java.Lang.Integer — the boxed form — is obsolete in the binding.
            _ = metadataBuilder.MaybeSetArtworkData(artwork, FrontCoverPictureType);
        }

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
            item = BuildMediaItem(station.Name, station.StreamUrl, artwork.LoadCached(station.Favicon));
        }
        else if (target.Episode is { } episode)
        {
            Current = null;
            CurrentEpisode = episode;
            currentArtworkUrl = target.ArtworkUrl;
            item = BuildMediaItem(episode.Title, target.EpisodePlaybackUrl ?? episode.EnclosureUrl, artwork.LoadCached(target.ArtworkUrl));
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

    /// <summary>The cached artwork bytes for the url, for the session's resumption to present; null when
    /// nothing is cached, so the resumption carries on without explicit artwork.</summary>
    internal byte[]? LoadCachedArtwork(string? url) => artwork.LoadCached(url);

    /// <summary>The episode's show artwork url: the saved show with the same id when it carries one, else an
    /// iTunes lookup; null when the show has no artwork or the lookup fails.</summary>
    private async Task<string?> ResolveArtworkUrlAsync(string showId, CancellationToken token)
    {
        try
        {
            foreach (var show in await savedPodcasts.GetSavedAsync())
            {
                if (show.Id == showId && show.ArtworkUrl is { Length: > 0 } url)
                {
                    return url;
                }
            }

            var lookup = await search.GetShowAsync(showId, token);
            return lookup is PodcastShow found ? found.ArtworkUrl : null;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception)
        {
            // The show's artwork could not be found: the notification carries on without it.
            return null;
        }
    }

    /// <summary>Resolves the episode's show artwork url, persists it with the target, downloads the artwork
    /// and applies it to the playing item; any failure leaves the notification without explicit artwork. The
    /// item it applies carries the same url the episode plays from, so Media3 updates the metadata in place
    /// and the notification refreshes without interrupting playback.</summary>
    private async Task ApplyEpisodeArtworkAsync(PodcastEpisode episode, string playbackUrl, CancellationToken token)
    {
        var artworkUrl = await ResolveArtworkUrlAsync(episode.ShowId, token);
        if (artworkUrl is null)
        {
            return;
        }

        lock (sync)
        {
            if (CurrentEpisode != episode)
            {
                return;
            }

            currentArtworkUrl = artworkUrl;

            // Saved under the same lock as the guard, so a play landing between the two cannot have its
            // target overwritten by this episode's stale one.
            lastTarget.Save(episode, playbackUrl, artworkUrl);
        }

        var bytes = await artwork.LoadAsync(artworkUrl, token);
        if (bytes is null)
        {
            return;
        }

        PostApplyArtwork(episode, null, episode.Title, playbackUrl, bytes);
    }

    /// <summary>Downloads the station's favicon and applies it to the playing item; a station without one,
    /// or a failed download, leaves the notification without explicit artwork.</summary>
    private async Task ApplyStationArtworkAsync(Station station, string streamUrl, CancellationToken token)
    {
        var bytes = await artwork.LoadAsync(station.Favicon, token);
        if (bytes is null)
        {
            return;
        }

        PostApplyArtwork(null, station, station.Name, streamUrl, bytes);
    }

    /// <summary>Posts the apply to the player's thread, the way Seek does: Media3 throws when a Player is
    /// touched off the thread it was built on, and the download lands on whatever thread the fetch ended on.
    /// A play that has moved on since the download started skips the apply; the cached bytes then reach the
    /// next start through <see cref="StartPlayback"/>.</summary>
    private void PostApplyArtwork(PodcastEpisode? episode, Station? station, string title, string url, byte[] bytes)
    {
        var handler = positionHandler;
        if (handler is null)
        {
            return;
        }

        _ = handler.Post(new ApplyArtworkRunnable(this, episode, station, title, url, bytes));
    }

    private void OnApplyArtwork(PodcastEpisode? episode, Station? station, string title, string url, byte[] bytes)
    {
        lock (sync)
        {
            if (player is null)
            {
                return;
            }

            if (episode is not null ? CurrentEpisode != episode : Current != station)
            {
                return;
            }

            using var item = BuildMediaItem(title, url, bytes);
            if (item is not null)
            {
                player.ReplaceMediaItem(0, item);
            }
        }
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

        bool changed;
        lock (sync)
        {
            if (player is null)
            {
                return;
            }

            var positionMs = player.CurrentPosition;
            var durationMs = player.Duration;
            changed = positionMs != cachedPositionMs || durationMs != cachedDurationMs;
            Volatile.Write(ref cachedPositionMs, positionMs);
            Volatile.Write(ref cachedDurationMs, durationMs);
        }

        handler.PostDelayed(runnable, PositionCacheIntervalMs);
        if (changed)
        {
            PositionChanged?.Invoke();
        }

        // A screen hears a state change only through StateChanged, and one delivery lost in interop would
        // otherwise leave it on the old state for good — on a device the retry window closed into Failed
        // and the home screen stayed on Buffering. The tick re-publishes any state the machine has moved
        // to since the last publication, once per move; a screen that saw the event re-renders the same
        // state, and the progress tracker's state-change save is idempotent.
        var state = machine.State;
        if (state != lastPublishedState)
        {
            Log.LogStateChangedRepublished(logger, "position tick", state.ToString());
            RepublishState(state);
        }
    }

    private void OnSeek(long positionMs)
    {
        lock (sync) { player?.SeekTo(positionMs); }
    }

    private void OnMachineStateChanged() => StateChanged?.Invoke();

    /// <summary>Re-raises <see cref="StateChanged"/> for a state and marks it published, so the position
    /// tick does not re-raise the same state again.</summary>
    private void RepublishState(PlayerState state)
    {
        lastPublishedState = state;
        StateChanged?.Invoke();
    }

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

    private sealed class ApplyArtworkRunnable : Java.Lang.Object, Java.Lang.IRunnable
    {
        private readonly Media3StationPlayer owner;
        private readonly PodcastEpisode? episode;
        private readonly Station? station;
        private readonly string title;
        private readonly string url;
        private readonly byte[] bytes;

        public ApplyArtworkRunnable(Media3StationPlayer owner, PodcastEpisode? episode, Station? station, string title, string url, byte[] bytes)
        {
            this.owner = owner;
            this.episode = episode;
            this.station = station;
            this.title = title;
            this.url = url;
            this.bytes = bytes;
        }

        public void Run() => owner.OnApplyArtwork(episode, station, title, url, bytes);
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

        [LoggerMessage((int)AppEvent.StateRepublished, LogLevel.Information, "StateChanged re-published from the {Source}: {State}")]
        public static partial void LogStateChangedRepublished(ILogger logger, string source, string state);
    }
}
