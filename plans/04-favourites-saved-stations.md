# Plan: Favourites — saved stations with a Home star and a Favourites group on Stations

Type: feature
Repo: /home/martin/.t3/projects/dab-radio
Date: 2026-12-30
Source prompt: "lets use $plan to create 2 plans 1. to add in the radio streaming for real and remove the stub and 2. favourites and presets"

## Why
Listeners want the stations they love back in one tap. The single concept is "saved stations" (favourites): star the tuned station on Home, and the Stations screen shows a Favourites group first with the saved stations and the letter sections below for everything else — the grouped-list pattern from the calorie tracker's food search. Built after plan 03 so tapping a saved station plays real audio. Success: a star on Home saves/un-saves the current station; Stations lists saved stations under a "Favourites" heading with the letters beneath; saved entries survive station-data changes because playback resolves by uuid.

## What was decided (don't reopen)
- One concept, "saved stations", surfaced as Favourites; no numbered preset slots (round 2, q1a).
- Favouriting happens from the Home card only, not from list rows (round 3, q1) — this also removes the kit `ListRow` interactive-trailing gap; no kit change is needed.
- Un-favouriting is from the Home card too; there is no management screen (round 3, q1).
- Stations organisation is named groups, mirroring the calorie tracker's `FoodSearchView`: a "Favourites" group first, then the letter sections for everything not saved; saved rows are excluded from the letters so nothing shows twice. Variant A of the wireframes, approved by the user: "letters are better for browsing" (round 4).
- No filter chips or any other filter control on Stations; the search field stays the only filter (round 4).
- Search filters inside the groups (Favourites matches first); groups with no match are hidden; nothing matching anywhere shows the empty state (wireframes cell 2).
- With nothing saved the Favourites group is hidden entirely and the screen is exactly today's letter list; no placeholder for an empty Favourites group (wireframes cell 3).
- Alphabetical order inside each group; no manual ordering, no drag handles (round 2, q3c).
- Storage is a JSON file in app-private storage, not SQLite (round 2, q4b).
- A saved station that vanishes from the live list keeps its entry and goes through the normal play path; station data may change over time (name/favicon), so playback resolves the stream by uuid live and the UI shows live record data when the uuid is in the fresh list; playback failures log the reason (round 3, q2).
- Built sequentially after plan 03; tapping a saved station plays it via real playback (round 2, q6a).
- Approved wireframes: `docs/design/wireframes-favourites.html` (variant A), committed together with this plan.

## Already true in the code (checked; don't redo)
- `src/DabRadio.UI/Screens/StationsView.razor`: `SearchField` at top, stations grouped by letter with `SectionHeader Title="@section.Letter"` (line 26), `ListRow` per station with `OnClick` picking the station, `EmptyState` for no results — the grouping mechanism this plan reuses, with a Favourites group prepended.
- `src/DabRadio.UI/Screens/HomeView.razor`: home card for the tuned station (art, name, details, transport); no star yet.
- `src/DabRadio.Core/Services/ILastStationStore.cs` + `src/DabRadio.App/Services/PreferencesLastStationStore.cs`: JSON serialization precedent (`System.Text.Json`, `catch (JsonException) → null`), MAUI preferences storage.
- `src/DabRadio.App/MauiProgram.cs:25-26`: singleton registrations for store and player — the pattern to follow.
- Kit `Shields.UI` 2.2.0: `SectionHeader`, `ListRow`, `EmptyState`, `IconButton` with `IconName.Star` / `StarFilled` — all present; no kit work and no `FilterChips` in this plan.
- `src/DabRadio.Core/Services/IStationCache.cs` + `StationCache.cs`: 24 h-cached station list keyed by uuid — the source of live record data.
- E2E suite is `tests/DabRadio.E2E.Tests/Features/Launch.feature` only (Reqnroll, Steps/Support/Hooks layout).
- README screenshots checked in CI (`readme-screenshots.mjs --check` via `pr-build.yml`): Home and Stations visuals change here, so retake is part of the work.

## Requirements
1. `ISavedStationStore` in `src/DabRadio.Core/Services/`: `IReadOnlyList<Station> Saved { get; }`, `void Save(Station station)`, `void Remove(Station station)`; idempotent save; remove of an unsaved station is a no-op.
2. `FileSavedStationStore` in `src/DabRadio.Core/Services/` (moved from the App's Services as built: the `Core.Tests` seam cannot reference the MAUI App project): JSON file `favourites.json` in `FileSystem.AppDataDirectory` with `{ "version": 1, "stations": [...] }`; writes go to a temp file then move (atomic); a missing, unreadable or corrupt file yields an empty list, keeps a copy as `favourites.bad.json`, and logs a line.
3. `MauiProgram` registers `FileSavedStationStore` as `ISavedStationStore`; `DabRadio.UI.Stories/Samples/` gains an in-memory sample store for stories.
4. `HomeView` shows a star `IconButton` (kit `Star` outline when unsaved, `StarFilled` when saved, TestId `favourite`) on the tuned station's card; tapping toggles saved state for that station; the star is absent in the empty (no station) state.
5. `StationsView` shows a "Favourites" `SectionHeader` group first with the saved stations (alphabetical), then the letter `SectionHeader`s for the stations that are not saved; saved stations are excluded from the letter groups.
6. A search query filters inside the groups (Favourites matches first); groups left with no match are hidden; when nothing matches anywhere the screen shows the kit `EmptyState` "No stations match" with no hint (owner decision: title only) (TestId `stations-empty`, reusing the existing no-results state).
7. With zero saved stations the Favourites group is not rendered at all and the screen is today's letter list; no empty-state placeholder for the empty group.
8. Resilience: saved entries are keyed by `StationUuid`; when the fresh station list contains the uuid, the Home card and the Favourites group show the live record (name, details, favicon), otherwise the saved snapshot; a saved station missing from the live list keeps its entry and playing it goes through plan 03's retry/error path.
9. UI copy uses "Favourites" (British spelling) everywhere; no "Favorites" string is introduced.
10. Stories: `Home.stories.razor` gains saved and unsaved star states; `Stations.stories.razor` shows the Favourites group above the letters; README screenshots retaken for Home and Stations (light + dark).
11. E2E: a `Favourites.feature` scenario searches a known station, tunes it, stars it on Home, confirms it appears under the Favourites group and not under its letter, then un-stars and confirms it returns to the letters.

## Seams and a test per requirement
| Req | Seam (type and method, endpoint or screen, CLI command) | Test (file and name, new or existing) |
|---|---|---|
| 1, 2 | `FileSavedStationStore` save/remove/load/corrupt | `tests/DabRadio.Core.Tests/SavedStationStoreTests.cs` (new): round-trip, idempotency, atomic write, corrupt file → empty + `.bad` copy |
| 3 | Stories sample store behind `Home.stories.razor` | story-layout check in `pr-build.yml`; the new UI tests below run against the sample store |
| 4 | `HomeView` star | `tests/DabRadio.UI.Tests/HomeViewTests.cs` (new with plan 03 or extended): star toggles and reflects saved state |
| 5 | `StationsView` group order | `tests/DabRadio.UI.Tests/StationsViewTests.cs` (new): Favourites group first with saved only; saved stations absent from letter groups |
| 6 | `StationsView` with a query | `tests/DabRadio.UI.Tests/StationsViewTests.cs` (new): matches inside groups, empty groups hidden, zero-match EmptyState copy |
| 7 | `StationsView` with no saved stations | `tests/DabRadio.UI.Tests/StationsViewTests.cs` (new): no Favourites header, letters as today |
| 8 | `StationsView` / `HomeView` merge with cache | UI tests: live record wins over snapshot when uuid present; snapshot shown when absent |
| 9 | grep gate | `python3 .github/scripts/check-docs.py` plus a repo grep in the PR review; no new "Favorites" string |
| 10 | stories + README check | `pr-build.yml` story-layout + `readme-screenshots.mjs --check` |
| 11 | E2E | `tests/DabRadio.E2E.Tests/Features/Favourites.feature` (new) |

## Implementation steps
1. `ISavedStationStore` + `FileSavedStationStore` + stories sample; DI registration in `MauiProgram`.
2. `HomeView.razor` + `HomePage.razor`: star IconButton, toggle wiring through the store; re-render on toggle.
3. `StationsView.razor`: build the group list (Favourites with the saved stations, then letter groups of the remainder), render a `SectionHeader` per group with its `ListRow`s; exclude saved stations from the letter groups.
4. Query filtering inside the groups with empty groups hidden and the zero-match EmptyState.
5. Resilience merge: Home card and Favourites group prefer the live record by uuid from `IStationCache`.
6. Stories updates + README screenshot retake (`node .github/scripts/readme-screenshots.mjs http://localhost:5056 <chrome>`).
7. Unit tests for the store and both views; E2E `Favourites.feature` + steps; run `.github/scripts/e2e-local.sh` for the new feature.
8. Docs: `docs/e2e-tests.md` line for the Favourites feature; gates `.github/scripts/lint-ci.sh` and `python3 .github/scripts/check-docs.py`.

## Out of scope
- Filter chips or any filter control on Stations (the user removed them, round 4).
- Stars or favours on station list rows (moved to Home by the user).
- Manual ordering, drag handles, numbered preset slots, management screen, sync or export.
- Any kit change: every component needed already ships in Shields.UI 2.2.0.
- Playback itself (plan 03).

## Size
Production files expected to change: ~10 (store interface + impl + sample, DI, home pair, stations view, stories pair). Single cohesive feature; no split needed.

## Specification for screens (UI changes only)
- Home, tuned: card as today plus a star IconButton at the card's top-right; outline star = unsaved, filled = saved; light and dark per tokens.
- Home, idle: unchanged, no star.
- Stations, nothing saved: unchanged letter list (search, letter sections, rows).
- Stations, with saved stations: "Favourites" `SectionHeader` first with the saved rows alphabetical, then the letter `SectionHeader`s for the remainder.
- Stations, with a query: groups narrowed to matches, Favourites first; groups without a match hidden; nothing matching shows `EmptyState` "No stations match", title only (owner decision, no hint).
- Notification/lock screen: unchanged by this plan.

## Open questions
- E2E stability against the live radio-browser list: recommended default — search "BBC Radio 1", take the first row, 30 s waits; the scenario fails if radio-browser.info is unreachable, accepted because CI has network and the existing E2E already depends on the app's live list load.
- Zero-match copy: owner decided the title "No stations match" only, no hint (the recommended default with hint "Try another word." was superseded by that decision).

## Done means
- Tapping the Home star saves the tuned station: it appears under the Favourites group and leaves its letter group; un-starring returns it to the letters.
- A query narrows inside the groups with empty groups hidden; with nothing saved the screen is today's letter list.
- Saved entries survive station-data changes (uuid-keyed live merge) and vanish-proof playback attempts log the reason via plan 03.
- Unit, UI and E2E tests above pass; `lint-ci.sh`, `check-docs.py`, story-layout and README screenshot checks pass in CI; no "Favorites" string anywhere.
