---
$attribute: CustomPage(StoryTitles.Prefix + "/Screens/PodcastSearch/Overview")
---

# Podcast search

The podcast search: iTunes show search plus the saved shows. View: `PodcastSearchView`; page: `PodcastSearchPage`.

| Part | Content |
|---|---|
| Top bar | Back arrow (returns to the Podcasts tab); title "Podcasts"; a `SearchField` in the toolbar. The search runs when the keyboard's search key is pressed, not on every keystroke; an emptied field cancels the pending answer. |
| Favourites | Saved shows form a "Favourites" `SectionHeader` first, alphabetical by name, shown even with an empty field; they are left out of the results. |
| Results | One two-line `ListRow` per iTunes hit — show name, then the author — in the order iTunes returned them, capped at 25. |
| Zero matches | "No podcasts match" `EmptyState` (title only) when the results and the favourites are both empty. |
| Loading | `Spinner` "Loading podcasts…" while the search runs. |
| Load failed | `LoadFailed` with a Secondary **Try again** that re-runs the query the field holds. |
| Pick | Tapping a row opens the show's episode list. |

States: [Results](./?path=/story/dab-radio-screens-podcastsearch--results) · [Zero matches](./?path=/story/dab-radio-screens-podcastsearch--zero-matches) · [Load failed](./?path=/story/dab-radio-screens-podcastsearch--load-failed)

`data-testid`: `podcast-search`, `podcasts-loading`, `podcasts-failed-error`, `podcasts-failed-retry`, `podcasts-empty`, `podcast-<id>`.
