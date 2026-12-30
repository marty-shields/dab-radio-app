using DabRadio.E2E.Tests.Screens;
using Reqnroll;

namespace DabRadio.E2E.Tests.Steps;

[Binding]
public sealed class PlaybackSteps(WebView web)
{
    [When(@"I open Stations and select the first station")]
    public void WhenOpenStationsAndSelectFirst()
    {
        web.Tap("stations");
        web.Eventually(() => web.Exists("station-row"), Is.True);
        web.Tap("station-row");
    }

    [When(@"I tap Play")]
    public void WhenTapPlay() => web.Tap("play");

    [Then(@"home shows playing transport within (.*) seconds")]
    public void ThenHomeShowsPlaying(int seconds)
    {
        web.Eventually(() => web.Exists("stop"), Is.True, $"playing within {seconds}s");
    }
}
