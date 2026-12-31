using Android.App;
using Android.Content;
using Android.Content.PM;
using AndroidX.Media3.Session;
using DabRadio.App.Logging;
using DabRadio.Core.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace DabRadio.App.Services;

/// <summary>
/// Foreground service holding the <see cref="MediaSession"/>: Media3's notification manager renders the
/// media notification from the session (station title, play/pause) and promotes this service to the
/// foreground while the player is playing.
/// </summary>
[Service(Exported = false, ForegroundServiceType = ForegroundService.TypeMediaPlayback)]
public sealed partial class PlaybackSessionService : MediaSessionService
{
    // The slot Media3's default provider uses, so its notification replaces ours once it promotes itself.
    private const int NotificationId = 1001;
    private const string ChannelId = "dabradio-playback";
    private const string ToggleAction = "uk.martinshields.dabradio.debug.action.TOGGLE";

    private MediaSession? session;
    private bool destroyed;

    public override void OnCreate()
    {
        base.OnCreate();
        (GetSystemService(NotificationService) as NotificationManager)?
            .CreateNotificationChannel(new NotificationChannel(ChannelId, "Playback", NotificationImportance.Low));
    }

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        if (intent?.Action == ToggleAction)
        {
            Toggle();
        }

        EnsureSession();

        // Android kills a service started with StartForegroundService that has not called
        // startForeground within five seconds. Media3 only promotes from its notification manager,
        // which can run before this service finishes starting; promoting here first satisfies the
        // window, and Media3's own promotion later replaces this notification in the same slot.
        PromoteForeground();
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

        var native = IPlatformApplication.Current?.Services?.GetService<Media3StationPlayer>()?.NativePlayer;
        if (native is null)
        {
            return;
        }

        var built = new MediaSession.Builder(this, native).Build();
        if (built is null)
        {
            return;
        }

        session = built;
        AddSession(built);
    }

    private void PromoteForeground()
    {
        try
        {
            var player = IPlatformApplication.Current?.Services?.GetService<Media3StationPlayer>();
            var title = player?.CurrentEpisode?.Title ?? player?.Current?.Name ?? "DAB Radio";
            var toggle = PendingIntent.GetBroadcast(
                this,
                0,
                new Intent(this, typeof(PlaybackSessionService)).SetAction(ToggleAction),
                PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);
            var notification = new Notification.Builder(this, ChannelId)
                .SetSmallIcon(Resource.Mipmap.appicon)
                .SetContentTitle(title)
                .SetContentIntent(toggle)
                .SetOngoing(true)
                .Build();
            StartForeground(NotificationId, notification, ForegroundService.TypeMediaPlayback);
        }
        catch (Exception e)
        {
            var logger = IPlatformApplication.Current?.Services?.GetService<ILogger<PlaybackSessionService>>() ?? NullLogger<PlaybackSessionService>.Instance;
            Log.ForegroundPromotionFailed(logger, e.Message);
        }
    }

    private void Toggle()
    {
        var player = IPlatformApplication.Current?.Services?.GetService<Media3StationPlayer>();
        if (player is null)
        {
            return;
        }

        if (player.State is PlayerState.Playing or PlayerState.Buffering)
        {
            player.Stop();
        }
        else if (player.CurrentEpisode is { } episode)
        {
            player.Play(episode);
        }
        else if (player.Current is { } station)
        {
            player.Play(station);
        }
    }

    private static partial class Log
    {
        [LoggerMessage((int)AppEvent.ForegroundPromotionFailed, LogLevel.Error, "Foreground promotion failed: {Reason}")]
        public static partial void ForegroundPromotionFailed(ILogger logger, string reason);
    }
}
