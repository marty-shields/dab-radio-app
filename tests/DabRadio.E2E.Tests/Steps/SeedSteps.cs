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
/// the default preferences file MAUI's Preferences reads.
/// </summary>
[Binding]
public sealed class SeedSteps(Native native, WebView web)
{
    /// <summary>Two real https MP3 stations; the first is the one a scenario picks and plays.</summary>
    private static readonly (string Uuid, string Name, string Url, int Bitrate)[] Seeded =
    [
        ("598c4d0e-6b06-43fb-bff4-717c591213a9", "BBC World Service", "https://stream.live.vc.bbcmedia.co.uk/bbc_world_service", 56),
        ("c4077677-dc2f-11e9-a8ba-52543be04c81", "Heart 80s", "https://media-ssl.musicradio.com/Heart80sMP3", 128),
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

    [Then(@"home shows the seeded last station")]
    public void HomeShowsSeededLastStation()
    {
        web.WaitUntil(() => web.Exists("station-name") && web.Text("station-name") == Seeded[0].Name,
            $"home did not show the seeded station {Seeded[0].Name}");
    }

    private static object Station((string Uuid, string Name, string Url, int Bitrate) station) =>
        new { StationUuid = station.Uuid, Name = station.Name, StreamUrl = station.Url, Favicon = (string?)null, Codec = "MP3", Bitrate = station.Bitrate, Hls = false };

    private static void Write(string package, string path, string content)
    {
        var base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(content));
        AppiumSetup.Adb.Shell("run-as", package, "sh", "-c", $"printf %s {base64} | base64 -d > /data/data/{package}/{path}");
    }
}
