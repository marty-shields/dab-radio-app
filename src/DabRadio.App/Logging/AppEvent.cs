namespace DabRadio.App.Logging;

/// <summary>Event ids of the App's log messages: 5000+, a block of 10 per group. Values never change once logged.</summary>
internal enum AppEvent
{
    /// <summary>Process started: version, version code, build, API level.</summary>
    ProcessStarted = 5001,

    /// <summary>Why the previous process ended.</summary>
    PreviousExit = 5002,

    /// <summary>The previous process ended abnormally.</summary>
    PreviousExitAbnormal = 5003,

    NoPreviousExit = 5004,

    ActivityCreated = 5011,

    ActivityStopped = 5012,

    ActivityDestroyed = 5013,

    /// <summary>Activity started: shown, or back from the background.</summary>
    ActivityStarted = 5014,

    /// <summary>Android asked the app to trim memory.</summary>
    TrimMemory = 5021,

    /// <summary>Unhandled exception; the app crashes.</summary>
    UnhandledException = 5031,

    UnobservedTaskException = 5033,

    /// <summary>The WebView tried to leave the app's own origin; the load was cancelled.</summary>
    UrlBlocked = 5041,

    /// <summary>Play requested for a station.</summary>
    PlayRequested = 5051,

    /// <summary>Playback started for a station uuid.</summary>
    PlaybackStarted = 5052,

    /// <summary>Playback failed for a station uuid with reason.</summary>
    PlaybackFailed = 5053,

    /// <summary>Media session service started.</summary>
    ServiceStarted = 5054,

    /// <summary>The service could not promote itself to the foreground; the reason it gave.</summary>
    ForegroundPromotionFailed = 5055,

    /// <summary>Stream resolve failed; playback fell back to the station's cached stream URL.</summary>
    StreamResolveFallback = 5056,
}
