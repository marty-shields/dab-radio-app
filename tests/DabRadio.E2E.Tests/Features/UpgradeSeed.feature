Feature: Upgrade seed
  Saves the app data an upgrade must keep, on the build being upgraded from (upgrade-e2e.sh's first half).

  @upgrade-seed
  Scenario: Save the data an upgrade must keep
    Given the device holds a seeded station list and last station
    Then home shows the seeded last station