using System.Security;
using System.Text;
using System.Text.Json;
using DabRadio.E2E.Tests.Device;
using DabRadio.E2E.Tests.Screens;
using Reqnroll;

namespace DabRadio.E2E.Tests.Steps;

/// <summary>
/// Puts the app's on-disk data — the day's station list and the last tuned station — on the device through run-as
/// before the app next runs, so a scenario never waits on radio-browser.info: on a cold emulator its first fetch can
/// die in DNS and fail the scenario before playback begins. The shapes are the app's own: files/stations.json, and
/// the default preferences file MAUI's Preferences reads. A Release build is not debuggable, so where run-as refuses
/// the seed falls back to adb root and hands the file to the app (WriteAsRoot).
/// </summary>
[Binding]
public sealed class SeedSteps(Native native, WebView web)
{
    /// <summary>The silent stream e2e-run.sh serves from the host loopback; the emulator reaches it as 10.0.2.2.</summary>
    private const string StreamUrl = "http://10.0.2.2:8765/silence.wav";

    /// <summary>Two seeded stations; the first is the one a scenario picks and plays.</summary>
    internal static readonly (string Uuid, string Name)[] Seeded =
    [
        ("e2e-0000-0000-0000-000000000001", "E2E Test FM"),
        ("e2e-0000-0000-0000-000000000002", "E2E Test FM Two"),
    ];

    [Given(@"the device holds a seeded station list and last station")]
    public void SeedDeviceData()
    {
        var package = AppiumSetup.App.Package;
        Write(package, "files/stations.json", JsonSerializer.Serialize(new { FetchedAt = DateTimeOffset.UtcNow, Stations = Seeded.Select(Station) }));
        Write(package, $"shared_prefs/{package}_preferences.xml",
            $$"""
            <?xml version='1.0' encoding='utf-8' standalone='yes' ?>
            <map>
                <string name="last-station">{{SecurityElement.Escape(JsonSerializer.Serialize(Station(Seeded[0])))}}</string>
            </map>
            """);
        AppiumSetup.Adb.Shell("am", "force-stop", package);
        native.Launch();
    }

    /// <summary>Seeds only the station list, so Home starts empty and the scenario tunes a station itself.</summary>
    [Given(@"^the device holds a seeded station list$")]
    public void SeedStationList()
    {
        var package = AppiumSetup.App.Package;
        Write(package, "files/stations.json", JsonSerializer.Serialize(new { FetchedAt = DateTimeOffset.UtcNow, Stations = Seeded.Select(Station) }));
        AppiumSetup.Adb.Shell("am", "force-stop", package);
        native.Launch();
    }

    [Then(@"home shows the seeded last station")]
    public void HomeShowsSeededLastStation()
    {
        web.WaitUntil(() => web.Exists("station-name") && web.Text("station-name") == Seeded[0].Name,
            $"home did not show the seeded station {Seeded[0].Name}");
    }

    private static object Station((string Uuid, string Name) station) =>
        new { StationUuid = station.Uuid, Name = station.Name, StreamUrl = StreamUrl, Favicon = (string?)null, Codec = (string?)null, Bitrate = (int?)null, Hls = false };

    private static void Write(string package, string path, string content)
    {
        var base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(content));
        // The quotes keep the pipe inside run-as: adb shell joins its arguments with spaces and the device's shell
        // parses them again, so an unquoted command would run its tail as the shell user, not the app.
        try
        {
            AppiumSetup.Adb.Shell("run-as", package, "sh", "-c", $"'printf %s {base64} | base64 -d > /data/data/{package}/{path}'");
        }
        catch (InvalidOperationException e) when (e.Message.Contains("not debuggable"))
        {
            WriteAsRoot(package, path, base64);
        }
    }

    /// <summary>
    /// A Release build is not debuggable, so run-as refuses it — the release upgrade check seeds a Release package.
    /// The CI image is AOSP, which is userdebug, so adbd can restart as root; the file is then chowned to the app's
    /// uid and relabelled, or the app cannot read what root wrote.
    /// </summary>
    private static void WriteAsRoot(string package, string path, string base64)
    {
        // The adbd restart right after boot can close the root handshake; a second try lands once it settles.
        for (var attempt = 0; ; attempt++)
        {
            if (AppiumSetup.Adb.TryRun(out var rootOutput, "root"))
            {
                break;
            }

            if (attempt == 2)
            {
                throw new InvalidOperationException($"adb root failed after 3 tries: {rootOutput}");
            }

            Thread.Sleep(1000);
        }

        AppiumSetup.Adb.Run("wait-for-device");
        var target = $"/data/data/{package}/{path}";
        AppiumSetup.Adb.Shell("sh", "-c", $"'printf %s {base64} | base64 -d > {target} && chown $(stat -c %u /data/data/{package}) {target} && restorecon {target}'");
    }
}
