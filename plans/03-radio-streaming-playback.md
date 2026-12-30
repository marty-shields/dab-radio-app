# Plan: Real radio streaming playback behind IStationPlayer

Type: feature
Repo: /home/martin/.t3/projects/dab-radio
Date: 2026-12-30
Source prompt: "lets use $plan to create 2 plans 1. to add in the radio streaming for real and remove the stub and 2. favourites and presets"

## Why
The app can tune and list UK stations from radio-browser.info but makes no sound: `FakeStationPlayer` holds state and the play button is a stub. Martin wants real internet-stream playback (option A from the scaffold decisions), with background playback and lock-screen controls, and wants the stub gone from the app while the fake stays for tests and stories. Success: tapping Play on a station produces audible streaming audio on a device, survives the app going background via a foreground service, and fails visibly with a reason when a stream is dead.

## What was decided (don't reopen)
- Streaming only via radio-browser.info streams; no DAB+ hardware tuning or decoding (round 1, q1a; carried scaffold decision).
- Audio focus: gain on start, pause on focus loss (calls etc.), no auto-resume (round 1, q2a).
- Stream failure: retry automatically every 5 seconds for up to 1 minute, then an inline error state on the home card with a Retry button, staying on the station (round 1, q3a + his addition).
- Notification / lock-screen controls: play/pause only (round 1, q4a). Station title shows as part of the media session, inherent to it.
- Keep the `IStationPlayer` interface; add a real Media3/ExoPlayer implementation behind it; keep the fake player for unit tests and stories (round 1, q5a).
- Verification: unit tests on the player state machine plus E2E asserting UI state; no audio assertions in CI (round 1, q6a).
- New packages approved by the user with the plan: `Xamarin.AndroidX.Media3.ExoPlayer` 1.11.1 and `Xamarin.AndroidX.Media3.Session` 1.11.1 (debrief question 4).
- Playback failures are logged with the reason and the station uuid (debrief question 2, shared with plan 04).

## Already true in the code (checked; don't redo)
- `src/DabRadio.Core/Services/IStationPlayer.cs`: `IStationPlayer` with `Current`, `State` (`PlayerState`: Stopped/Buffering/Playing), `Play(Station)`, `Stop()`, `Show(Station)`.
- `src/DabRadio.UI/Playback/FakeStationPlayer.cs`: the stub; registered at `src/DabRadio.App/MauiProgram.cs:26` (`AddSingleton<IStationPlayer, FakeStationPlayer>`).
- `src/DabRadio.Core/Services/IRadioBrowserClient.cs` + `RadioBrowserClient.cs`: only `SearchAsync`; no stream-URL resolution exists.
- `src/DabRadio.UI/Screens/HomeView.razor`: home card with empty state, Buffering spinner (`home-buffering`), transport IconButtons prev/play-stop/next with TestIds; no error branch yet.
- `src/DabRadio.UI/Screens/HomePage.razor`: injects `IStationPlayer`, `IStationCache`, `ILastStationStore`; cold start restores last station paused; `Play` also saves the last station.
- `src/DabRadio.App/Diagnostics/AndroidDiagnostics.cs` + `src/DabRadio.App/Logging`: `Log` source with `ProcessStarted`, `ActivityCreated`, `ActivityStarted` lines used by release smoke.
- `src/DabRadio.App/Platforms/Android/AndroidManifest.xml`: only `INTERNET` permission; minSdk 36, targetSdk 37.
- `Directory.Packages.props`: central package management (`ManagePackageVersionsCentrally`).
- Kit `Shields.UI` 2.2.0 already ships playback icons (`IconName.Play`, `Pause`, `SkipPrevious`, `SkipNext`) — no kit work in this plan.
- README screenshots are checked in CI (`readme-screenshots.mjs --check` via `pr-build.yml`): Home visuals change here, so retake is part of the work.

## Requirements
1. `Media3StationPlayer` in `src/DabRadio.App/Services/` implements `IStationPlayer` with Media3 ExoPlayer: `Play` resolves the stream URL, prepares the player (Buffering), and reaches Playing when ready; `Stop` stops sound and keeps the station tuned; `Show` tunes without playing.
2. `IStationPlayer` gains `event Action? StateChanged` and `PlayerState.Failed` plus `string? ErrorReason`; every transition raises the event; `FakeStationPlayer` raises it too; `HomePage` subscribes and re-renders on it.
3. `IRadioBrowserClient` gains `Task<ReadResult<string>> ResolveStreamAsync(Station station, CancellationToken cancellationToken = default)`; `RadioBrowserClient` implements it as GET `https://all.api.radio-browser.info/json/url/{uuid}` per play with no cache; failures return a `ReadResult` error carrying the reason.
4. Retry window: on resolve or playback failure the player retries every 5 seconds for up to 60 seconds; a success mid-window cancels retries and plays; after the window the player is `Failed` with `ErrorReason`; any `Play` or `Show` resets the window and the error.
5. Audio focus is gained on play and playback pauses on focus loss with no auto-resume.
6. A foreground `MediaSessionService` (androidx.media3.session) runs while playing: notification shows station title and play/pause only; the service starts on play and stops on stop; `POST_NOTIFICATIONS` is requested at the first play tap; `FOREGROUND_SERVICE_MEDIA_PLAYBACK` and the service are declared in `Platforms/Android/AndroidManifest.xml`.
7. Playback logging: `Log` gains lines for play requested, playback started (station uuid), playback failed (station uuid + reason) and service started; every failure path logs the reason.
8. `HomeView` shows an error branch when `State == PlayerState.Failed`: a message, the error reason, and a Retry button (TestIds `home-error`, `home-retry`) that replays the tuned station; the Buffering spinner and transport are unchanged otherwise.
9. Packages `Xamarin.AndroidX.Media3.ExoPlayer` 1.11.1 and `Xamarin.AndroidX.Media3.Session` 1.11.1 are added to `Directory.Packages.props` and referenced from `DabRadio.App.csproj` only.
10. `MauiProgram` registers `Media3StationPlayer` as `IStationPlayer` in place of `FakeStationPlayer`; `FakeStationPlayer` stays in `DabRadio.UI/Playback` for stories and unit tests.
11. Cold start still restores the last tuned station paused and never autoplays (existing `HomePage.OnInitialized` behaviour preserved).
12. Stories: `Home.stories.razor` gains playing and failed states driven by the fake player; README screenshots retaken for Home (light + dark).
13. E2E: a `Playback.feature` scenario tunes a station found by search, taps Play, and asserts the home card reaches the playing transport (Stop button) within a generous timeout.

## Seams and a test per requirement
| Req | Seam (type and method, endpoint or screen, CLI command) | Test (file and name, new or existing) |
|---|---|---|
| 1, 2, 4, 10 | `Media3StationPlayer` state machine via injected fake ExoPlayer seam, and `FakeStationPlayer.StateChanged` | `tests/DabRadio.Core.Tests/PlaybackStateTests.cs` (new): transitions, retry window timing with injected clock, reset on Play/Show |
| 3 | `RadioBrowserClient.ResolveStreamAsync` against a stubbed HTTP handler | `tests/DabRadio.Core.Tests/RadioBrowserClientTests.cs` (new or existing): url shape, error reason on failure |
| 5 | `Media3StationPlayer` focus listener | Manual device check (emulator call substitute); no CI seam |
| 6, 7 | `MediaSessionService` + `Log` lines | Manual device check; `release-smoke.sh` unchanged until a follow-up adds service lines |
| 8 | `HomeView` failed branch | `tests/DabRadio.UI.Tests/HomeViewTests.cs` (new): failed state shows message, reason, Retry; Retry raises OnPlay |
| 11 | `HomePage.OnInitialized` restore | Existing UI tests cover cold start (keep passing) |
| 12 | `Home.stories.razor` + README check | `pr-build.yml` story-layout + `readme-screenshots.mjs --check` |
| 13 | E2E | `tests/DabRadio.E2E.Tests/Features/Playback.feature` (new) |

## Implementation steps
1. `Directory.Packages.props` + `DabRadio.App.csproj`: add the two Media3 packages (verify the Session binding id on NuGet at implementation; see Open questions).
2. `IRadioBrowserClient` + `RadioBrowserClient`: add `ResolveStreamAsync`.
3. `IStationPlayer`: add `StateChanged`, `PlayerState.Failed`, `ErrorReason`; update `FakeStationPlayer` to raise the event.
4. `src/DabRadio.App/Services/Media3StationPlayer.cs`: ExoPlayer wiring, retry window (5 s × 60 s), focus handling, state transitions, failure logging.
5. `src/DabRadio.App/Services/PlaybackSessionService.cs` + manifest: MediaSessionService, notification (play/pause only), permissions, runtime notification request at first play.
6. `MauiProgram.cs`: swap the registration to `Media3StationPlayer`.
7. `HomePage.razor` + `HomeView.razor`: subscribe to StateChanged; failed branch with Retry; star-free (plan 04 adds it).
8. Logging source + `AndroidDiagnostics`: playback log lines.
9. `Home.stories.razor`: playing and failed samples; retake README screenshots (`node .github/scripts/readme-screenshots.mjs http://localhost:5056 <chrome>`).
10. `tests/DabRadio.Core.Tests` + `tests/DabRadio.UI.Tests`: state machine, client resolve, HomeView failed branch.
11. `tests/DabRadio.E2E.Tests/Features/Playback.feature` + steps; run `.github/scripts/e2e-local.sh` for the new feature.
12. Docs: `docs/e2e-tests.md` line for the Playback feature; gates: `.github/scripts/lint-ci.sh`, `python3 .github/scripts/check-docs.py`.

## Out of scope
- DAB+ hardware tuning or decoding.
- Prev/next buttons in the notification or lock screen.
- Stream caching, offline playback, audio recording, equaliser.
- Favourites/presets (plan 04).

## Size
Production files expected to change: ~14 (player, service, manifest, DI, client, interface, fake, home pair, logging, stories, csproj/props). More than 5 and touches both core logic and UI; the split the template would force is player vs its only screen, which are one feature, so it stays one plan per the user's request for one streaming plan.

## Specification for screens (UI changes only)
- Home, tuned + playing: unchanged card (art, name, details, transport with Stop).
- Home, tuned + buffering: existing spinner branch.
- Home, tuned + failed: card shows an error message line, the error reason in muted small text, and a Retry IconButton; transport hidden while failed; light and dark per tokens.
- Home, idle/empty: unchanged.
- Notification: station title, play/pause only.

## Open questions
- Media3 Session binding package id: recommended default `Xamarin.AndroidX.Media3.Session` 1.11.1; if NuGet shows a different id at implementation time, use the id that ships `androidx.media3.session` at 1.11.1 and note the substitution in the PR.
- `POST_NOTIFICATIONS` request timing: recommended default at the first Play tap (not at startup, to avoid asking before the user plays anything).

## Done means
- A device plays a station audibly after tapping Play; backgrounding keeps audio and shows the notification; lock screen shows play/pause only.
- A dead stream retries for a minute then shows the home error with a reason; Retry works.
- Unit, UI and E2E tests above pass; `lint-ci.sh`, `check-docs.py`, `pr-checks`, story-layout and README screenshot checks pass in CI.
- `MauiProgram` no longer registers `FakeStationPlayer`; the fake remains only for tests and stories.