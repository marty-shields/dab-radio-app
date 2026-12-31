Feature: Playback
  Play a station found by search and see the playing transport.

  # The device starts with a seeded list and last station (Given) so a scenario never waits on radio-browser.info:
  # on a cold emulator its first fetch can die in DNS and fail the scenario before playback begins. Picking a station
  # starts playback, so there is no separate Play tap.
  @smoke
  Scenario: Play a station
    Given the device holds a seeded station list and last station
    Then I am on Home titled "DAB Radio"
    When I open Stations and select the first station
    Then home shows playing transport within 30 seconds

  # Regression: a stalled stream or resolve used to leave the card on "Buffering" forever (and a foreground-service
  # permission gap killed the app in the 5-second promotion window); playback must end in playing or the error card.
  @smoke
  Scenario: Playback ends in playing or an error, never stuck buffering
    Given the device holds a seeded station list and last station
    Then I am on Home titled "DAB Radio"
    When I open Stations and select the first station
    Then home shows playing or a playback error within 90 seconds