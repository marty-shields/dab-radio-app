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
}
