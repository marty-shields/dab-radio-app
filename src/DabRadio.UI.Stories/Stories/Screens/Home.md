---
$attribute: CustomPage(StoryTitles.Prefix + "/Screens/Home/Overview")
---

# Home

The app's opening screen: the last tuned station, or nothing yet. View: `HomeView`; page: `HomePage`.

| Part | Content |
|---|---|
| Top bar | Back arrow hidden on Home; title "DAB Radio"; an **IconButton** "Settings" (gear icon) at the top right. |
| Bottom nav | The kit's `BottomNav`: **Radio** (current), a raised **Search** button that opens the Stations screen, and **Podcasts** (opens the [Podcasts](./Podcasts.md) tab). |
| Idle | `EmptyState`: "No station selected" and the hint "Use the Search button to find a station to start listening". |
| Playing | A `Card` (test id `now-playing`) with the station's artwork (its favicon over a secondary tile), its name and detail line, then the transport: **IconButton**s Previous, Play/Pause and Next, centred. |
| Saved | The tuned station's star, an **IconButton** at the card's top-right: an outline star ("Save station") when unsaved, a filled one ("Saved") when saved; tapping saves or unsaves the station. |
| Favourites | Saved stations under the card, alphabetical, as a "Favourites" `SectionHeader` plus one `ListRow` each; tapping a row tunes the station. The section hides when nothing is saved. |
| Paused | The same card with a Play icon; this is also what a cold start restores — the last station, paused, never autostarted. |
| Buffering | The card with a `Spinner` "Buffering…" where the transport is; taps are ignored. |
| Previous / Next | Walk the alphabetical station list, wrapping at the ends, and tune to the neighbour and play it. |

The transport is a stub: `FakeStationPlayer` changes state and nothing plays yet; the real Media3 player arrives with the playback feature.

States: [Idle](./?path=/story/dab-radio-screens-home--idle) · [Playing](./?path=/story/dab-radio-screens-home--playing) · [Paused](./?path=/story/dab-radio-screens-home--paused) · [Buffering](./?path=/story/dab-radio-screens-home--buffering) · [Saved](./?path=/story/dab-radio-screens-home--saved) · [Favourites](./?path=/story/dab-radio-screens-home--favourites)

`data-testid`: `settings`, `home-idle`, `now-playing`, `favourite`, `station-name`, `station-details`, `home-buffering`, `previous`, `play`, `stop`, `next`, `bottom-nav`, `nav-radio`, `nav-podcasts`, `add-button`; the favourites rows use `station-<uuid>` as on the Stations screen.
