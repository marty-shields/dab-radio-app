Feature: Playback
  Play a station found by search and see the playing transport.

  @smoke
  Scenario: Play a station
    Then I am on Home titled "DAB Radio"
    When I open Stations and select the first station
    And I tap Play
    Then home shows playing transport within 30 seconds

  # Regression: a stalled stream or resolve used to leave the card on "Buffering" forever (and a foreground-service
  # permission gap killed the app in the 5-second promotion window); playback must end in playing or the error card.
  @smoke
  Scenario: Playback ends in playing or an error, never stuck buffering
    Then I am on Home titled "DAB Radio"
    When I open Stations and select the first station
    And I tap Play
    Then home shows playing or a playback error within 90 seconds
