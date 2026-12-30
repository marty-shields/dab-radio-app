using Android.App;
using Android.Content;
using Android.Content.PM;
using AndroidX.Media3.Session;

namespace DabRadio.App.Services;

/// <summary>
/// Foreground service holding the <see cref="MediaSession"/>: Media3's notification manager renders the
/// media notification from the session (station title, play/pause) and promotes this service to the
/// foreground while the player is playing.
/// </summary>
[Service(Exported = false, ForegroundServiceType = ForegroundService.TypeMediaPlayback)]
public sealed class PlaybackSessionService : MediaSessionService
{
    private MediaSession? session;
    private bool destroyed;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        EnsureSession();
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
}
