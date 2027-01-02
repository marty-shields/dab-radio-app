using Android.App;
using Android.Content;
using Android.Content.PM;
using AndroidX.Media3.Session;
using Google.Common.Util.Concurrent;
using Java.Lang;
using Java.Util.Concurrent;

namespace DabRadio.App.Services;

/// <summary>
/// Foreground service holding the <see cref="MediaSession"/>: Media3's notification manager renders the
/// media notification from the session (station title, play/pause) and promotes this service to the
/// foreground. After process death the session restores the last play target from the store, so a media
/// button or controller can resume it.
/// </summary>
[Service(Exported = true, ForegroundServiceType = ForegroundService.TypeMediaPlayback)]
[IntentFilter(new[] { "androidx.media3.session.MediaSessionService" })]
public sealed partial class PlaybackSessionService : MediaSessionService
{
    private MediaSession? session;
    private bool destroyed;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        EnsureSession();
        if (session is null)
        {
            // Every start this service receives is a foreground-service start (Media3's
            // StartForegroundService or MediaButtonReceiver's); with no session nothing promotes it, and
            // Android kills an unpromoted start after five seconds, so stop instead of sitting unpromoted.
            StopSelf();
        }

        return base.OnStartCommand(intent, flags, startId);
    }

    // The binding declares this parameter unnamed, so CA1725 wants the generated p0 name.
    public override MediaSession? OnGetSession(MediaSession.ControllerInfo? p0) => session;

    public override void OnDestroy()
    {
        destroyed = true;
        var session = this.session;
        this.session = null;
        if (session is not null)
        {
            RemoveSession(session);
            session.Release();
        }

        base.OnDestroy();
    }

    private void EnsureSession()
    {
        if (session is not null || destroyed)
        {
            return;
        }

        var services = IPlatformApplication.Current?.Services;
        var player = services?.GetService<Media3StationPlayer>();
        var store = services?.GetService<LastPlayTargetStore>();
        if (player is null || store is null)
        {
            return;
        }

        var native = player.NativePlayer ?? player.RestoreLastTarget();
        if (native is null)
        {
            return;
        }

        var builder = new MediaSession.Builder(this, native);
        _ = builder.SetCallback(new ResumptionCallback(store, player));
        var built = builder.Build();
        if (built is null)
        {
            return;
        }

        session = built;
        AddSession(built);
    }

    /// <summary>Answers the session's playback-resumption request with the persisted target: the item with
    /// title metadata and the cached artwork when there is one, from position 0 (a live stream keeps no
    /// position). With <c>isForPlayback</c> Media3 sets, prepares and plays it; without, System UI only reads
    /// the metadata. The playback path asks the player for audio focus, since it never passes StartPlayback.</summary>
    private sealed class ResumptionCallback : Java.Lang.Object, MediaSession.ICallback
    {
        private readonly LastPlayTargetStore store;
        private readonly Media3StationPlayer player;

        public ResumptionCallback(LastPlayTargetStore store, Media3StationPlayer player)
        {
            this.store = store;
            this.player = player;
        }

        public IListenableFuture? OnPlaybackResumption(MediaSession? mediaSession, MediaSession.ControllerInfo? controller, bool isForPlayback)
        {
            var target = store.Load();
            var item = target switch
            {
                { Station: { } station } => Media3StationPlayer.BuildMediaItem(station.Name, station.StreamUrl, player.LoadCachedArtwork(station.Favicon)),
                { Episode: { } episode } => Media3StationPlayer.BuildMediaItem(episode.Title, target.EpisodePlaybackUrl ?? episode.EnclosureUrl, player.LoadCachedArtwork(target.ArtworkUrl)),
                _ => null,
            };

            if (item is null)
            {
                return new CompletedFuture(null);
            }

            if (isForPlayback)
            {
                player.RequestResumptionAudioFocus();
            }

            var items = new MediaSession.MediaItemsWithStartPosition(new[] { item }, 0, 0);
            return new CompletedFuture(items);
        }
    }

    /// <summary>A future already holding its result, so the resumption callback needs no executor; a null
    /// result makes the future fail on get, which Media3 reports instead of starting playback.</summary>
    private sealed class CompletedFuture : Java.Lang.Object, IListenableFuture
    {
        private readonly Java.Lang.Object? result;

        public CompletedFuture(Java.Lang.Object? result) => this.result = result;

        public bool IsCancelled => false;

        public bool IsDone => true;

        public bool Cancel(bool mayInterruptIfRunning) => false;

        public Java.Lang.Object? Get() => result ?? throw new Java.Lang.UnsupportedOperationException("No last play target to resume");

        public Java.Lang.Object? Get(long timeout, TimeUnit? unit) => Get();

        public void AddListener(IRunnable runner, IExecutor executor) => executor.Execute(runner);
    }
}
