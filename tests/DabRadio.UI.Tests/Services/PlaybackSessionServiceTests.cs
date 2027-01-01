namespace DabRadio.UI.Tests.Services;

/// <summary>The App can't be referenced from the tests, so the service's notification behaviour is asserted against its source file.</summary>
public class PlaybackSessionServiceTests
{
    private static string Source => RepoFiles.Read("src", "DabRadio.App", "Services", "PlaybackSessionService.cs");

    [Test]
    public void Service_Posts_No_Notification_Of_Its_Own() =>
        Assert.Multiple(() =>
        {
            Assert.That(Source, Does.Not.Contain("StartForeground("),
                "Media3's notification manager is the only foreground promotion; a manual one clobbers its MediaStyle notification.");
            Assert.That(Source, Does.Not.Contain("Notification.Builder"),
                "The plain notification is what the bug showed in the shade instead of the media card.");
            Assert.That(Source, Does.Not.Contain("ForegroundPromotionFailed"),
                "The log method of the removed manual promotion is gone with it.");
        });

    // The build generates the service's manifest entry from these attributes under the type's JNI name; a
    // hand-written <service> for the C# type would name a class the APK does not contain, and a second
    // filtered declaration would leave MediaButtonReceiver's single-match query finding no service at all.
    [Test]
    public void Service_Is_Exported_With_The_MediaSession_IntentFilter() =>
        Assert.Multiple(() =>
        {
            Assert.That(Source, Does.Contain("[Service(Exported = true, ForegroundServiceType = ForegroundService.TypeMediaPlayback)]"),
                "The service must be exported for the media button receiver and controllers to reach it, as a mediaPlayback foreground service.");
            Assert.That(Source, Does.Contain("[IntentFilter"),
                "Media3's resumption pattern needs the service's intent filter; it is declared here, not in the manifest.");
            Assert.That(Source, Does.Contain("androidx.media3.session.MediaSessionService"),
                "The filter's action is MediaSessionService.SERVICE_INTERFACE, which MediaButtonReceiver and controllers query for.");
        });

    // Media3 auto-prepares and plays resumed items itself, never passing StartPlayback — the player's only
    // other audio-focus request — so the callback must take focus for the isForPlayback path.
    [Test]
    public void Resumption_Requests_AudioFocus_When_Playing() =>
        Assert.That(Source, Does.Contain("player.RequestResumptionAudioFocus()"),
            "Without it resumed audio plays over other apps unducked.");
}
