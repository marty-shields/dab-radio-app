using DabRadio.E2E.Tests.Screens;
using Reqnroll;

namespace DabRadio.E2E.Tests.Steps;

[Binding]
public sealed class PlaybackSteps(WebView web)
{
    private const string StationRows = "[data-testid^=\"station-\"]";

    [When(@"I open Stations and select the first station")]
    public void WhenOpenStationsAndSelectFirst()
    {
        web.Tap("add-button");
        web.WaitUntil(() => web.FindAll(StationRows).Count > 0, "no station rows");
        web.FindAll(StationRows).First().Click();
    }

    [Then(@"home shows playing transport within (.*) seconds")]
    public void ThenHomeShowsPlaying(int seconds)
    {
        web.Eventually(() => web.Exists("stop"), Is.True, $"playing within {seconds}s");
    }

    [Then(@"home shows playing or a playback error within (.*) seconds")]
    public void ThenHomeShowsPlayingOrError(int seconds)
    {
        web.WaitUntil(
            () => web.Exists("stop") || web.Exists("home-error"),
            $"playing or a playback error within {seconds}s",
            TimeSpan.FromSeconds(seconds));
    }

    [Then(@"home shows the playback error card within (.*) seconds")]
    public void ThenHomeShowsThePlaybackErrorCard(int seconds)
    {
        web.WaitUntil(() => web.Exists("home-error"), $"the error card within {seconds}s", TimeSpan.FromSeconds(seconds));
        Assert.That(web.Text("home-error-reason"), Is.Not.Empty, "the error card carried no reason");
    }
}
