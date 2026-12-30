Feature: Upgrade
  Installs this commit's build over the last release and checks the saved data and the screens survive it.

  @upgrade
  Scenario: Upgrade keeps the saved data and the screens open
    Given the installed app is the previous build
    When I install this build over it
    Then home shows the seeded last station
    And the stations list shows rows