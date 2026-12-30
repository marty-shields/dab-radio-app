Feature: Launch
  The app opens on Home, with its title clear of the status bar, and shows the empty state until a station is tuned.

  @smoke @release
  Scenario: A fresh install opens on an empty Home
    Then I am on Home titled "DAB Radio"
    And home shows the empty state

  Scenario: The screen title clears the status bar
    Then the screen title is below the status bar