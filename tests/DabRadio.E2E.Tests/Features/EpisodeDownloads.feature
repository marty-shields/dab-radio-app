Feature: Episode Downloads
  An episode downloads from its row's swipe chip: once the file is complete the row wears a ⬇, and a swipe to Remove
  takes it back — the ⬇ goes at once, the "Download removed" snackbar offers Undo, and Undo brings the ⬇ back.
  A downloading row swipes to Cancel and returns to fresh, and an open row hides its chevron and mark: a tap on its
  body only closes it.

  # Every scenario starts from a fresh install (the hook clears the app's data) with one saved show seeded (Given):
  # its feed, its 4.8 MB silent enclosure and a rate-limited 2 MB one are served by e2e-run.sh — e2e-stream-server.py
  # answers /slow.wav at 64 KB/s, so a downloading row can be observed and cancelled — and adb reverse maps that port
  # onto the emulator's own loopback, so nothing depends on a third-party host.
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

  @smoke
  Scenario: Cancel takes a downloading row back to fresh
    Given the device holds a seeded podcast show
    When I open the seeded podcast
    When I swipe the row of "E2E Episode Four" and tap its "Download" chip
    Then the row of "E2E Episode Four" shows it is downloading
    When I swipe the row of "E2E Episode Four" and tap its "Cancel" chip
    Then the row of "E2E Episode Four" shows "28 Dec 2026" and wears no mark

  @smoke
  Scenario: Tapping an open row closes it without playing the episode
    Given the device holds a seeded podcast show
    When I open the seeded podcast
    When I swipe the row of "E2E Episode One" open
    When I tap the open row of "E2E Episode One"
    Then the row of "E2E Episode One" closes without playing it

  @smoke
  Scenario: An open row hides its chevron and its mark until it closes
    Given the device holds a seeded podcast show
    When I open the seeded podcast
    When I swipe the row of "E2E Episode Two" and tap its "Download" chip
    Then the row of "E2E Episode Two" shows a download mark
    When I swipe the row of "E2E Episode Two" open
    Then the row of "E2E Episode Two" hides its chevron and its mark
    When I tap the open row of "E2E Episode Two"
    Then the row of "E2E Episode Two" closes and shows its chevron and its mark again