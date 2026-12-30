#!/usr/bin/env bash
# Usage: release-smoke.sh <apk>
# Installs a Release APK on the emulator, launches it and fails unless the log shows a clean start.
set -euo pipefail
apk="$1"
package=uk.martinshields.dabradio

fail() { echo "::error title=Release smoke::$1"; exit 1; }

adb install -r "$apk"
adb logcat -c
adb logcat -b crash -c
adb shell monkey -p "$package" -c android.intent.category.LAUNCHER 1 > /dev/null

# DAB Radio has no seed step and no startup-finished line: a clean start is
# proved by the Android diagnostics lines Activity created/started.
for _ in $(seq 60); do
  adb logcat -d -s DabRadio | grep -q "Activity started" && break
  sleep 2
done
sleep 5

log=$(adb logcat -d -v brief -s DabRadio)
echo "$log"
grep -q "Release started on Android API" <<<"$log" || fail "No Release start line."
grep -q "Activity created" <<<"$log" || fail "The activity was never created."
grep -q "Activity started" <<<"$log" || fail "The activity never started."
! grep -q "^[EF]/DabRadio" <<<"$log" || fail "The app logged an error."
crash=$(adb logcat -d -b crash)
! grep -q "$package" <<<"$crash" || { echo "$crash"; fail "The app crashed."; }
adb shell pidof "$package" > /dev/null || fail "The app isn't running."
echo "Release smoke passed."
