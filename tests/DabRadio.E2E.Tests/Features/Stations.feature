Feature: Stations
  The station list filters as the search field changes — no submit needed.

  # Both seeded stations start with "E" and only "E2E Test FM Two" matches the search below.
  Scenario: Search narrows the station list
    Given the device holds a seeded station list
    When I open Stations
    And I search stations for "Two"
    Then the stations list shows only "E2E Test FM Two"