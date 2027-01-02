<div align="center">

<img src="docs/images/readme/icon.svg" alt="DAB Radio app icon" width="112" />

# DAB Radio

**UK digital radio, streamed from the internet.**

[![Latest release](https://img.shields.io/github/v/release/marty-shields/dab-radio-app?label=release)](https://github.com/marty-shields/dab-radio-app/releases/latest)
![Android 16](https://img.shields.io/badge/Android-16_(API_36)-34A853?logo=android&logoColor=white)
![.NET 11](https://img.shields.io/badge/.NET-11-512BD4?logo=dotnet&logoColor=white)
![MAUI Blazor Hybrid](https://img.shields.io/badge/MAUI-Blazor_Hybrid-512BD4?logo=blazor&logoColor=white)
![Data](https://img.shields.io/badge/stations-radio--browser.info-34A853)
[![Stories site](https://img.shields.io/badge/stories-combined_site-305252?logo=storybook&logoColor=white)](https://marty-shields.github.io/app-ui-kit/)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

[Features](#features) · [Install](#install) · [Built with](#built-with) · [Getting started](#getting-started) · [License](#license)

</div>

---

## Why

DAB is the radio the phone never had. DAB Radio keeps the flow of a real radio: open the app, the last station you were listening to is there, paused, ready to play; or search the stations and pick one. The station list comes from [radio-browser.info](https://www.radio-browser.info/), public-domain data, and each stream is played from its broadcaster.

It's built for one person and one phone: no accounts, no sign-up.

## Features

### Listening

- Home shows the station you're listening to: its artwork, its name and its stream details, with play, stop, previous and next.
- The last station you tuned to is restored when the app opens, paused: nothing plays until you press play.
- Previous and next step through the station list in alphabetical order.
- A stream that fails says so and offers a retry; the rest of the app keeps working.

### Stations

- Every UK station from radio-browser.info, alphabetical under letter headings, with search.
- Pull to refresh re-fetches the list; the list is cached for a day, so the app opens fast and works offline.
- Tap a station to play it.

### Podcasts

- A second tab: the Podcasts screen shows the episode you're playing, with the show and its date, and a progress bar you can drag to seek.
- Search podcasts on iTunes, save the shows you like as favourites, and pick an episode from the show's feed.
- Episodes play on the same player as the radio: starting one stops the radio, and vice versa.
- Your place in each episode is kept on the phone: tap a half-listened episode and it resumes where you left off; finished episodes read as watched, and you can mark one watched yourself.
- An episode you download from its row's swipe plays from the phone, with no stream; downloads stay under a 1 GB cap, oldest first, and a swipe removes one again.

### Settings

- Theme follows the phone; Light and Dark can be set by hand.
- The app version and the data it uses, in one place.

<table align="center">
  <tr>
    <td align="center">
      <picture>
        <source media="(prefers-color-scheme: dark)" srcset="docs/images/readme/home-dark.png" />
        <img src="docs/images/readme/home-light.png" alt="Now playing" width="150" />
      </picture>
    </td>
    <td align="center">
      <picture>
        <source media="(prefers-color-scheme: dark)" srcset="docs/images/readme/stations-dark.png" />
        <img src="docs/images/readme/stations-light.png" alt="Station list" width="150" />
      </picture>
    </td>
    <td align="center">
      <picture>
        <source media="(prefers-color-scheme: dark)" srcset="docs/images/readme/stations-favourites-dark.png" />
        <img src="docs/images/readme/stations-favourites-light.png" alt="Station list, with favourites" width="150" />
      </picture>
    </td>
    <td align="center">
      <picture>
        <source media="(prefers-color-scheme: dark)" srcset="docs/images/readme/settings-dark.png" />
        <img src="docs/images/readme/settings-light.png" alt="Settings" width="150" />
      </picture>
    </td>
    <td align="center">
      <picture>
        <source media="(prefers-color-scheme: dark)" srcset="docs/images/readme/podcasts-dark.png" />
        <img src="docs/images/readme/podcasts-light.png" alt="Podcast episode playing" width="150" />
      </picture>
    </td>
    <td align="center">
      <picture>
        <source media="(prefers-color-scheme: dark)" srcset="docs/images/readme/podcast-search-dark.png" />
        <img src="docs/images/readme/podcast-search-light.png" alt="Podcast search" width="150" />
      </picture>
    </td>
    <td align="center">
      <picture>
        <source media="(prefers-color-scheme: dark)" srcset="docs/images/readme/podcast-episodes-dark.png" />
        <img src="docs/images/readme/podcast-episodes-light.png" alt="Episode list" width="150" />
      </picture>
    </td>
  </tr>
  <tr>
    <td align="center"><sub><b>Now playing</b></sub></td>
    <td align="center"><sub><b>Station list</b></sub></td>
    <td align="center"><sub><b>Station list, with favourites</b></sub></td>
    <td align="center"><sub><b>Settings</b></sub></td>
    <td align="center"><sub><b>Podcast playing</b></sub></td>
    <td align="center"><sub><b>Podcast search</b></sub></td>
    <td align="center"><sub><b>Episode list</b></sub></td>
  </tr>
</table>

## Install

DAB Radio is sideloaded: it isn't on Google Play.

1. Download `DabRadio-X.Y.Z.apk` from the [latest release](https://github.com/marty-shields/dab-radio-app/releases/latest).
2. Check it's signed with the release key: `apksigner verify --print-certs DabRadio-X.Y.Z.apk` (Android SDK build tools) must show the SHA-256 digest at the top of the release notes.
3. Open it on the phone (allow your file manager to install apps), or run `adb install -r DabRadio-X.Y.Z.apk`.

## Your data

- The station list is fetched from radio-browser.info and cached on the phone for a day; the streams themselves come from each station's broadcaster.
- The last station you tuned to is kept in the app's preferences, so the app can restore it. Nothing else leaves the phone.
- Your place in podcast episodes, and which ones you have watched, is kept in a small SQLite database on the phone.
- Downloaded episodes are kept on the phone in `Android/data/<package id>/files/downloads`, under a 1 GB cap.
- Logs are in `Android/data/<package id>/files/logs`, readable over USB or `adb pull`. They hold events, ids and counts, never stream contents.

## Built with

| Area | Choice |
|---|---|
| App | [.NET MAUI Blazor Hybrid](https://learn.microsoft.com/dotnet/maui/user-interface/controls/blazorwebview) on .NET 11: Razor components in a native Android shell |
| Platform | Android 16 (API 36), sideloaded |
| Data | Station list from [radio-browser.info](https://www.radio-browser.info/) (public domain), cached on the device; playback uses Media3/ExoPlayer with background service |
| Design system | Design tokens, components and screens, documented in a [BlazingStory](https://github.com/jsakamoto/BlazingStory) stories site, published on the [combined stories site](https://marty-shields.github.io/app-ui-kit/) with the kit and both apps |
| Tests | NUnit unit tests, bUnit component tests, and end-to-end Gherkin features run by Reqnroll and Appium on a phone or emulator |
| CI | GitHub Actions builds and tests every pull request, end-to-end tests on emulators included; the release workflow runs them again, then signs and publishes the APK; Dependabot keeps packages current |

<details>
<summary><b>Project layout</b></summary>

```
src/
  DabRadio.App/              MAUI Blazor Hybrid host (Android): startup, DI, routing
  DabRadio.UI/               Razor class library: screens and the few app-only components; no custom UI elements, the shared kit is the Shields.UI package
  DabRadio.UI.Stories/       Razor class library: the BlazingStory stories, story pages and sample data (the shell is the Shields.UI.Stories package)
  DabRadio.UI.Stories.Host/  BlazingStory site that serves the stories
  DabRadio.Core/             Station and podcast clients, caches, stores and the player seam
tests/
  DabRadio.Core.Tests/       NUnit tests for Core
  DabRadio.UI.Tests/         bUnit tests for components and screens; design checks from the Shields.UI.Testing package
  DabRadio.E2E.Tests/        Gherkin features on a device (Reqnroll + Appium)
```

</details>

## Getting started

You need the .NET 11 SDK with the `maui-android` workload. The full setup, including the Android SDK and the phone, is in [Dev setup & build](docs/dev-setup-build.md).

```powershell
# Build (warnings fail the build)
dotnet build DabRadio.slnx

# Run the unit and component tests
dotnet test tests/DabRadio.Core.Tests
dotnet test tests/DabRadio.UI.Tests

# Browse the stories site at http://localhost:5056 (main is on the combined stories site, https://marty-shields.github.io/app-ui-kit/)
dotnet run --project src/DabRadio.UI.Stories.Host

# Run on a connected Android phone
dotnet build src/DabRadio.App -t:Run -f net11.0-android
```

The end-to-end tests need a connected device or an emulator: see [E2E tests](docs/e2e-tests.md).

## License

[MIT](LICENSE).
Third-party notices are in [NOTICE](NOTICE).
