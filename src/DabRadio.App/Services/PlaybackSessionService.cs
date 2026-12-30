using Android.App;
using DabRadio.Core.Domain;
using DabRadio.App.Logging;
using Microsoft.Extensions.Logging;

namespace DabRadio.App.Services;

[Service(Exported = false)]
public sealed partial class PlaybackSessionService : Service
{
    private readonly ILogger<PlaybackSessionService> logger;
    private bool started;

    public PlaybackSessionService(ILogger<PlaybackSessionService> logger)
    {
        this.logger = logger;
    }

    public PlaybackSessionService()
    {
        this.logger = null!;
    }

    public override Android.OS.IBinder? OnBind(Android.Content.Intent? intent) => null;

    public void Start(Station station)
    {
        if (!started)
        {
            Log.LogServiceStarted(logger);
            started = true;
        }
    }

    public void Stop()
    {
        started = false;
    }

    private static partial class Log
    {
        [LoggerMessage((int)AppEvent.ServiceStarted, LogLevel.Information, "Media session service started")]
        public static partial void LogServiceStarted(ILogger logger);
    }
}
