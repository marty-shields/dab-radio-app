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
