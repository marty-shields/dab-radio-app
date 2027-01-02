using Android.App;
using Android.Content;
using Android.Content.PM;
using AndroidX.Media3.Common;
using AndroidX.Media3.Session;
using DabRadio.Core.Domain;
using DabRadio.Core.Services;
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
        var progress = services?.GetService<IEpisodeProgressStore>();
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
        _ = builder.SetCallback(new ResumptionCallback(store, player, progress));
        var built = builder.Build();
        if (built is null)
        {
            return;
        }

        session = built;
        AddSession(built);
    }

    /// <summary>Answers the session's playback-resumption request with the persisted target: the item with
    /// title metadata and the cached artwork when there is one, resumed where the episode's stored row left it —
    /// a station keeps no position, a live stream, so it resumes at 0. With <c>isForPlayback</c> Media3 sets,
    /// prepares and plays it; without, System UI only reads the metadata. The playback path asks the player for
    /// audio focus, since it never passes StartPlayback.</summary>
    private sealed class ResumptionCallback : Java.Lang.Object, MediaSession.ICallback
    {
        private readonly LastPlayTargetStore store;
        private readonly Media3StationPlayer player;
        private readonly IEpisodeProgressStore? progress;

        public ResumptionCallback(LastPlayTargetStore store, Media3StationPlayer player, IEpisodeProgressStore? progress)
        {
            this.store = store;
            this.player = player;
            this.progress = progress;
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

            // The saved position's row read is async, so the episode's future completes once the position resolves;
            // a station needs no read and answers at 0 straight away.
            if (target is { Episode: { } resumedEpisode } && progress is not null)
            {
                var future = new CompletedFuture();
                _ = ResolveEpisodeResumptionAsync(resumedEpisode, item, future);
                return future;
            }

            return new CompletedFuture(new MediaSession.MediaItemsWithStartPosition(new[] { item }, 0, 0));
        }

        private async Task ResolveEpisodeResumptionAsync(PodcastEpisode episode, MediaItem item, CompletedFuture future)
        {
            var saved = await progress!.GetAsync(episode.Id);
            // The cast is safe: an episode's position in milliseconds stays far inside an int's ~24.8 days.
            var positionMs = saved is { Watched: false, PositionSeconds: > 0 } ? (int)(saved.PositionSeconds * 1000) : 0;
            future.SetResult(new MediaSession.MediaItemsWithStartPosition(new[] { item }, positionMs, 0));
        }
    }

    /// <summary>The resumption callback's future: completed straight away with its result, or — while the
    /// episode's saved position resolves — completed later through SetResult, so the callback answers at once.
    /// A null result makes the future fail on get, which Media3 reports instead of starting playback.</summary>
    private sealed class CompletedFuture : Java.Lang.Object, IListenableFuture
    {
        private readonly TaskCompletionSource<Java.Lang.Object?> completion = new();

        public CompletedFuture(Java.Lang.Object? result) => completion.SetResult(result);

        // Internal rather than private: ResumptionCallback, a sibling nested class, builds one without a result.
        internal CompletedFuture()
        {
        }

        /// <summary>Fills in the result of a future built without one, once it resolves.</summary>
        public void SetResult(Java.Lang.Object? result) => completion.TrySetResult(result);

        public bool IsCancelled => completion.Task.IsCanceled;

        public bool IsDone => completion.Task.IsCompleted;

        public bool Cancel(bool mayInterruptIfRunning) => completion.TrySetCanceled();

        public Java.Lang.Object? Get()
        {
            var result = completion.Task.GetAwaiter().GetResult();
            return result ?? throw new Java.Lang.UnsupportedOperationException("No last play target to resume");
        }

        // The episode branch's future completes asynchronously, so the timed get waits on the task instead of
        // blocking on its result: past the deadline it throws, as Media3 expects of a timed get.
        public Java.Lang.Object? Get(long timeout, TimeUnit? unit)
        {
            if (!completion.Task.Wait((int)unit!.ToMillis(timeout)))
            {
                throw new Java.Util.Concurrent.TimeoutException();
            }

            return Get();
        }

        public void AddListener(IRunnable runner, IExecutor executor) =>
            completion.Task.ContinueWith(_ => executor.Execute(runner));
    }
}
