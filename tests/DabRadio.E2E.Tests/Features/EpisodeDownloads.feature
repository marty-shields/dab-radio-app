Feature: Episode Downloads
  An episode downloads from its row's swipe chip: once the file is complete the row wears a ⬇, and a swipe to Remove
  takes it back — the ⬇ goes at once, the "Download removed" snackbar offers Undo, and Undo brings the ⬇ back.

  # Every scenario starts from a fresh install (the hook clears the app's data) with one saved show seeded (Given):
  # its feed and its 4.8 MB silent enclosure are served by e2e-run.sh, and adb reverse maps that port onto the
  # emulator's own loopback, so the download has a real file to fetch and nothing depends on a third-party host.
  # The swipe drives the row's own pointer handlers — the ones the touch gesture drives — and every wait is for a
  # signal the app itself gives, never a blind sleep.
  @smoke
  Scenario: A downloaded episode wears its mark and Undo brings it back
    Given the device holds a seeded podcast show
    When I open the seeded podcast
    When I swipe the row of "E2E Episode One" and tap its "Download" chip
    Then the row of "E2E Episode One" shows a download mark
    When I swipe the row of "E2E Episode One" and tap its "Remove" chip
    Then the row of "E2E Episode One" shows no mark
    And the snackbar says "Download removed"
    When I tap the snackbar's Undo
    Then the row of "E2E Episode One" shows a download mark