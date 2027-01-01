#!/usr/bin/env bash
# Usage: e2e-run.sh <filter> <tries>
# Runs the E2E tests in the filter on emulator-5554 with the Chromedriver in $CHROMEDRIVER, then re-runs the failed
# scenarios (all rows of a failed Scenario Outline) until they pass or <tries> runs are done. Before each try the
# device must answer (emulator-recover.sh), and before a retry the UiAutomator2 server starts clean, so a dead emulator
# fails the job at once instead of failing every retry. Fails if a scenario fails on its last try; each scenario that
# passed on a retry gets a warning. Writes e2e-<try>.trx to $RESULTS/trx.
# E2E_APP_PACKAGE, E2E_APP_APK and E2E_PREVIOUS_APK, when set, pass the run settings AppPackage, AppApk and PreviousApk
# (docs/e2e-tests.md).
set -euo pipefail
filter="$1"
tries="$2"

source "$(dirname "$0")/e2e-trx.sh"

if [[ -n "${E2E_APP_APK:-}" ]]; then E2E_APP_APK=$(realpath -m -- "$E2E_APP_APK"); fi
if [[ -n "${E2E_PREVIOUS_APK:-}" ]]; then E2E_PREVIOUS_APK=$(realpath -m -- "$E2E_PREVIOUS_APK"); fi

settings=(DeviceUdid=emulator-5554 "ChromedriverExecutable=$CHROMEDRIVER")
if [[ -n "${E2E_APP_PACKAGE:-}" ]]; then settings+=("AppPackage=$E2E_APP_PACKAGE"); fi
if [[ -n "${E2E_APP_APK:-}" ]]; then settings+=("AppApk=$E2E_APP_APK"); fi
if [[ -n "${E2E_PREVIOUS_APK:-}" ]]; then settings+=("PreviousApk=$E2E_PREVIOUS_APK"); fi
parameters=()
for setting in "${settings[@]}"; do
  parameters+=("TestRunParameters.Parameter(name=\"${setting%%=*}\", value=\"${setting#*=}\")")
done

# The Playback scenarios play a silent stream served from this machine's loopback: adb reverse maps it onto the
# emulator's own 127.0.0.1 (the slirp 10.0.2.2 relay is flaky on some dev machines), so a scenario never depends on
# a third-party stream host or its DNS.
stream_dir=$(mktemp -d)
python3 - "$stream_dir/silence.wav" <<'PY'
import struct, sys
rate, seconds = 8000, 300
data = b"\x00" * (rate * 2 * seconds)
with open(sys.argv[1], "wb") as f:
    f.write(b"RIFF" + struct.pack("<I", 36 + len(data)) + b"WAVE")
    f.write(b"fmt " + struct.pack("<IHHIIHH", 16, 1, 1, rate, rate * 2, 2, 16))
    f.write(b"data" + struct.pack("<I", len(data)) + data)
PY
# The Episode Progress and Episode Downloads scenarios play and download a show whose feed and enclosures come from the
# same folder. e2e-stream-server.py serves it and rate-limits /slow.wav, so the download scenario can watch its row sit
# in "Downloading" long enough to cancel it; the plain enclosure stays a real, quickly-fetched file.
cp "$(dirname "$0")/../../tests/DabRadio.E2E.Tests/Feeds/podcast-feed.xml" "$stream_dir/"
python3 "$(dirname "$0")/e2e-stream-server.py" 8765 "$stream_dir" >/dev/null 2>&1 &
stream_pid=$!
trap 'kill "$stream_pid" 2>/dev/null || true; rm -rf "$stream_dir"' EXIT
for _ in $(seq 20); do
  curl -sf -o /dev/null http://127.0.0.1:8765/silence.wav && curl -sfI -o /dev/null http://127.0.0.1:8765/slow.wav && break
  sleep 0.5
done
echo "Silent stream: http://127.0.0.1:8765/silence.wav (pid $stream_pid), adb reverse maps it onto the emulator's own 127.0.0.1:8765."
if ! curl -sf -o /dev/null http://127.0.0.1:8765/silence.wav; then
  echo "::warning title=E2E::The silent stream server did not come up on 127.0.0.1:8765; playback scenarios will fail."
fi

retried=""
for try in $(seq "$tries"); do
  recover=()
  (( try > 1 )) && recover=(reset-server)
  "$(dirname "$0")/emulator-recover.sh" "$RESULTS" "${recover[@]}" || exit 1
  # adb reverse maps the stream server onto the emulator's own loopback; the mapping dies with a device restart, so
  # it goes up before every try. The probe reads from the emulator, where a host-side curl proves nothing: when it
  # fails, the broken side is the tunnel, not a scenario.
  timeout 10 adb -s emulator-5554 reverse tcp:8765 tcp:8765 > /dev/null || {
    echo "::error title=E2E::adb reverse tcp:8765 tcp:8765 failed on emulator-5554."
    exit 1
  }
  if ! probe=$(timeout 15 adb -s emulator-5554 shell 'toybox nc -z -w 3 127.0.0.1 8765' 2>&1); then
    echo "::error title=E2E::The emulator cannot reach the stream server on 127.0.0.1:8765 through adb reverse: ${probe//$'\r'/}"
    exit 1
  fi
  passed=false
  dotnet test tests/DabRadio.E2E.Tests --no-build --filter "$filter" --logger "console;verbosity=detailed" \
    --logger "trx;LogFileName=e2e-$try.trx" --results-directory "$RESULTS/trx" \
    -- "${parameters[@]}" RunConfiguration.CollectSourceInformation=true && passed=true
  # Failed scenarios become annotations and each try writes a results table to the job summary, when there is one.
  label="E2E"
  (( try > 1 )) && label="E2E retry $((try - 1))"
  python3 -I "$(dirname "$0")/trx-summary.py" --annotations "$label=$RESULTS/trx/e2e-$try.trx" || true
  if [[ -n "${GITHUB_STEP_SUMMARY:-}" ]]; then
    python3 -I "$(dirname "$0")/trx-summary.py" "$label=$RESULTS/trx/e2e-$try.trx" >> "$GITHUB_STEP_SUMMARY" || true
  fi
  if $passed; then
    while IFS= read -r name; do
      [[ -n "$name" ]] && echo "::warning title=E2E retry::$name failed, then passed on a retry."
    done <<<"$retried"
    exit 0
  fi

  failed=$(failed_tests "$RESULTS/trx/e2e-$try.trx")
  if [[ -z "$failed" ]]; then
    echo "::error title=E2E::The test run failed with no failed scenario in e2e-$try.trx; not retrying."
    exit 1
  fi
  retried=$(sort -u <<<"$retried"$'\n'"$failed" | grep . || true)
  if (( try < tries )); then
    echo "::notice title=E2E::Try $try: $(grep -c . <<<"$failed") scenario(s) failed; running them again."
  fi
  filter=$(filter_for <<<"$failed")
done
exit 1
