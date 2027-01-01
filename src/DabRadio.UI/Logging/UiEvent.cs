namespace DabRadio.UI.Logging;

/// <summary>
/// Event ids of the UI's log messages: 2000–4999, a block of 100 per type. Values never change once logged.
/// Retired, never reused: none.
/// </summary>
internal enum UiEvent
{
    /// <summary><see cref="Screens.StationsPage"/>: the station list failed to load.</summary>
    StationsLoadFailed = 2101,

    /// <summary><see cref="Screens.SettingsPage"/>: reading the saved theme failed.</summary>
    ThemeLoadFailed = 2201,

    /// <summary><see cref="Screens.SettingsPage"/>: storage refused the saved theme; it applies until the app closes.</summary>
    ThemeNotSaved = 2202,

    /// <summary><see cref="Screens.SettingsPage"/>: saving the theme failed; the previous choice stays selected.</summary>
    ThemeSaveFailed = 2203,

    /// <summary><see cref="Screens.PodcastSearchPage"/>: the iTunes search failed.</summary>
    PodcastsSearchFailed = 2301,

    /// <summary><see cref="Screens.PodcastEpisodesPage"/>: the show could not be resolved, or its feed failed to load.</summary>
    PodcastEpisodesLoadFailed = 2302,

    /// <summary><see cref="Screens.PodcastPage"/>: the show of the playing episode could not be looked up to save it.</summary>
    PodcastShowSaveFailed = 2303,

    /// <summary><see cref="Screens.PodcastEpisodesPage"/>: an episode's download failed and the "Download failed" snackbar showed; the reason.</summary>
    PodcastDownloadFailed = 2304,

    /// <summary><see cref="Screens.PodcastEpisodesPage"/>: an episode is at or above the size cap, refused with the "Episode too large to download" snackbar.</summary>
    PodcastEpisodeTooLarge = 2305,

    /// <summary><see cref="Screens.PodcastEpisodesPage"/>: the cap's eviction removed a download and its snackbar showed; the removed episode's title.</summary>
    PodcastDownloadEvicted = 2306,
}
