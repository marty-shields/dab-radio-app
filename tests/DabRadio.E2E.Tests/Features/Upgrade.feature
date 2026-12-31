Feature: Upgrade
  Installs this commit's build over the last release and checks the saved data and the screens survive it.
  The scenario seeds the app data itself, after this session's per-scenario data clear, so the install is the only
  step between the data and the build that must keep it.

  @upgrade
  Scenario: Upgrade keeps the saved data and the screens open
    Given the installed app is the previous build
    And the device holds a seeded station list and last station
    Then home shows the seeded last station
    When I install this build over it
    Then home shows the seeded last station
    And the stations list shows rows