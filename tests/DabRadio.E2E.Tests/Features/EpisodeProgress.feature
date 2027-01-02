Feature: Episode Progress
  The episode list shows where listening stands: an untouched row wears no mark, an in-progress row shows its
  minutes left, a watched row wears a ✓, and a cold start restores the last in-progress episode paused. The
  now-playing card's progress bar follows playback and seeks where it is tapped, and watched state is managed
  from the list: a row's swipe marks or unmarks one episode, the top bar's tick marks the whole show.

  # Every scenario starts from a fresh install (the hook clears the app's data) with one saved show seeded (Given):
  # its feed and its 300-second silent enclosure are served by e2e-run.sh, so nothing depends on a third-party host.
  # Progress state comes from the app itself — the tracker saves the playing position every 5 seconds, and also the
  # moment playback pauses, stops or switches away — and the step that needs it waits for the app's own log line that
  # the save landed, never a blind sleep.
  @smoke
  Scenario: Untouched episodes show their date and wear no mark
    Given the device holds a seeded podcast show
    When I open the seeded podcast
    Then every episode row shows "28 Dec 2026" and none shows a mark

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
  Scenario: The playing episode's card shows a progress bar that follows playback
    Given the device holds a seeded podcast show
    When I open the seeded podcast
    When I play the episode "E2E Episode One"
    Then the now-playing card shows the progress bar with a "5:00" total
    Then the app saves the progress of "E2E Episode One"
    Then the progress bar's elapsed is past "0:00"

  @smoke
  Scenario: Stopping playback saves the episode's place at once
    Given the device holds a seeded podcast show
    When I open the seeded podcast
    When I play the episode "E2E Episode One"
    Then the progress bar's elapsed is past "0:00"
    When I stop playback
    Then the app saves the progress of "E2E Episode One"
    When I open the seeded podcast
    Then the row of "E2E Episode One" shows "min left"

  @smoke
  Scenario: Tapping the bar seeks near where the tap lands
    Given the device holds a seeded podcast show
    When I open the seeded podcast
    When I play the episode "E2E Episode One"
    When I tap the progress bar near its end
    Then the progress bar's elapsed jumps close to the "5:00" total

  @smoke
  Scenario: Marking a fresh episode watched
    Given the device holds a seeded podcast show
    When I open the seeded podcast
    When I swipe the row of "E2E Episode One" and tap its "Mark watched" chip
    Then the row of "E2E Episode One" shows a watched check
    And the row of "E2E Episode One" shows no minutes left

  @smoke
  Scenario: Marking a downloaded episode watched removes the download
    Given the device holds a seeded podcast show
    When I open the seeded podcast
    When I swipe the row of "E2E Episode One" and tap its "Download" chip
    Then the row of "E2E Episode One" shows a download mark
    When I swipe the row of "E2E Episode One" and tap its "Mark watched" chip
    Then the row of "E2E Episode One" shows a watched check
    And the row of "E2E Episode One" shows no download mark

  @smoke
  Scenario: Unmarking a watched episode
    Given the device holds a seeded podcast show
    When I open the seeded podcast
    When I swipe the row of "E2E Episode One" and tap its "Mark watched" chip
    When I swipe the row of "E2E Episode One" and tap its "Unwatch" chip
    Then the row of "E2E Episode One" shows "28 Dec 2026"
    And the row of "E2E Episode One" shows no mark
    And the row of "E2E Episode One" shows no minutes left

  @smoke
  Scenario: Bulk tick marks the show watched
    Given the device holds a seeded podcast show
    When I open the seeded podcast
    When I swipe the row of "E2E Episode Two" and tap its "Mark watched" chip
    When I tap the mark-all-watched tick
    Then every episode row shows a watched check
    When I restart the app
    When I open the seeded podcast
    Then every episode row shows a watched check

  @smoke
  Scenario: The snackbar floats over the rows beneath it
    Given the device holds a seeded podcast show
    When I open the seeded podcast
    When I tap the mark-all-watched tick
    Then the snackbar floats over the rows beneath it