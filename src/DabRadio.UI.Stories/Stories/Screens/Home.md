---
$attribute: CustomPage(StoryTitles.Prefix + "/Screens/Home/Overview")
---

# Home

The app's opening screen: the last tuned station, or nothing yet. View: `HomeView`; page: `HomePage`.

| Part | Content |
|---|---|
| Top bar | Back arrow hidden on Home; title "DAB Radio"; an **IconButton** "Stations" (list icon) and "Settings" (gear icon) at the top right. |
| Idle | `EmptyState`: "No station selected" and the hint "Open Stations and pick one to start listening". |
| Playing | A `Card` (test id `now-playing`) with the station's artwork (its favicon over a secondary tile), its name and detail line, then the transport: **IconButton**s Previous, Play/Pause and Next, centred. |
| Saved | The tuned station's star, an **IconButton** at the card's top-right: an outline star ("Save station") when unsaved, a filled one ("Saved") when saved; tapping saves or unsaves the station. |
| Paused | The same card with a Play icon; this is also what a cold start restores — the last station, paused, never autostarted. |
| Buffering | The card with a `Spinner` "Buffering…" where the transport is; taps are ignored. |
| Previous / Next | Walk the alphabetical station list, wrapping at the ends, and tune to the neighbour and play it. |

The transport is a stub: `FakeStationPlayer` changes state and nothing plays yet; the real Media3 player arrives with the playback feature.

States: [Idle](./?path=/story/dab-radio-screens-home--idle) · [Playing](./?path=/story/dab-radio-screens-home--playing) · [Paused](./?path=/story/dab-radio-screens-home--paused) · [Buffering](./?path=/story/dab-radio-screens-home--buffering) · [Saved](./?path=/story/dab-radio-screens-home--saved)

`data-testid`: `stations`, `settings`, `home-idle`, `now-playing`, `favourite`, `station-name`, `station-details`, `home-buffering`, `previous`, `play`, `stop`, `next`.
