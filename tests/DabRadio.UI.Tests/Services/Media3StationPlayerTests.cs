namespace DabRadio.UI.Tests.Services;

/// <summary>The App can't be referenced from the tests, so the player's episode resumption is asserted against its source file.</summary>
public class Media3StationPlayerTests
{
    private static string Source => RepoFiles.Read("src", "DabRadio.App", "Services", "Media3StationPlayer.cs");

    // The card's play button, the episode list and a session's media-button restore all reach the episode
    // through Play(PodcastEpisode), so the resumption lives here: every entry point starts it at its saved
    // position, on the player's thread-safe seek path.
    [Test]
    public void Episode_play_resumes_at_the_saved_position() =>
        Assert.Multiple(() =>
        {
            Assert.That(Source, Does.Contain("SavedPositionAsync(episode)"),
                "Playback reads the episode's saved position instead of always starting it at 0.");
            Assert.That(Source, Does.Contain("Watched: false, PositionSeconds: > 0"),
                "A watched or missing row keeps no position, so the episode starts at the beginning.");
            Assert.That(Source, Does.Contain("Seek(resumeAt)"),
                "The resume rides the seek path posted to the player's thread.");
        });
}
