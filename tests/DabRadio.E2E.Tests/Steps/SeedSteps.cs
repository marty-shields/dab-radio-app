using System.Security;
using System.Text;
using System.Text.Json;
using DabRadio.Core.Data;
using DabRadio.E2E.Tests.Device;
using DabRadio.E2E.Tests.Screens;
using Reqnroll;
using SQLite;

namespace DabRadio.E2E.Tests.Steps;

/// <summary>
/// Puts the app's on-disk data — the day's station list, the last tuned station and the saved podcast show — on the
/// device through run-as before the app next runs, so a scenario never waits on radio-browser.info: on a cold emulator
/// its first fetch can die in DNS and fail the scenario before playback begins. The shapes are the app's own:
/// files/stations.json, files/dab-radio.db3, and the default preferences file MAUI's Preferences reads. A Release
/// build is not debuggable, so where run-as refuses the seed falls back to adb root and hands the file to the app
/// (WriteAsRoot).
/// </summary>
[Binding]
public sealed class SeedSteps(Native native, WebView web)
{
    /// <summary>The silent stream e2e-run.sh serves from the host loopback; adb reverse maps it onto the emulator's own 127.0.0.1.</summary>
    private const string StreamUrl = "http://127.0.0.1:8765/silence.wav";

    /// <summary>The dead stream the error scenario seeds: nothing listens on the emulator's port 9, so every
    /// attempt is refused at once and the retry window closes into the error card without long waits.</summary>
    private const string DeadStreamUrl = "http://127.0.0.1:9/silence.wav";

    /// <summary>The one show the episode scenarios seed; e2e-run.sh serves its feed beside the silent stream.</summary>
    internal const string ShowId = "e2e-show-1";
    internal const string ShowName = "E2E Test Podcast";
    internal const string FeedUrl = "http://127.0.0.1:8765/podcast-feed.xml";

    /// <summary>The episodes Feeds/podcast-feed.xml lists, in feed order; that file fixes the ids and titles. Episode
    /// Four's enclosure is the rate-limited /slow.wav, the one the download scenario cancels mid-flight. The count
    /// overflows the list, so rows pass under the snackbar the occlusion scenario checks.</summary>
    internal static readonly (string Id, string Title)[] SeededEpisodes =
    [
        ("e2e-ep-1", "E2E Episode One"),
        ("e2e-ep-2", "E2E Episode Two"),
        ("e2e-ep-3", "E2E Episode Three"),
        ("e2e-ep-4", "E2E Episode Four"),
        ("e2e-ep-5", "E2E Episode Five"),
        ("e2e-ep-6", "E2E Episode Six"),
        ("e2e-ep-7", "E2E Episode Seven"),
        ("e2e-ep-8", "E2E Episode Eight"),
        ("e2e-ep-9", "E2E Episode Nine"),
        ("e2e-ep-10", "E2E Episode Ten"),
        ("e2e-ep-11", "E2E Episode Eleven"),
        ("e2e-ep-12", "E2E Episode Twelve"),
        ("e2e-ep-13", "E2E Episode Thirteen"),
        ("e2e-ep-14", "E2E Episode Fourteen"),
        ("e2e-ep-15", "E2E Episode Fifteen"),
    ];

    /// <summary>Two seeded stations; the first is the one a scenario picks and plays.</summary>
    internal static readonly (string Uuid, string Name)[] Seeded =
    [
        ("e2e-0000-0000-0000-000000000001", "E2E Test FM"),
        ("e2e-0000-0000-0000-000000000002", "E2E Test FM Two"),
    ];

    /// <summary>The seeded episode with this title.</summary>
    internal static (string Id, string Title) Episode(string title) => SeededEpisodes.Single(e => e.Title == title);

    [Given(@"the device holds a seeded station list and last station")]
    public void SeedDeviceData()
    {
        var package = AppiumSetup.App.Package;
        Write(package, "files/stations.json", JsonSerializer.Serialize(new { FetchedAt = DateTimeOffset.UtcNow, Stations = Seeded.Select(s => Station(s, StreamUrl)) }));
        Write(package, $"shared_prefs/{package}_preferences.xml",
            $$"""
            <?xml version='1.0' encoding='utf-8' standalone='yes' ?>
            <map>
                <string name="last-station">{{SecurityElement.Escape(JsonSerializer.Serialize(Station(Seeded[0], StreamUrl)))}}</string>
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
        Write(package, "files/stations.json", JsonSerializer.Serialize(new { FetchedAt = DateTimeOffset.UtcNow, Stations = Seeded.Select(s => Station(s, StreamUrl)) }));
        AppiumSetup.Adb.Shell("am", "force-stop", package);
        native.Launch();
    }

    /// <summary>Seeds the list around a dead stream and no last station, so the scenario tunes the station itself
    /// and playback fails for good — the error-card scenario's seed.</summary>
    [Given(@"^the device holds a seeded station list with a dead stream$")]
    public void SeedDeadStreamStationList()
    {
        var package = AppiumSetup.App.Package;
        Write(package, "files/stations.json", JsonSerializer.Serialize(new { FetchedAt = DateTimeOffset.UtcNow, Stations = Seeded.Select(s => Station(s, DeadStreamUrl)) }));
        AppiumSetup.Adb.Shell("am", "force-stop", package);
        native.Launch();
    }

    /// <summary>Seeds the one saved show the episode scenarios open; the seed restarts the app so it initialises the
    /// database fresh rather than reusing a running instance's state, like the station seeds.</summary>
    [Given(@"^the device holds a seeded podcast show$")]
    public void SeedPodcastShow()
    {
        var package = AppiumSetup.App.Package;
        var dbPath = Path.Combine(Path.GetTempPath(), $"dab-radio-seed-{Guid.NewGuid():N}.db3");
        using (var conn = new SQLiteConnection(dbPath))
        {
            conn.CreateTable<SavedPodcastShowRecord>();
            conn.Insert(new SavedPodcastShowRecord
            {
                Id = ShowId,
                FeedUrl = FeedUrl,
                Name = ShowName,
                Author = "E2E",
                ArtworkUrl = null,
            });
        }
        var bytes = File.ReadAllBytes(dbPath);
        WriteBytes(package, "files/dab-radio.db3", bytes);
        File.Delete(dbPath);
        AppiumSetup.Adb.Shell("am", "force-stop", package);
        native.Launch();
    }

    [Then(@"home shows the seeded last station")]
    public void HomeShowsSeededLastStation()
    {
        web.WaitUntil(() => web.Exists("station-name") && web.Text("station-name") == Seeded[0].Name,
            $"home did not show the seeded station {Seeded[0].Name}");
    }

    private static object Station((string Uuid, string Name) station, string streamUrl) =>
        new { StationUuid = station.Uuid, Name = station.Name, StreamUrl = streamUrl, Favicon = (string?)null, Codec = (string?)null, Bitrate = (int?)null, Hls = false };

    private static void Write(string package, string path, string content)
    {
        var base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(content));
        WriteInternal(package, path, base64);
    }

    private static void WriteBytes(string package, string path, byte[] bytes)
    {
        var base64 = Convert.ToBase64String(bytes);
        WriteInternal(package, path, base64);
    }

    private static void WriteInternal(string package, string path, string base64)
    {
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
