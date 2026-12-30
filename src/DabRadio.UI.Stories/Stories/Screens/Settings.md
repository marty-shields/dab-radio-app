---
$attribute: CustomPage(StoryTitles.Prefix + "/Screens/Settings/Overview")
---

# Settings

The app's settings: theme and version. View: `SettingsView`; page: `SettingsPage`.

| Part | Content |
|---|---|
| Top bar | Back arrow; title "Settings". |
| Appearance | Heading "Appearance" and a **Theme** segmented control: System, Light, Dark. Tapping a segment applies it at once and saves it on the phone. System follows the phone and is the default. |
| About | Heading "About" and the version, "Version 1.0.0", in muted small text. Nothing shows when there is no version. |
| Theme failed | If the saved choice can't be read, System shows and the failure is logged; if a tapped choice can't be saved, the new one stays selected until the app closes. |

States: [System](./?path=/story/dab-radio-screens-settings--system) · [Light](./?path=/story/dab-radio-screens-settings--light) · [Dark](./?path=/story/dab-radio-screens-settings--dark)

`data-testid`: `back`, `theme`, `theme-phone`, `theme-light`, `theme-dark`, `version`.
