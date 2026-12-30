# Plan: Add playback icons to the Shields.UI kit (Play, Pause, SkipPrevious, SkipNext, Radio)

Type: feature

Repo this plan lands in: **app-ui-kit** (`/tmp/ref/app-ui-kit`, GitHub `marty-shields/app-ui-kit`),
not the dab-radio repo. It unblocks the DAB Radio scaffold's transport buttons and Stations icon
(`plans/01-scaffold-dab-radio-app.md`, open question 2).

## Why

DAB Radio's Home transport (previous / play-stop / next) and its Stations top-bar button need
icons the kit doesn't have: `IconName` today carries 22 glyphs (Settings, Back, Close, Delete,
Chevron, Search, Up, Down, Edit, Check, Record, Note, Calendar, Today, Scan, Plus, Minus,
ChevronLeft, Star, StarFilled, BarChart) and none of them fit. The kit's rule for gaps is that a
missing component or icon goes into the kit, not into an app, so this is a small kit feature PR
rather than app-local SVGs.

## What was decided (don't reopen)

- Add five values to `IconName`: `Play`, `Pause`, `SkipPrevious`, `SkipNext`, `Radio` — separate
  Play and Pause values (the app toggles between them); no single toggling icon.
- Glyphs are Material Symbols **Outlined, weight 400**, 24px, matching `Icon.razor`'s existing
  convention: one `<path d="…">` inside `viewBox="0 -960 960 960"`. Standard glyph names:
  `play_arrow`, `pause`, `skip_previous`, `skip_next`, `radio`.
- No new components, no token or theme changes, no other icons.
- Kit versioning is automatic: `release.yml` + `.github/scripts/next-version.sh` compute the next
  version from `semver:major|minor|patch` labels on merged PRs since the last `v*` tag. This PR
  gets exactly one label: **`semver:minor`** → publishes as 2.2.0.
- dab-radio consumes it afterwards by bumping `Directory.Packages.props` from 2.1.0 to 2.2.0
  (follow-up in the dab-radio repo, not in this PR). Until then dab-radio builds with
  `-p:UseKitSource=true -p:KitPath=../app-ui-kit`.

## Already true in the code (checked; don't redo)

- `src/Shields.UI/Components/Actions/IconName.cs` — the enum, with XML doc comments naming each
  Material Symbols glyph in parentheses.
- `src/Shields.UI/Components/Actions/Icon.razor` — single-path renderer,
  `viewBox="0 -960 960 960"`, "Material Symbols Outlined, weight 400, 24px" comment; path lookup
  lives beside it.
- `src/Shields.UI/Components/Actions/IconButton.razor` + `IconSize` / `IconTone` /
  `IconButtonStyle` enums — new icons inherit sizes/tones/styles for free.
- `tests/Shields.UI.Tests/Components/Actions/IconTests.cs` — existing bUnit suite for `Icon`.
- Stories live under `src/Shields.UI.Stories/Stories/Components/…`; layout is checked by
  `.github/scripts/check-story-layout.mjs` in the `story-layout` workflow.
- Release pipeline: `.github/workflows/release.yml` packs Shields.UI / Shields.UI.Stories /
  Shields.UI.Testing and pushes packages; requires exactly one `semver:*` label per merged PR.

## Requirements

Each is checked by the requirements review, so make them testable.

1. `IconName` gains `Play`, `Pause`, `SkipPrevious`, `SkipNext`, `Radio`, each with an XML doc
   comment naming its Material Symbols glyph, in the existing style.
2. `Icon` renders all five values at `IconSize.Default` and `IconSize.Small`, for every
   `IconTone`, in light and dark themes (via stories, not app code).
3. `IconTests` covers the five new values: path resolves (non-empty), paths are unique across the
   enum, and the rendered `<svg>` carries the path.
4. An `Icon` story page (or the existing one) shows the five new icons at both sizes and both
   themes; `check-story-layout.mjs` passes on the stories host.
5. `dotnet build Shields.UI.slnx` succeeds with warnings-as-errors; `dotnet format …
   --verify-no-changes` passes; the full kit test suite passes unchanged plus the new cases.
6. The PR is opened against `marty-shields/app-ui-kit` with exactly one `semver:minor` label;
   after merge, the release workflow produces tag `v2.2.0` and pushed packages.

## Seams and a test per requirement

| Req | Seam (type and method, endpoint or screen) | Test (file and name, new or existing) |
|---|---|---|
| 1 | `IconName` enum compile surface | `tests/Shields.UI.Tests/Components/Actions/IconTests.cs` `New_playback_values_have_paths` (new) |
| 2 | `Icon` component render | `tests/Shields.UI.Tests/Components/Actions/IconTests.cs` `Renders_new_icons_at_both_sizes` (new) + story page (req 4) |
| 3 | `Icon` path lookup | `tests/Shields.UI.Tests/Components/Actions/IconTests.cs` `Paths_are_unique` (new) |
| 4 | stories host `http://localhost:5056` | `.github/scripts/check-story-layout.mjs` (existing) via `story-layout` workflow |
| 5 | `dotnet build` / `dotnet test` / `dotnet format` CLI | CI `build-and-test` + `pr-checks` workflows (existing) |
| 6 | GitHub PR labels + release workflow | verifier: PR shows one `semver:minor` label; release run tags `v2.2.0` |

## Size

Production files expected to change: 4 (`IconName.cs`, the path map in/next to `Icon.razor`, one
stories file, one test file). Within the 5-file guidance.

## Specification for screens

- Kit stories `Icon` page: a row per new icon at `IconSize.Default` and `IconSize.Small`, in both
  themes, alongside the existing 22 icons.
- No app screens change in this plan; dab-radio's wireframe transport/Stations buttons start using
  the new values once 2.2.0 is published (or immediately via the kit-source switch).

## Out of scope

- Filled or rounded Material Symbols variants; animated/toggling icons.
- Any new component, token, theme or documentation site change.
- Any dab-radio repo change (the package bump is a separate follow-up there).
- Back-compat shims: adding enum values is additive; consumers with exhaustive switches on
  `IconName` are checked by the kit build itself.

## May touch (for the gate)

`src/Shields.UI/Components/Actions/*`, `src/Shields.UI.Stories/Stories/Components/Actions/*`,
`tests/Shields.UI.Tests/Components/Actions/IconTests.cs`. Nothing else.

## Done means

- PR merged with `semver:minor`; tag `v2.2.0` exists and Shields.UI 2.2.0 is pushed to the feed.
- Stories show the five icons in both themes; layout check and all kit tests green.
- dab-radio can drop the `UseKitSource` switch by bumping to 2.2.0 (follow-up task noted there).

## Open questions

None — glyph set, naming, label and consumption strategy are all decided above. If Martin prefers
a different glyph (e.g. `play_circle` instead of `play_arrow`), say so before the PR is opened.