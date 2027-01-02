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

    // A media-button resume after process death restarts the episode at 0 when the callback ignores the
    // progress store; the saved position rides the future's start position instead.
    [Test]
    public void Resumption_Resumes_An_Episode_At_Its_Saved_Position() =>
        Assert.Multiple(() =>
        {
            Assert.That(Source, Does.Contain("GetAsync(episode.Id)"),
                "The resumption reads the episode's stored row instead of restarting it at 0.");
            Assert.That(Source, Does.Contain("EpisodeProgress.RecordResumePosition(saved)"),
                "The resume rule every playback entry point shares — a watched or missing row keeps no position, so a watched episode resumes at 0 — lives in EpisodeProgress.");
            Assert.That(Source, Does.Contain("SetResult(new MediaSession.MediaItemsWithStartPosition(new[] { item }, positionMs, 0)"),
                "The resolved position becomes the resumed item's start position.");
            Assert.That(Source, Does.Contain(".TotalMilliseconds"),
                "The saved seconds become milliseconds; dropping the conversion would resume every episode at 0.");
        });

    // A live stream keeps no position: the station path answers at 0 without a progress-store read.
    [Test]
    public void Resumption_Keeps_A_Station_At_Position_Zero() =>
        Assert.Multiple(() =>
        {
            Assert.That(Source, Does.Contain("new CompletedFuture(new MediaSession.MediaItemsWithStartPosition(new[] { item }, 0, 0))"),
                "The station (and any non-episode target) resumes at 0, straight away.");
            Assert.That(Source, Does.Contain("target is { Episode: { } resumedEpisode } && progress is not null"),
                "Only the episode branch resolves a saved position; the station's answer needs no store read.");
        });

    // The episode branch's future completes asynchronously, so a timed get that ignored its timeout could
    // block past the deadline; past it the get throws, as Media3 expects of a timed get.
    [Test]
    public void Timed_Get_Honours_Its_Timeout() =>
        Assert.Multiple(() =>
        {
            Assert.That(Source, Does.Contain("completion.Task.Wait("),
                "The timed get waits on the future's task instead of blocking on its result.");
            Assert.That(Source, Does.Contain("Java.Util.Concurrent.TimeoutException"),
                "A wait past the deadline throws, instead of blocking until the result lands.");
        });
}
