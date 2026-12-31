---
$attribute: CustomPage(StoryTitles.Prefix + "/Screens/PodcastEpisodes/Overview")
---

# Podcast episodes

A show's episode list, fetched from its RSS feed each time it opens. View: `PodcastEpisodesView`; page: `PodcastEpisodesPage`.

| Part | Content |
|---|---|
| Top bar | Back arrow (returns to the Podcasts tab); the show's name as the title. |
| Show head | The artwork icon stand-in beside the show's name and its author, above the episodes; hidden while no show is loaded. |
| List | One two-line `ListRow` per episode in feed order, newest first — title, then the published date ("d MMM yyyy") — with the duration ("48 min") as the aside, "N min left" while the episode is in progress, or a **SuccessBadge** "Watched" at the row's end once it is watched; entries without a usable enclosure are skipped. |
| Loading | `Spinner` "Loading episodes…" while the show is resolved and its feed fetched. |
| Load failed | `LoadFailed` with a Secondary **Try again** that resolves and fetches again, when the show cannot be resolved or the feed fails. |
| Empty | `EmptyState` "No episodes" when the feed holds nothing playable. |
| Pick | Tapping an episode plays it — resuming at its saved position, or, past its end, marking it watched with a toast — and returns to the Podcasts tab. |

States: [Loaded](./?path=/story/dab-radio-screens-podcastepisodes--loaded) · [Load failed](./?path=/story/dab-radio-screens-podcastepisodes--load-failed)

`data-testid`: `back`, `show-name`, `show-author`, `episodes-loading`, `episodes-failed-error`, `episodes-failed-retry`, `episodes-empty`, `episode-<id>`, `watched`.
