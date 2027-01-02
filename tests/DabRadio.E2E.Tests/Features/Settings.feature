Feature: Settings
  The theme choice is saved, and survives a restart.

  Scenario: The chosen theme survives a restart
    Then I am on Home titled "DAB Radio"
    When I open Settings
    And I choose the Dark theme
    And I restart the app
    And I open Settings
    Then the Dark theme is selected