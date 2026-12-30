# Plan: Scaffold the DAB Radio app (solution, screens, tests, CI)

Type: feature

## Why

Martin wants a new DAB+ style radio app for Android that mirrors his two existing MAUI Blazor
Hybrid apps (`calorie-tracker-app`, `workout-log-app`) and the shared UI kit (`app-ui-kit`,
Shields.UI v2.1.0): same structure, packages, tooling and design rules. This plan creates the
scaffold only — solution, projects, screens per approved wireframes, tests, stories and the full
CI copy — so feature work (playback) lands on top of a verified skeleton.

Reference repos cloned for copying at `/tmp/ref/`: `calorie-tracker-app`, `workout-log-app`,
`app-ui-kit`. Wireframes (approved, full size, light + dark): `docs/design/wireframes.html`.

## What was decided (don't reopen)

- App identity: title **DAB Radio**; ApplicationId `uk.martinshields.dabradio` (+ `.debug`);
  solution `DabRadio.slnx`; projects `DabRadio.App/Core/UI/UI.Stories/UI.Stories.Host`;
  stories prefixed `DAB Radio/`; repo `marty-shields/dab-radio-app` (created + pushed by this plan).
- Stack pinned: `net11.0`, SDK 11.0.101, MAUI 11.0.20, Shields.UI 2.2.0, BlazingStory
  1.0.0-preview.107, bUnit 2.15.2, NUnit 5.0.0, Reqnroll 3.3.4, Appium 9.1.0, Android API 36
  (`SupportedOSPlatformVersion 36.0`, RIDs `android-arm64;android-x64`), `MauiXamlInflator=SourceGen`,
  `EnableDefaultCssItems=false`; no lock files (as the reference apps — Dependabot-regenerated locks broke the Android workload restore, see docs/dev-setup-build.md).
- Concept: stream DAB stations over the internet via **radio-browser.info** (free, public-domain
  data; descriptive User-Agent e.g. `dabradio/1.0`; identify by `stationuuid`; attribution
  "Station data © radio-browser.info contributors" in Settings). Not real DAB+ hardware.
- Audio (later task, not this plan): Option A — native Media3/ExoPlayer bindings +
  MediaSessionService foreground service. **No database**; presets/favourites deferred to v1.
- Station list: **UK only** — radio-browser search with `countrycode=GB` and `hidebroken=true`
  (2 689 stations verified live; ~3.3 MB raw JSON, cache stores only the mapped fields), fetched on
  first launch, cached 24h, served from cache afterwards, refreshed in background when the TTL
  expires; first launch without network shows the empty state. No bundled seed. No manual refresh
  button in Settings; the Stations screen gets pull-to-refresh (`AppScreen OnRefresh`) instead.
- Cold start restores the last-tuned station paused (no autoplay), persisted via MAUI preferences.
- Playback is stubbed in this plan (fake player behind an interface); Media3/ExoPlayer is the
  follow-up task.
- Kit playback icons: Martin adds them in a separate agent (plan 02). **This build waits for the
  kit release**: it starts only once the new Shields.UI version (2.2.0 expected) is published on
  nuget.org, and pins that version from the start — the four icon-dependent widgets (transport ×3 +
  Stations button) land in the same implementation; the earlier "pin 2.1.0, upgrade last" sequencing
  is obsolete.
- App icon: decided — glyph **B (vintage radio: grille lines, two knobs, antenna)** in the
  **ice** gradient (Martin, latest round). House style: `#173535` background shared with the app
  family, dark shadow copy, monochrome variant, `palette.json`. Files live in `assets/icon/`
  (`appicon.svg`, `appiconfg.svg`, `appicon_monochrome.svg`, `palette.json`) plus a composed
  `assets/icon.svg`; the antenna silhouette terminates on the body's top edge and the tip dot is
  tangent to it (no evenodd overlap holes). The scaffold wires the set into `Resources/AppIcon`.
- Navigation: no bottom bar. Home = current station (centred card: artwork, name, meta,
  previous / play-stop / next); Stations = alphabetical list (button next to Settings in the top
  bar); Settings top-right. Home title is "DAB Radio" (confirmed).
- Kit-only styling; layout CSS only; no raw controls; no new NuGet packages without approval.
- Play/stop uses `IconButton Style=Filled` (`--color-chip`) (confirmed).
- Kit icon gap: `IconName` lacks Play/Pause/SkipPrevious/SkipNext/Radio — handled in
  `plans/02-ui-kit-playback-icons.md`, **not** here.
- E2E suite starts with a Launch smoke only; full CI tooling copied (all workflows + ~50 scripts).
- Release keystore: Martin creates and stores it himself; CI signing secrets added by him later.
- License MIT (Copyright Martin Shields), matching the other repos.

## Already true in the code (checked; don't redo)

- Toolchain on this machine: .NET SDK 11.0.101 (`/usr/lib/dotnet/sdk`), `maui-android` workload
  11.0.0/11.0.100, AVD `CalorieTracker_Local_API36` in `~/.android/avd`, emulator at
  `/home/martin/Android/Sdk/emulator/emulator` (`ANDROID_HOME` is empty in the shell).
- `gh` authenticated as `marty-shields`; repo `/home/martin/.t3/projects/dab-radio` clean on
  `main` with `README.md`, `docs/design/wireframes.html`, `plans/` and the committed icon set
  (the initial "DR" placeholder `assets/icon.svg` was replaced by the glyph B set in `141241d`).
- App icon set exists: `assets/icon/{appicon,appiconfg,appicon_monochrome}.svg`, `palette.json`
  and a composed `assets/icon.svg`, verified against both reference apps' house style.
- radio-browser.info API live-tested: `/json/stations/search?countrycode=GB&hidebroken=true` returns
  2 689 UK stations; `/json/stations/search` returns `stationuuid`, `name`,
  `url`, `url_resolved`, `favicon`, `codec`, `bitrate`, `hls`, `lastcheckok`, `clickcount`;
  `/json/url/{stationuuid}` resolves a stream URL at play time.
- Reference layouts to copy from: `/tmp/ref/workout-log-app` and `/tmp/ref/calorie-tracker-app`
  (identical shape): root props/props-lock/config files, `docs/`, `.github/` (10 workflows +
  ~50 scripts), `src/` 5 projects, `tests/` 3 projects.
- Kit facts: components under `src/Shields.UI/Components/*`; `AppScreen` slots Title/Subtitle/
  Actions/Toolbar/OnRefresh/BottomBar/Status; `ListRow(Text, Detail, Aside, Leading, Trailing,
  OnClick, Divider)`; `SearchField(Value, OnEnter, ResultText)`; `SegmentedControl` over
  `ThemePreference`; `EmptyState(Message, Hint)`; `LoadFailed(Message, OnRetry, RetryVariant)`;
  `Spinner(Label)`; tokens in `wwwroot/css/tokens.css` (apps keep no tokens of their own).

## Requirements

Each is checked by the requirements review, so make them testable.

1. `dotnet build DabRadio.slnx` succeeds with warnings-as-errors and zero warnings;
   `dotnet format DabRadio.slnx --verify-no-changes` passes.
2. Solution contains `src/DabRadio.App`, `src/DabRadio.Core`, `src/DabRadio.UI`,
   `src/DabRadio.UI.Stories`, `src/DabRadio.UI.Stories.Host` and `tests/DabRadio.Core.Tests`,
   `tests/DabRadio.UI.Tests`, `tests/DabRadio.E2E.Tests`; versions pinned in
   `Directory.Packages.props` (Shields.UI 2.2.0, BlazingStory 1.0.0-preview.107, bUnit 2.15.2,
   NUnit 5.0.0, Reqnroll 3.3.4, Appium 9.1.0); no lock files (as the reference apps).
3. Core: `RadioBrowserClient` fetches UK-only stations (`countrycode=GB`, `hidebroken=true`,
   name-ordered) with a descriptive User-Agent and parses records;
   `StationCache` serves from cache inside the 24h TTL, refetches after expiry, and degrades to
   the empty state when the first fetch fails with no cache.
4. UI: Home, Stations and Settings screens render every wireframe state (Home idle / playing / buffering /
   restored-paused; Stations list / searching / load-failed; Settings light + dark) using kit
   components only; Home card vertically centred; alphabetical SectionsHeader per letter.
5. Stories host builds and serves on port 5056 with `DAB Radio/`-prefixed stories for the three
   screens and their states in light + dark; `.github/scripts/check-story-layout.mjs` passes.
6. App launches on the Android emulator (API 36 AVD) to the Home screen; E2E smoke
   (`dotnet test tests/DabRadio.E2E.Tests --filter "Category=smoke"`) passes via
   `.github/scripts/e2e-local.sh`.
7. Full CI copied with DabRadio renames: all 10 workflows and `.github/scripts/*` including
   `check-docs.py`, `check-filler-comments.py`, `check-story-layout.mjs`, `readme-screenshots.mjs`,
   `app-icon.mjs`, emulator/E2E/release/upgrade sharding scripts and their tests;
   `dev-pipeline` (invoked by `pr-build`) runs build + format + unit tests; `pr-checks` checks the title, the semver label and vulnerable dependencies; docs checks pass.
8. GitHub repo `marty-shields/dab-radio-app` created, remote pushed, and the `main-build`
   workflow green on `main`.
9. Android manifest declares only what the scaffold needs (no media/foreground-service
   permissions yet — they arrive with the playback task); backup rules and extraction rules
   placeholders wired like the reference apps.
10. Cold start restores the last-tuned station paused on Home (no autoplay); Stations
    pull-to-refresh forces a cache refetch and updates the list.

## Seams and a test per requirement

| Req | Seam (type and method, endpoint or screen) | Test (file and name, new or existing) |
|---|---|---|
| 1 | `dotnet build` / `dotnet format` CLI | CI `dev-pipeline` build+format jobs (invoked by `pr-build`, copied workflow) |
| 2 | solution graph (`DabRadio.slnx`, csproj TFM/version props) | `tests/DabRadio.Core.Tests/SolutionLayoutTests.cs` `Projects_target_pinned_frameworks` (new) |
| 3 | `RadioBrowserClient.SearchAsync`, `StationCache.LoadAsync` | `tests/DabRadio.Core.Tests/RadioBrowserClientTests.cs` `Search_requests_uk_stations_only` + `Search_sets_descriptive_user_agent` (new); `StationCacheTests.cs` `Serves_cache_inside_ttl` / `Refetches_after_ttl` / `Empty_state_when_first_fetch_fails` (new), fixture `Fixtures/stations-search.json` (new) |
| 4 | Home/Stations/Settings Razor components | `tests/DabRadio.UI.Tests/Screens/HomePageTests.cs`, `StationsPageTests.cs`, `SettingsPageTests.cs` (new) incl. kit design checks from `Shields.UI.Testing` |
| 5 | stories host `http://localhost:5056` | `.github/scripts/check-story-layout.mjs` (copied) run by `story-layout` workflow (copied) |
| 6 | installed app on emulator | `tests/DabRadio.E2E.Tests/Features/Launch.feature` (new, `Category=smoke`) |
| 7 | copied workflows/scripts | `pr-checks` run on the PR; `.github/scripts/check-docs.py` (copied) passes |
| 8 | `git ls-remote origin main` + workflow run | verifier: manual/CI confirmation, no unit test |
| 9 | `Platforms/Android/AndroidManifest.xml` | `tests/DabRadio.UI.Tests/AndroidManifestTests.cs` `No_media_permissions_before_playback` (new) |
| 10 | Home/Stations pages + preferences store | `tests/DabRadio.UI.Tests/Screens/HomePageTests.cs` `Restores_last_station_paused`, `StationsPageTests.cs` `Pull_to_refresh_refetches_cache` (new) |

## Size

Production files expected to change: ~70 (scaffold: 5 projects + 3 test projects + root files +
`.github` copy). This exceeds the usual 5-file split guidance by nature of a scaffold; approved as
one task by Martin. Feature logic (playback) is deliberately **not** in this plan.

## Specification for screens

Wireframes: `docs/design/wireframes.html` (approved; full-size phones, light + dark, component map
table naming the kit component/token for every part).

- **Home** (`AppScreen`, Title "DAB Radio", Actions: Stations + Settings `IconButton`s): centred
  `Card` with station artwork (favicon `<img>` on `--color-secondary` tile fallback), name
  (`Typography Heading`), meta line (`MutedSmall`), transport `IconButton`×3 (prev, filled
  play/stop, next). States: idle (`EmptyState`), playing, buffering (`Spinner` in card).
- **Stations** (`AppScreen` with Back, `SearchField` in `Toolbar` with `ResultText`):
  `SectionHeader` per letter + `ListRow(Text, Detail)` rows, tap → start playback and return to
  Home. States: filled, searching, load-failed (`LoadFailed` + `AppButton Secondary`).
- **Settings** (`AppScreen` with Back): Appearance `SegmentedControl` over `ThemePreference`;
  Station data copy (radio-browser.info, 24h auto-refresh); version + attribution in `MutedSmall`.

## Out of scope

- Audio playback / Media3 / foreground service / notification (follow-up task, Option A).
- Favourites/presets, database, bundled seed, manual refresh control.
- Kit source changes (see `plans/02-ui-kit-playback-icons.md`); no kit fork inside this repo.
  Scaffold pins 2.1.0; the four icon-dependent widgets land last, against kit 2.2.0 when published
  or the kit branch via `-p:UseKitSource=true -p:KitPath=…` in the meantime.
- Final splash artwork (the scaffold only wires `assets/icon/` into `Resources/AppIcon`).
- Release signing secrets / release workflow execution.

## May touch (for the gate)

`*.razor`, layout CSS, `Stories`, `wwwroot`, `Directory.*.props`, `global.json`, `nuget.config`,
`.github/**` (full copy), `docs/**`, coverage baseline file (new, from first coverage run).

## Done means

- Build, format, Core + UI tests green locally; E2E smoke green on the emulator via `e2e-local.sh`.
- Stories served and layout check green; app installs and launches on the API 36 AVD.
- Repo pushed to `marty-shields/dab-radio-app`; `pr-checks` and `main-build` green.
- No raw controls or app-owned tokens anywhere; every screen part maps to a kit component/token
  per the wireframe component map.

## Resolved answers (Martin, latest round)

1. Playback: stubbed here; Media3/ExoPlayer is the follow-up task.
2. Kit icons: Martin runs that work in a separate agent now (factory-build on plan 02); this
   scaffold waits for the kit release on nuget.org and pins the published version from the start.
3. UK filter: yes — `countrycode=GB` + `hidebroken=true`; 2 689 stations, complete A–Z, no cap.
4. Cold start: restore the last-tuned station paused, no autoplay.
5. Stations pull-to-refresh: yes.
6. App icon: created now in `assets/icon/`; the scaffold wires it into `Resources/AppIcon`.

No open questions remain.
