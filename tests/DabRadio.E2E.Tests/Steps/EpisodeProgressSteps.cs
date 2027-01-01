using System.Text;
using DabRadio.E2E.Tests.Device;
using DabRadio.E2E.Tests.Screens;
using OpenQA.Selenium;
using Reqnroll;

namespace DabRadio.E2E.Tests.Steps;

/// <summary>
/// The episode-progress flow: the seeded show's rows, the tracker's save, and the cold start's restore. The save has
/// no UI signal, so the wait reads the app's own log line for it (event 1401), which Debug builds write — these
/// scenarios run against the Debug app, whose log the failure artifacts already pull.
/// </summary>
[Binding]
public sealed class EpisodeProgressSteps(WebView web, Native native)
{
    private const string EpisodeRows = "[data-testid^=\"episode-\"]";

    [When(@"I open the seeded podcast")]
    public void WhenOpenSeededPodcast()
    {
        web.Tap("nav-podcasts");
        web.Tap($"podcast-{SeedSteps.ShowId}");
        web.WaitUntil(() => web.FindAll(EpisodeRows).Count == SeedSteps.SeededEpisodes.Length,
            $"the seeded show did not list its {SeedSteps.SeededEpisodes.Length} episodes");
    }

    [When(@"I play the episode ""(.*)""")]
    public void WhenPlayEpisode(string title)
    {
        web.Tap($"episode-{SeedSteps.Episode(title).Id}");
        web.Eventually(() => web.Exists("stop"), Is.True, $"playing {title}");
    }

    [When(@"I stop playback")]
    public void WhenStopPlayback() => web.Tap("stop");

    [When(@"I mark the playing episode watched")]
    public void WhenMarkWatched() => web.Tap("mark-watched");

    [When(@"I restart the app")]
    public void WhenRestartApp()
    {
        AppiumSetup.Adb.Shell("am", "force-stop", AppiumSetup.App.Package);
        native.Launch();
    }

    [Then(@"every episode row shows ""(.*)"" and none shows a mark")]
    public void ThenEveryRowShowsDateAndNoMark(string detail)
    {
        foreach (var episode in SeedSteps.SeededEpisodes)
        {
            Assert.That(web.Text($"episode-{episode.Id}"), Does.Contain(detail), $"{episode.Id}'s row did not show {detail}");
        }

        Assert.That(MarkCount("[data-testid^=episode-] .trailing svg"), Is.EqualTo(0), "no episode is watched or downloaded yet");
    }

    [Then(@"the app saves the progress of ""(.*)""")]
    public void ThenAppSavesProgress(string title) => WaitEpisodeSaved(SeedSteps.Episode(title).Id);

    [Then(@"the row of ""(.*)"" shows ""(.*)""")]
    public void ThenRowShows(string title, string aside) =>
        Assert.That(web.Text($"episode-{SeedSteps.Episode(title).Id}"), Does.Contain(aside), $"the row did not show {aside}");

    [Then(@"the row of ""(.*)"" shows a watched check")]
    public void ThenRowShowsWatchedCheck(string title)
    {
        var episode = SeedSteps.Episode(title);
        Assert.That(web.FindAll($"[data-testid=\"episode-{episode.Id}\"] .trailing svg.icon.success"), Has.Count.EqualTo(1),
            "the row did not show the watched check");
        Assert.That(MarkCount("[data-testid^=episode-] .trailing svg"), Is.EqualTo(1), "only the watched episode's row shows a check");
    }

    [Then(@"the now-playing card shows the mark-watched check")]
    public void ThenCardShowsCheck() =>
        web.Eventually(() => web.Exists("mark-watched"), Is.True, "the card did not show the mark-watched check");

    [Then(@"the mark-watched check is gone")]
    public void ThenCheckIsGone() =>
        web.Eventually(() => web.Exists("mark-watched"), Is.False, "the check stayed after marking watched");

    [Then(@"the Podcasts tab shows ""(.*)"" restored paused")]
    public void ThenRestoredPaused(string title)
    {
        web.Tap("nav-podcasts");
        web.Eventually(() => web.Exists("episode-name"), Is.True, "the cold start did not restore the episode");
        Assert.Multiple(() =>
        {
            Assert.That(web.Text("episode-name"), Is.EqualTo(title), "the cold start restored the wrong episode");
            Assert.That(web.Exists("stop"), Is.False, "the restored episode must not autoplay");
            Assert.That(web.Exists("play"), Is.True, "the restored episode offers no Play");
        });
    }

    [Then(@"the Podcasts tab shows no episode")]
    public void ThenPodcastsIdle()
    {
        web.Tap("nav-podcasts");
        web.Eventually(() => web.Exists("podcast-idle"), Is.True, "the cold start restored an episode it should not have");
        Assert.That(web.Exists("now-playing"), Is.False, "the tab still shows a now-playing card");
    }

    private int MarkCount(string selector) => web.FindAll(selector).Count;

    /// <summary>
    /// Waits for the app's confirmation that the row landed: the tracker logs the save (event 1401) when it writes,
    /// and the save has no UI signal. The log file appears with the app's first write, so a failed pull just keeps
    /// waiting; the 10-second save loop needs well under the 30-second deadline.
    /// </summary>
    private void WaitEpisodeSaved(string episodeId)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                var log = Encoding.UTF8.GetString(AppiumSetup.Driver.PullFile(AppiumSetup.App.LogPath));
                if (log.Contains($"Episode progress saved for {episodeId}"))
                {
                    return;
                }
            }
            catch (WebDriverException)
            {
                // The log file does not exist until the app's first write.
            }

            Thread.Sleep(TimeSpan.FromSeconds(1));
        }

        Assert.Fail($"the app never logged saving the progress of {episodeId}");
    }
}
