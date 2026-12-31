---
$attribute: CustomPage(StoryTitles.Prefix + "/Screens/Stations/Overview")
---

# Stations

The alphabetical list of UK stations, from [radio-browser.info](https://www.radio-browser.info) and cached for 24 hours. View: `StationsView`; page: `StationsPage`.

| Part | Content |
|---|---|
| Top bar | Back arrow; title "Stations"; a `SearchField` in the toolbar, filtering the list as you type, with a result count. |
| Favourites | Saved stations form a "Favourites" `SectionHeader` first, alphabetical by name, showing their live records; they are left out of the letter groups. |
| List | One section per first letter (`SectionHeader`), then a two-line `ListRow` per station — name, then its detail line (format and bitrate, or just the format) — and a chevron. Pull to refresh re-fetches. |
| Search | Case-insensitive filter on the station name, inside each group; groups without a match hide. "No stations match" `EmptyState` (title only) when nothing matches. |
| Loading | `Spinner` "Loading stations…" while the cache loads or fetches. |
| Load failed | `LoadFailed` with a Secondary **Try again** that re-fetches. |
| Empty | `EmptyState` "No stations found" with the hint "Pull down to refresh the list" when the list is empty — for example the first fetch failed and nothing was ever cached. |
| Pick | Tapping a row starts playback, saves it as the last station and returns to Home. |

States: [Alphabetical](./?path=/story/dab-radio-screens-stations--alphabetical) · [Favourites](./?path=/story/dab-radio-screens-stations--favourites) · [Searching](./?path=/story/dab-radio-screens-stations--searching) · [No matches](./?path=/story/dab-radio-screens-stations--no-matches) · [Loading](./?path=/story/dab-radio-screens-stations--loading) · [Load failed](./?path=/story/dab-radio-screens-stations--load-failed) · [Empty](./?path=/story/dab-radio-screens-stations--empty)

`data-testid`: `search`, `stations-loading`, `stations-failed-error`, `stations-failed-retry`, `stations-empty`, `station-<uuid>`.
