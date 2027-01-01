namespace DabRadio.Core.Logging;

/// <summary>
/// Event ids of Core's log messages: 1000-1999, a block of 100 per type (the station list takes 1000, its cache 1100,
/// saved stations 1200, saved shows 1300, episode progress 1400, episode downloads 1500).
/// Ids never change and are never reused. Retired: 1201, 1202 (FileSavedStationStore), 1301, 1302 (FileSavedPodcastStore).
/// </summary>
internal enum CoreEvent
{
    /// <summary><see cref="Services.StationCache"/>: a search of radio-browser.info started.</summary>
    StationsFetchStarted = 1001,

    /// <summary><see cref="Services.StationCache"/>: a search returned; the count of stations.</summary>
    StationsFetched = 1002,

    /// <summary><see cref="Services.StationCache"/>: a search failed; the reason.</summary>
    StationsFetchFailed = 1003,

    /// <summary><see cref="Services.StationCache"/>: a cached list was served; its age in hours.</summary>
    CacheServed = 1101,

    /// <summary><see cref="Services.StationCache"/>: a fetched list was stored in the cache.</summary>
    CacheStored = 1102,

    /// <summary><see cref="Services.StationCache"/>: the cache file could not be read or written; the reason.</summary>
    CacheFailed = 1103,

    /// <summary><see cref="Data.SavedStationStore"/>: a saved stations store operation failed; the reason.</summary>
    SavedStationsStoreFailed = 1203,

    /// <summary><see cref="Data.SavedPodcastStore"/>: a saved podcasts store operation failed; the reason.</summary>
    SavedPodcastsStoreFailed = 1303,

    /// <summary><see cref="Services.EpisodeProgressTracker"/>: an episode's playback position was saved; its id and position.</summary>
    EpisodeProgressSaved = 1401,

    /// <summary><see cref="Services.EpisodeProgressTracker"/>: an episode reached its end and was marked watched; its id.</summary>
    EpisodeProgressMarkedWatched = 1402,

    /// <summary><see cref="Data.EpisodeProgressStore"/>: a progress store operation failed; the reason.</summary>
    EpisodeProgressStoreFailed = 1403,

    /// <summary><see cref="Services.EpisodeProgressTracker"/>: a loop tick threw (a released player, an unexpected failure); the reason. The loop keeps ticking.</summary>
    EpisodeProgressTickFailed = 1404,

    /// <summary><see cref="Services.EpisodeDownloader"/>: an episode's download started; its id.</summary>
    DownloadStarted = 1501,

    /// <summary><see cref="Services.EpisodeDownloader"/>: a download's progress; its id and the bytes received.</summary>
    DownloadProgress = 1502,

    /// <summary><see cref="Services.EpisodeDownloader"/>: a download finished; its id and the file's size.</summary>
    DownloadCompleted = 1503,

    /// <summary><see cref="Services.EpisodeDownloader"/>: a download failed; its id and the reason. The partial file is deleted.</summary>
    DownloadFailed = 1504,

    /// <summary><see cref="Services.EpisodeDownloader"/>: the cap eviction removed an episode's download; its id and title.</summary>
    DownloadEvicted = 1505,

    /// <summary><see cref="Data.EpisodeDownloadStore"/>: a download store operation failed; the reason.</summary>
    DownloadStoreFailed = 1506,
}
