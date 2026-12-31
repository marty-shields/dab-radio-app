---
$attribute: CustomPage(StoryTitles.Prefix + "/Screens/Podcasts/Overview")
---

# Podcasts

The app's second tab: the playing episode, or nothing yet. View: `PodcastView`; page: `PodcastPage`.

| Part | Content |
|---|---|
| Top bar | Back arrow hidden on the tab; title "Podcasts"; an **IconButton** "Settings" (gear icon) at the top right. |
| Bottom nav | The kit's `BottomNav`: **Radio** (opens the Radio tab) and **Podcasts** (current), with the raised **Search** button opening the podcast search. |
| Idle | `EmptyState`: "No episode selected" and the hint "Use the Search button to find a podcast and pick an episode". |
| Playing | A `Card` (test id `now-playing`) with the icon artwork stand-in, the episode title, a "show · date · duration" line (each part omitted when the feed lacks it), then a single play/pause **IconButton** — the podcast transport has no previous or next. |
| Saved | The episode's show's star, an **IconButton** at the card's top-right: an outline star ("Save show") when unsaved, a filled one ("Saved") when saved; tapping saves (looking the show up when needed) or unsaves it. |
| Favourites | Saved shows under the card, alphabetical, as a "Favourites" `SectionHeader` plus one `ListRow` each; tapping a row opens the show's episode list. The section hides when nothing is saved. |
| Paused | The same card with a Play icon; this is also what a cold start restores — the last episode, paused, never autostarted. |
| Buffering | The card with a `Spinner` "Buffering…" where the transport is. |
| Failed | "Playback failed", the error reason and a filled **IconButton** retry that plays the episode again. |

States: [Playing](./?path=/story/dab-radio-screens-podcasts--playing) · [Empty](./?path=/story/dab-radio-screens-podcasts--empty)

`data-testid`: `settings`, `podcast-idle`, `now-playing`, `favourite`, `episode-name`, `episode-details`, `podcast-buffering`, `podcast-error`, `podcast-error-reason`, `podcast-retry`, `play`, `stop`, `bottom-nav`, `nav-radio`, `nav-podcasts`, `add-button`; the favourites rows use `podcast-<id>` as on the podcast search screen.
