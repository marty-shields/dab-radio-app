using DabRadio.E2E.Tests.Screens;
using Reqnroll;

namespace DabRadio.E2E.Tests.Steps;

/// <summary>
/// The podcast search flow: the Podcasts tab's Search button, the iTunes search field and the show's episode
/// screen. The search runs against the real iTunes API, so the result waits are generous.
/// </summary>
[Binding]
public sealed class PodcastSearchSteps(WebView web)
{
    /// <summary>The show rows; the search field's own testid starts with the same prefix and is not a row.</summary>
    private const string ShowRows = "[data-testid^=\"podcast-\"]:not([data-testid=\"podcast-search\"])";

    private const string EpisodeRows = "[data-testid^=\"episode-\"]";

    [When(@"I open the Podcasts tab")]
    public void WhenIOpenThePodcastsTab()
    {
        web.Tap("nav-podcasts");
        web.Eventually(() => web.Text("screen-title"), Is.EqualTo("Podcasts"));
    }

    [When(@"I tap the Search button")]
    public void WhenITapTheSearchButton()
    {
        web.Tap("add-button");
        web.WaitUntil(() => web.Exists("podcast-search"), "the podcast search did not open");
    }

    [When(@"I search podcasts for ""(.*)""")]
    public void WhenISearchPodcastsFor(string term)
    {
        web.Type("podcast-search", term);
        web.Submit("podcast-search");
    }

    [Then(@"the podcast search shows at least one show")]
    public void ThenThePodcastSearchShowsAtLeastOneShow()
    {
        web.WaitUntil(() => web.FindAll(ShowRows).Count > 0, "no show rows", TimeSpan.FromSeconds(30));
    }

    [When(@"I open the first podcast result")]
    public void WhenIOpenTheFirstPodcastResult() => web.FindAll(ShowRows).First().Click();

    [Then(@"the episode screen shows the show's episodes")]
    public void ThenTheEpisodeScreenShowsTheShowsEpisodes()
    {
        web.WaitUntil(() => web.FindAll(EpisodeRows).Count > 0, "no episode rows", TimeSpan.FromSeconds(60));
    }
}
