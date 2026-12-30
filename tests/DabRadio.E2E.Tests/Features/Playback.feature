Feature: Playback
  Play a station found by search and see the playing transport.

  @smoke
  Scenario: Play a station
    Given I am on Home titled "DAB Radio"
    When I open Stations and select the first station
    And I tap Play
    Then home shows playing transport within 30 seconds
