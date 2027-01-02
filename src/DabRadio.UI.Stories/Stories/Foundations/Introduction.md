---
$attribute: CustomPage(StoryTitles.Prefix + "/Foundations/Introduction")
---

## What this is

DAB Radio is a UK station directory: pick a station from the alphabetical list and it plays in the app. The list comes from
[radio-browser.info](https://www.radio-browser.info), a public community directory, cached on the phone for 24 hours.

The app is a MAUI Blazor Hybrid app: the UI below is the same Razor components the phone runs, drawn by a browser engine.
The stories show every screen state with sample data; nothing here needs the network.

## Design

The look comes from [Shields.UI](https://github.com/marty-shields/app-ui-kit), a component library built on a token set:
colour, type, spacing and radius live as CSS custom properties, so the dark theme is the same components with different values.
App code uses the kit's controls and tokens only — no literal colours or sizes in its CSS.

## Navigation

- **Screens** — the app's pages, each with every state it can be in: loading, failed, empty and the data itself. Start with [Home](./?path=/story/dab-radio-screens-home--idle).
- **Foundations > App Icon** — the icon set the app ships and the sheets built from them: [Icon and splash](./?path=/story/dab-radio-foundations-app-icon--icon-and-splash).
