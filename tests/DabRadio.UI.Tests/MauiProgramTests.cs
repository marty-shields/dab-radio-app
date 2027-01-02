namespace DabRadio.UI.Tests;

/// <summary>The App can't be referenced from the tests, so its startup wiring is asserted against the source file.</summary>
public class MauiProgramTests
{
    private static string Source => RepoFiles.Read("src", "DabRadio.App", "MauiProgram.cs");

    [Test]
    public void Startup_ResolvesTheEpisodeProgressTracker() =>
        Assert.That(Source, Does.Contain("GetRequiredService<EpisodeProgressTracker>()"),
            "Resolving the tracker runs its constructor, which starts the episode progress loop for the app's lifetime.");

    [Test]
    public void Startup_RegistersTheEpisodeDownloaderUnderAppData() =>
        Assert.Multiple(() =>
        {
            Assert.That(Source, Does.Contain("AddSingleton<IEpisodeDownloader>"),
                "The tracker and the episode list resolve the downloader from the app's services.");
            Assert.That(Source, Does.Contain("FileSystem.AppDataDirectory, \"downloads\""),
                "Downloaded files live in the app data folder's downloads subfolder.");
        });

    [Test]
    public void Startup_RegistersTheDownloadAndArtworkClientsThroughTheFactoryPool() =>
        Assert.Multiple(() =>
        {
            // The two clients the app registers keep their other parameters at the registration site, but their
            // HttpClients come from the factory pool with their timeout configured there, not in a new HttpClient.
            Assert.That(Source, Does.Contain("AddHttpClient(EpisodeDownloader.HttpClientName"),
                "The downloader's named client lives in the factory pool.");
            Assert.That(Source, Does.Contain("Timeout.InfiniteTimeSpan"),
                "An episode's whole body must not time out, so the downloader's client carries no timeout.");
            Assert.That(Source, Does.Contain("CreateClient(EpisodeDownloader.HttpClientName)"),
                "The downloader is built over the pool's client, not one it creates itself.");
            Assert.That(Source, Does.Contain("AddHttpClient(NotificationArtwork.HttpClientName"),
                "The artwork client lives in the factory pool too.");
            Assert.That(Source, Does.Contain("NotificationArtwork.DownloadTimeout"),
                "The artwork client keeps its ten-second timeout in the pool's configuration.");
            Assert.That(Source, Does.Contain("CreateClient(NotificationArtwork.HttpClientName)"),
                "The artwork client is built over the pool's client.");
        });

    [Test]
    public void Startup_RemovesTheLegacyLastEpisodePreference() =>
        Assert.Multiple(() =>
        {
            Assert.That(Source, Does.Contain("LegacyLastEpisodeKey = \"last-episode\""),
                "The key the deleted PreferencesLastEpisodeStore wrote (git history, c3ef8a2); it must match exactly.");
            Assert.That(Source, Does.Contain("Preferences.Remove(LegacyLastEpisodeKey)"),
                "Upgraded devices keep the stale key; startup removes it.");
        });

    [Test]
    public void Startup_RegistersTheLastPlayTargetStore() =>
        Assert.That(Source, Does.Contain("AddSingleton<LastPlayTargetStore>()"),
            "The session service resolves the store from the app's services; without the registration resumption after process death silently finds no store.");
}
