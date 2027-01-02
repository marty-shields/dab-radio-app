# E2E tests
Running the E2E suite on a phone or an emulator, and where the results go. Set up first: [Windows](dev-setup-windows.md#e2e-one-time-setup) or [Linux](dev-setup-linux.md#setup). On Linux, `e2e-local.sh` runs the tests on a throwaway emulator ([details](dev-setup-linux.md#throwaway-emulator-for-agents)). CI runs them on emulators ([CI](dev-setup-build.md#ci)).

## Each run
1. Connect the device and unlock it; keep it unlocked (Developer options → **Stay awake** helps). A locked device fails each test.
2. Build the App: `dotnet build src/DabRadio.App -f net11.0-android`. The tests install this APK; they don't build it. CI and `e2e-local.sh` build with `-p:ApplicationDisplayVersion=1.0.0-e2e.<run id>` (`1.0.0-e2e.<epoch>` locally) so a check of a version line on a screen proves it reads the build's version rather than the `1.0.0` default. Build and test from the same commit.
3. Run the tests: every scenario the Debug app runs (all but `@upgrade` and `@upgrade-seed`, see [Tags](#tags)), the smoke scenarios, one feature's:
   ```
   dotnet test tests/DabRadio.E2E.Tests --filter "Category!=upgrade"
   dotnet test tests/DabRadio.E2E.Tests --filter "Category=smoke"
   dotnet test tests/DabRadio.E2E.Tests --filter "FullyQualifiedName~.LaunchFeature."
   ```
   A feature's class is its `Feature:` title in PascalCase plus `Feature`: `Feature: Launch` is `LaunchFeature`. Keep the dots around it: `~` matches any part of the name.
   Every `dotnet test` command above also needs `-- 'TestRunParameters.Parameter(name="ChromedriverExecutable", value="<path>")'` (combine it with the other run settings in the same `--`). Without it the run fails: Appium's own Chromedriver download is not allowed, because it fetches an unpinned binary. Download the Chromedriver at `CHROMEDRIVER_VERSION` in `.github/workflows/qa-pipeline.yml` from [Chrome for Testing](https://googlechromelabs.github.io/chrome-for-testing/), check it against `CHROMEDRIVER_SHA256` there, and pass its path. It must match the device's WebView major version. `e2e-local.sh` does all of this for you.
   With more than one device connected, add `-- 'TestRunParameters.Parameter(name="DeviceUdid", value="<id from adb devices>")'`.

- Every scenario clears the app's data, so each starts as a fresh install. The app under test is "DAB Radio (Dev)" by default; another build runs only on an emulator, so the app on a phone is never touched.
- A plain `dotnet test` skips the E2E tests (`[Explicit]`).
- After a killed run: stop the `node` process running Appium (`node_modules/appium/index.js`), turn auto-rotate back on (`adb shell settings put system accelerometer_rotation 1`), and remove Appium's helper apps (`adb uninstall` `io.appium.uiautomator2.server`, `io.appium.uiautomator2.server.test`, `io.appium.settings`).

## Tags
- `@smoke`: a quick check of the main paths.
- `@release`: also runs on the Release build. These are the `@smoke` scenarios.
- `@upgrade-seed`: the upgrade check's first half, run on the previous APK by `upgrade-e2e.sh`; the shards skip it.
- `@upgrade`: the upgrade check's second half, run over the previous APK by `upgrade-e2e.sh` and `release-e2e.yml`; the shards skip it.
- `@ignore`: Reqnroll's skip tag — the scenario stays in the codebase but every run skips it. One scenario carries it: theme persistence, deferred pending the kit's durable theme persistence ([app-ui-kit#102](https://github.com/marty-shields/app-ui-kit/issues/102); re-add per [dab-radio-app#28](https://github.com/marty-shields/dab-radio-app/issues/28)).

The upgrade check's seed and verification scenarios are in this repo: `UpgradeSeed.feature` (`@upgrade-seed`) and `Upgrade.feature` (`@upgrade`); see [The upgrade check](#the-upgrade-check).

## Other builds
Run settings choose the build under test. The Debug app is the default.
- `AppPackage` and `AppApk`: the app's package and its APK. A package other than `uk.martinshields.dabradio.debug` runs only on an emulator (`emulator-*`), so the app on a phone is never touched. The run fails before it installs anything when `AppApk` or `PreviousApk` holds another package than `AppPackage` (`aapt2 dump packagename`, from the newest build-tools in `ANDROID_HOME`), so the rule covers the app that is really installed. The Release app has no run-as, so the tests read its files as root, which emulator images allow.
- The Release app keeps WebView debugging off (`AddBlazorWebViewDeveloperTools` is Debug only), and the tests drive its screens through the WebView's DevTools socket. Only a `userdebug` or `eng` image opens that socket for every app, so a Release run needs one, such as the AOSP image `emulator-start.sh` installs. On another image the run fails at the start. If the app shows a WebView with no DevTools socket (a new image or WebView that stopped doing this), the launch fails with that reason and so does every later launch in the run, without waiting.
- `PreviousApk`: the last release's APK of the same app, for `@upgrade`. `.github/scripts/previous-apk.sh <out apk> [Debug|Release]` builds it from the latest `v*` tag: the Debug app by default, or the x64 Release app signed with the debug key. Build it on the machine that builds the App, or with the same debug keystore: one APK installs over another only when the same key signs both. With it set, the run installs nothing at the start: `upgrade-e2e.sh` has installed this APK with its saved data ([Upgrade](#the-upgrade-check)).

`e2e-run.sh` (and so `e2e-local.sh`) passes these from `E2E_APP_PACKAGE`, `E2E_APP_APK` and `E2E_PREVIOUS_APK`. With `E2E_PREVIOUS_APK` set, `e2e-local.sh` runs `upgrade-e2e.sh` instead, and the filter must be `Category=upgrade`:
```
dotnet restore src/DabRadio.App -p:Configuration=Release
dotnet publish src/DabRadio.App -c Release -f net11.0-android -p:AndroidPackageFormat=apk -r android-x64 --no-restore -o <folder>
E2E_APP_PACKAGE=uk.martinshields.dabradio E2E_APP_APK=<folder>/uk.martinshields.dabradio-Signed.apk \
  .github/scripts/e2e-local.sh "Category=release|Category=backup"

.github/scripts/previous-apk.sh <file>
E2E_PREVIOUS_APK=<file> .github/scripts/e2e-local.sh "Category=upgrade"

.github/scripts/previous-apk.sh <release file> Release
E2E_APP_PACKAGE=uk.martinshields.dabradio E2E_APP_APK=<folder>/uk.martinshields.dabradio-Signed.apk \
  E2E_PREVIOUS_APK=<release file> .github/scripts/e2e-local.sh "Category=upgrade"
```

The scenarios that need them:
- **Release build** (`release-e2e.yml`): one job builds the x64 Release APK, signed with the debug key and never published. On one emulator it starts cleanly (`release-smoke.sh`), then the `@release` scenarios run on it. On another, the upgrade check installs it over the last release's x64 Release APK, which `previous-apk.sh` builds with the same debug keystore, passed from the build job.
- **Upgrade** (`@upgrade`): the Debug app in `upgrade-e2e.yml` and the Release app in `release-e2e.yml`. `UpgradeSeed.feature` carries `@upgrade-seed` and `Upgrade.feature` carries `@upgrade`; see [The upgrade check](#the-upgrade-check).
- **Backup**: DAB Radio's backup and device-transfer rules exclude every domain — the app keeps nothing worth restoring — so there is no `@backup` scenario; `AndroidManifestTests` checks the rules.
- **Playback**: the Playback feature seeds the device with a station list and a last station (so it never waits on radio-browser.info), picks the first station and asserts the home card reaches playing state, or the error card in the regression scenario. The forced-error scenario seeds the same list around a dead stream — nothing listens on the emulator's port 9 — and asserts the error card, with its reason, arrives once the retry window closes (12 attempts, 5 seconds apart), never leaving the card on "Buffering". The seeded stations stream silence that `e2e-run.sh` serves from the host loopback and maps onto the emulator's own `127.0.0.1` with `adb reverse` — the 10.0.2.2 slirp relay is flaky on mirrored-WSL dev machines, while the tunnel rides the adb connection and works on CI's NAT and USB phones too — so a scenario depends on neither a stream host nor its DNS; run them on an emulator.
- **Favourites**: the Favourites feature seeds the device with a station list and no last station (so it never waits on radio-browser.info, and Home starts empty), picks the first station, stars it and asserts Stations lists it under "Favourites" and leaves it out of its letter group, then un-stars it and checks the group is gone; run them on an emulator.
- **Stations search**: the Stations feature seeds the list, opens Stations and types into the search field; the filter is live, so the scenario only waits for the narrowed list — the row that remains is the seeded station the search text matches.
- **Podcast search**: the PodcastSearch feature goes Home → Podcasts tab → Search button, types a term into the iTunes search and submits it with Enter, opens the first result and waits for its episode rows. No seed serves search results, so this scenario — and the episode screen's feed fetch behind it — runs against the real iTunes API and podcast host; it needs the emulator's network and fails when that is down.
- **Theme persistence**: deferred (`@ignore`, so every run skips it): the Settings feature picks Dark in Settings, restarts the app (force-stop, then launch) and reopens Settings; the theme choice lives in the WebView's own storage, whose disk commit is async and lost to the force-stop ~1–2 s after the choice, so the scenario races the kit's `ThemeService` persistence ([app-ui-kit#102](https://github.com/marty-shields/app-ui-kit/issues/102)). Re-add it once the kit persists themes durably ([dab-radio-app#28](https://github.com/marty-shields/dab-radio-app/issues/28)).

## The upgrade check
`upgrade-e2e.sh <previous apk> <tries>` runs it in two halves, so this commit's steps never drive the last release's screens. A change to a screen's selectors can't fail it.
1. The last release reads the seeded data. `upgrade-e2e.sh` uninstalls the app, builds the E2E project of the latest `v*` tag, and runs that project's `@upgrade-seed` scenario (`UpgradeSeed.feature`) on the previous APK with its own steps and Appium, and leaves the app installed.
2. This build checks it. This commit's `@upgrade` scenario (`Upgrade.feature`) runs with `PreviousApk` set. It checks that the installed APK is `PreviousApk` (same SHA-256), seeds the app data itself, checks the previous build's Home shows the seeded station, installs this build over it with `adb install -r`, then checks the data survived and the screens still open. It seeds inside the scenario because the per-scenario hook clears the app's data at the start of every scenario, so data saved in the first half would not reach the second.

Both halves' scenarios are in this repo. `UpgradeSeed.feature` (`@upgrade-seed`) runs the `Given` step in `Steps/SeedSteps.cs`, which writes the app's own data through `run-as` — or through `adb root`, chowned and relabelled for the app, on a Release package where run-as refuses it — the day's station list to `files/stations.json` and the last tuned station to the default preferences file MAUI's `Preferences` reads — restarts the app and checks Home shows the seeded last station. `Upgrade.feature` (`@upgrade`) checks the installed APK is `PreviousApk` (same SHA-256), runs the same `Given` seed step, checks Home shows the seeded last station on the previous build, installs this build over it with `adb install -r`, then checks Home still shows the seeded last station and the stations list renders rows from the seeded cache.

`upgrade-seed-ref.sh` runs the seed from the latest `v*` tag when that tag's project holds `UpgradeSeed.feature`; until a tagged release does, it runs this commit's E2E project — the seed step writes the app's data through `run-as`, or `adb root` on a Release package, and asserts only the home screen, which the release's app also shows — so the upgrade checks run this repo's seed on the last release's APK.

The device state between the halves is the contract. The tag's project defines what the first half saves, and the current one checks it:
- The app is installed from `PreviousApk`, under `AppPackage` (`E2E_APP_PACKAGE`), and has not been cleared.
- The first half takes the run settings `AppPackage`, `AppApk` (the previous APK), `DeviceUdid` and `ChromedriverExecutable` and the `@upgrade-seed` category. Keep all of these, since a later release's check runs an older project with them.

A failed try starts both halves again from an uninstalled app.

## A red emulator shard
A failed shard's job summary says `infra` or `test`. `classify-shard-failure.sh <log>` decides it from the shard's output (`e2e-output.log` in the results artifact):
- `infra`: the log shows the emulator or its UiAutomator2 server failing, and no assertion failing. The signatures are `Could not find a connected Android device`, `adb: device offline`, `instrumentation process is not running`, `adb shell date +%s failed (255)`, `WEBVIEW_<package> didn't appear`, `The emulator did not recover`, and `An ANR dialog for <package>`, the warning `emulator-recover.sh` prints when it closes a system app's "isn't responding" dialog before a try. The app's own ANR dialog doesn't count.
- `test`: anything else. A log with an assertion failure (an NUnit `Expected:` line) is `test` even when it also shows a signature, so a real failure is never called infrastructure. That holds for the ANR signature too: the dialog is closed before every try, so an assertion that fails on the last try failed on a clear screen. A UI timeout alone is `test`.

The rule:
1. On `infra`, rerun the failed job once. GitHub keeps the first attempt's logs and summary in the run's attempt list.
2. If the rerun fails, or the verdict was `test`, the failure is real. Don't rerun again: find the cause. A second `infra` verdict does not license a third run, and a signature that keeps coming back is a bug in the emulator setup or the app to fix.
3. The `infra` verdict is a heuristic. `WEBVIEW didn't appear` can also come from an app that fails to start, so one rerun is the limit.

Between tries, `e2e-run.sh` also checks the emulator (`emulator-recover.sh`). A device that doesn't answer gets `adb reconnect`, then a restart of the emulator with the job's flags. Before a retry, the UiAutomator2 server is stopped and uninstalled, so Appium installs a fresh one. If the device still doesn't answer, the job fails with an `Emulator` error instead of running the retry on a dead device.

Before every try, the first one too, it closes any "isn't responding" (ANR) or "has stopped" dialog on the screen (`emulator-dialogs.sh`). Such a dialog takes Android back, covers the file picker and the share sheet and keeps the keyboard down, so every try behind it fails the same way. It taps the dialog's Wait button, else force-stops the app it names, else broadcasts `CLOSE_SYSTEM_DIALOGS`, and prints an `Emulator` warning naming the app (`An ANR dialog for com.android.launcher3 was on the screen; closed it by tapping Wait.`).

Most of those dialogs came from the boot. A guest still busy just after `sys.boot_completed` can leave the launcher without a focused window, and a key sent then makes it "not respond". So `emulator-wait.sh` hides error dialogs (`hide_error_dialogs`) before anything else, sends no key, waits up to 2 minutes for a window to have focus before `wm dismiss-keyguard`, and closes a dialog that is already up.

A failed or cancelled job's results artifact is kept 7 days, a passed one's 1 day. Each attempt uploads its own, named after the job's artifact with the attempt number added (`e2e-results-3-2` is shard 3's rerun).

## Screenshots of a screen state
A review sometimes needs a screenshot of a state the existing scenarios do not leave on screen, such as a screen with seeded data or dark mode. Take it from a throwaway scenario in a detached copy of the branch, never in the working tree under review:
1. `git worktree add --detach <dir> <commit>` and work only in `<dir>`. Delete it afterwards with `git worktree remove --force <dir>`. Never commit the scenario.
2. Add a feature file and a small step file under `tests/DabRadio.E2E.Tests/Features` and `Steps` in the copy. The scenarios start from a fresh install, so a seeded state needs a step that writes the app's own data — its preferences or its station cache file — before the screen opens. Reuse the existing steps in `Steps/` to open the screen, such as `I am on Home`, instead of writing new ones.
3. Capture the screen inside the scenario, while the emulator is up: `adb -s emulator-5554 exec-out screencap -p > <file>`, or the Appium driver's `GetScreenshot()` as `Hooks/AppHooks.cs` does for a failed scenario. `e2e-local.sh` stops the emulator when the run ends, so there is nothing to capture afterwards. For dark mode run `adb -s emulator-5554 shell cmd uimode night yes` (or `no` for light) and wait a few seconds before capturing. Save the images outside the repo.
4. Run only that scenario from the copy: `.github/scripts/e2e-local.sh "FullyQualifiedName~<FeatureName>"`. In an agent's shell, first run `adb start-server` in its own command (see [Throwaway emulator for agents](dev-setup-linux.md#throwaway-emulator-for-agents)).

## Results
- `tests/DabRadio.E2E.Tests/TestResults/E2E/<yyyyMMdd-HHmmss>/` per run. A failed scenario saves its screen, page source, app log and Appium log in its own folder there.
- A phone run's files can show notifications, the phone's serial number and what the tests typed. Keep them local; turn on Do Not Disturb during a run.
