---
$attribute: CustomPage(StoryTitles.Prefix + "/Screens/Settings/Overview")
---

# Settings

The app's settings: theme, the station data it uses and the version. View: `SettingsView`; page: `SettingsPage`.

| Part | Content |
|---|---|
| Top bar | Back arrow; title "Settings". |
| Appearance | Heading "Appearance" and a **Theme** segmented control: System, Light, Dark. Tapping a segment applies it at once and saves it on the phone. System follows the phone and is the default. |
| Station data | Heading "Station data" and, in muted small text, that the list comes from radio-browser.info and refreshes automatically once a day, and that stations play over the internet. |
| Version block | Under the sections, in muted small text: "Version 1.0.0" and the attribution "Station data © radio-browser.info contributors". |
| Theme failed | If the saved choice can't be read, System shows and the failure is logged; if a tapped choice can't be saved, the new one stays selected until the app closes. |

States: [System](./?path=/story/dab-radio-screens-settings--system) · [Light](./?path=/story/dab-radio-screens-settings--light) · [Dark](./?path=/story/dab-radio-screens-settings--dark)

`data-testid`: `back`, `theme`, `theme-phone`, `theme-light`, `theme-dark`, `version`, `attribution`.
