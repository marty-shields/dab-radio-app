Feature: Episode Progress
  The episode list shows where listening stands: untouched rows keep the feed's duration, an in-progress row shows its
  minutes left, a watched row wears a badge, and a cold start restores the last in-progress episode paused.

  # Every scenario starts from a fresh install (the hook clears the app's data) with one saved show seeded (Given):
  # its feed and its 300-second silent enclosure are served by e2e-run.sh, so nothing depends on a third-party host.
  # Progress state comes from the app itself — the tracker saves the playing position every 10 seconds — and the step
  # that needs it waits for the app's own log line that the save landed, never a blind sleep.
  @smoke
  Scenario: Untouched episodes keep the feed's duration
    Given the device holds a seeded podcast show
    When I open the seeded podcast
    Then every episode row shows "5 min" and none shows a Watched badge

  @smoke
  Scenario: An in-progress episode shows its minutes left
    Given the device holds a seeded podcast show
    When I open the seeded podcast
    When I play the episode "E2E Episode Two"
    Then the app saves the progress of "E2E Episode Two"
    When I stop playback
    When I open the seeded podcast
    Then the row of "E2E Episode Two" shows "4 min left"

  @smoke
  Scenario: A cold start restores the in-progress episode paused
    Given the device holds a seeded podcast show
    When I open the seeded podcast
    When I play the episode "E2E Episode Two"
    Then the app saves the progress of "E2E Episode Two"
    When I stop playback
    When I restart the app
    Then the Podcasts tab shows "E2E Episode Two" restored paused

  @smoke
  Scenario: Marking watched hides the check and the episode does not return
    Given the device holds a seeded podcast show
    When I open the seeded podcast
    When I play the episode "E2E Episode One"
    Then the now-playing card shows the mark-watched check
    When I stop playback
    When I mark the playing episode watched
    Then the mark-watched check is gone
    When I open the seeded podcast
    Then the row of "E2E Episode One" shows a Watched badge
    When I restart the app
    Then the Podcasts tab shows no episode