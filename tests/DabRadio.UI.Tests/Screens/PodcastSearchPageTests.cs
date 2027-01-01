using DabRadio.UI.Logging;
using DabRadio.UI.Screens;
using DabRadio.UI.Stories.Samples;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace DabRadio.UI.Tests.Screens;

/// <summary>Podcast search runs the iTunes search when the keyboard's search key is pressed, not on every keystroke: results as rows under the saved-shows group, a failure with retry, and a tap opening the show's episodes.</summary>
public class PodcastSearchPageTests : ComponentTestBase
{
    private FakeLogger<PodcastSearchPage> logger = null!;

    [SetUp]
    public void SetUp()
    {
        logger = new FakeLogger<PodcastSearchPage>();
        Context.Services.AddSingleton<ILogger<PodcastSearchPage>>(logger);
    }

    [Test]
    public async Task Opens_ShowsTheFavouritesGroupAlone()
    {
        await SavedPodcasts.SaveAsync(SampleData.PodcastShows[2]); // Software Unscripted.
        var cut = Context.Render<PodcastSearchPage>();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid^=podcast-show-]"), Has.Count.EqualTo(1), "An empty field searches nothing.");
            Assert.That(PodcastSearch.Searches, Is.EqualTo(0));
        });
    }

    [Test]
    public async Task Typing_alone_runs_no_search()
    {
        var cut = Context.Render<PodcastSearchPage>();

        cut.Find("[data-testid=podcast-search]").Input("s");
        cut.Find("[data-testid=podcast-search]").Input("so");
        cut.Find("[data-testid=podcast-search]").Input("soft");
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(PodcastSearch.Searches, Is.EqualTo(0), "Keystrokes alone search nothing; the search key runs the query.");
            Assert.That(cut.FindAll("[data-testid^=podcast-show-]"), Is.Empty);
        });
    }

    [Test]
    public async Task SearchKey_RunsTheQuery_and_shows_the_results()
    {
        var cut = Context.Render<PodcastSearchPage>();

        cut.Find("[data-testid=podcast-search]").Input("software");
        cut.Find("[data-testid=podcast-search]").KeyDown(Key.Enter);
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(PodcastSearch.LastTerm, Is.EqualTo("software"));
            Assert.That(cut.FindAll("[data-testid^=podcast-show-]"), Has.Count.EqualTo(3));
        });
    }

    [Test]
    public async Task SearchKey_SlowAnswer_hides_the_spinner_and_shows_the_results()
    {
        PodcastSearch.Delay = TimeSpan.FromMilliseconds(100);
        var cut = Context.Render<PodcastSearchPage>();

        cut.Find("[data-testid=podcast-search]").Input("software");
        cut.Find("[data-testid=podcast-search]").KeyDown(Key.Enter);
        await WaitForRendererAsync();

        Assert.That(cut.Find("[data-testid=podcasts-loading]"), Is.Not.Null, "The spinner shows while the search is in flight.");

        var spinnerGone = false;
        for (var attempt = 0; attempt < 40 && !spinnerGone; attempt++)
        {
            await Task.Delay(50);
            await WaitForRendererAsync();
            spinnerGone = cut.FindAll("[data-testid=podcasts-loading]").Count == 0;
        }

        Assert.That(spinnerGone, Is.True, "The spinner goes when the answer lands, without another keystroke to redraw.");
        Assert.That(cut.FindAll("[data-testid^=podcast-show-]"), Has.Count.EqualTo(3));
    }

    [Test]
    public async Task Search_emptied_reruns_the_query_on_the_typed_term_alone()
    {
        var cut = Context.Render<PodcastSearchPage>();

        cut.Find("[data-testid=podcast-search]").Input("software");
        cut.Find("[data-testid=podcast-search]").KeyDown(Key.Enter);
        await WaitForRendererAsync();
        cut.Find("[data-testid=podcast-search]").Input("");
        cut.Find("[data-testid=podcast-search]").KeyDown(Key.Enter);
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(PodcastSearch.Searches, Is.EqualTo(1), "An empty field starts no search, key or no key.");
            Assert.That(cut.FindAll("[data-testid^=podcast-show-]"), Is.Empty, "The results go with the term.");
        });
    }

    [Test]
    public async Task Search_ExcludesSavedShows_from_the_results()
    {
        await SavedPodcasts.SaveAsync(SampleData.PodcastShows[2]); // Software Unscripted, also a result.
        var cut = Context.Render<PodcastSearchPage>();
        await WaitForRendererAsync();

        cut.Find("[data-testid=podcast-search]").Input("software");
        cut.Find("[data-testid=podcast-search]").KeyDown(Key.Enter);
        await WaitForRendererAsync();

        var rows = cut.FindAll("[data-testid^=podcast-show-]");
        Assert.Multiple(() =>
        {
            Assert.That(rows, Has.Count.EqualTo(3), "The saved show appears once, in its group.");
            Assert.That(rows[0].GetAttribute("data-testid"), Is.EqualTo("podcast-show-unscripted"), "The Favourites group leads.");
        });
    }

    [Test]
    public async Task SearchFailed_ShowsLoadFailed_logs_and_retry_rerunsTheQuery()
    {
        PodcastSearch.Fails = true;
        var cut = Context.Render<PodcastSearchPage>();

        cut.Find("[data-testid=podcast-search]").Input("software");
        cut.Find("[data-testid=podcast-search]").KeyDown(Key.Enter);
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=podcasts-failed-error]"), Is.Not.Null);
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Does.Contain(UiEvent.PodcastsSearchFailed));
        });

        PodcastSearch.Fails = false;
        cut.Find("[data-testid=podcasts-failed-retry]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(PodcastSearch.Searches, Is.EqualTo(2), "Try again re-runs the query the field holds.");
            Assert.That(cut.FindAll("[data-testid^=podcast-show-]"), Has.Count.EqualTo(3));
        });
    }

    [Test]
    public async Task Zero_matches_ShowsTheEmptyState()
    {
        PodcastSearch.Results = [];
        var cut = Context.Render<PodcastSearchPage>();

        cut.Find("[data-testid=podcast-search]").Input("zzz");
        cut.Find("[data-testid=podcast-search]").KeyDown(Key.Enter);
        await WaitForRendererAsync();

        Assert.That(cut.Find("[data-testid=podcasts-empty-message]").TextContent, Is.EqualTo("No podcasts match"));
    }

    [Test]
    public async Task Row_TapOpensTheEpisodes()
    {
        var nav = Context.Services.GetRequiredService<NavigationManager>();
        var cut = Context.Render<PodcastSearchPage>();

        cut.Find("[data-testid=podcast-search]").Input("software");
        cut.Find("[data-testid=podcast-search]").KeyDown(Key.Enter);
        await WaitForRendererAsync();
        cut.Find("[data-testid=podcast-show-hacking]").Click();
        await WaitForRendererAsync();

        Assert.That(nav.Uri, Does.EndWith("/podcasts/episodes/show-hacking"));
    }

    [Test]
    public void Back_ReturnsToThePodcastsTab()
    {
        var nav = Context.Services.GetRequiredService<NavigationManager>();
        var cut = Context.Render<PodcastSearchPage>();

        cut.Find("[data-testid=back]").Click();

        Assert.That(nav.Uri, Does.EndWith("/podcasts"));
    }
}
