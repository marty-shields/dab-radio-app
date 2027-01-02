Feature: Settings
  The theme choice is saved, and survives a restart.

  # Deferred pending a kit fix: shields.ui's ThemeService persists through the WebView's localStorage, whose disk
  # commit is async and lost when the process is killed before it lands — this scenario's restart (am force-stop
  # ~1-2 s after the choice) races that commit. See marty-shields/app-ui-kit#102. Re-add (remove this tag) once the
  # kit persists themes durably: marty-shields/dab-radio-app#28.
  @ignore
  Scenario: The chosen theme survives a restart
    Then I am on Home titled "DAB Radio"
    When I open Settings
    And I choose the Dark theme
    And I restart the app
    And I open Settings
    Then the Dark theme is selected