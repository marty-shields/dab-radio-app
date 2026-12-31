using DabRadio.Core.Domain;
using DabRadio.Core.Services;
using DabRadio.UI.Logging;
using DabRadio.UI.Screens;
using DabRadio.UI.Stories.Samples;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace DabRadio.UI.Tests.Screens;

/// <summary>The episode list resolves the show — the saved record or an iTunes lookup — fetches its feed, and a tap plays the episode and returns to the Podcasts tab.</summary>
public class PodcastEpisodesPageTests : ComponentTestBase
{
    private static readonly PodcastShow Show = SampleData.PodcastShows[0]; // The Daily Build.

    private FakeLogger<PodcastEpisodesPage> logger = null!;

    [SetUp]
    public void SetUp()
    {
        logger = new FakeLogger<PodcastEpisodesPage>();
        Context.Services.AddSingleton<ILogger<PodcastEpisodesPage>>(logger);
    }

    private IRenderedComponent<PodcastEpisodesPage> RenderShow(string showId = "show-daily-build") =>
        Context.Render<PodcastEpisodesPage>(p => p.Add(x => x.ShowId, showId));

    [Test]
    public async Task Loads_a_saved_show_its_feed_lists()
    {
        SavedPodcasts.Save(Show);
        var cut = RenderShow();

        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid^=episode-]"), Has.Count.EqualTo(3));
            Assert.That(PodcastFeed.LastShow, Is.EqualTo(Show), "The saved record feeds the fetch; no lookup needed.");
            Assert.That(PodcastSearch.Lookups, Is.EqualTo(0));
        });
    }

    [Test]
    public async Task Loads_an_unsaved_show_through_the_lookup()
    {
        var cut = RenderShow();

        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid^=episode-]"), Has.Count.EqualTo(3));
            Assert.That(PodcastSearch.Lookups, Is.EqualTo(1));
            Assert.That(PodcastFeed.LastShow, Is.EqualTo(Show));
        });
    }

    [Test]
    public async Task LookupFailure_ShowsLoadFailed_and_logs()
    {
        PodcastSearch.LookupFails = true;
        var cut = RenderShow("show-unknown");

        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=episodes-failed-error]"), Is.Not.Null);
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Does.Contain(UiEvent.PodcastEpisodesLoadFailed));
        });
    }

    [Test]
    public async Task FeedFailure_ShowsLoadFailed_and_retry_refetches()
    {
        PodcastFeed.Fails = true;
        var cut = RenderShow();

        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=episodes-failed-error]"), Is.Not.Null);
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Does.Contain(UiEvent.PodcastEpisodesLoadFailed));
        });

        PodcastFeed.Fails = false;
        cut.Find("[data-testid=episodes-failed-retry]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(PodcastFeed.Loads, Is.EqualTo(2));
            Assert.That(cut.FindAll("[data-testid^=episode-]"), Has.Count.EqualTo(3));
        });
    }

    [Test]
    public async Task Episode_Tap_PlaysIt_savesIt_as_last_and_returns_to_the_tab()
    {
        SavedPodcasts.Save(Show);
        var nav = Context.Services.GetRequiredService<NavigationManager>();
        var cut = RenderShow();
        await WaitForRendererAsync();

        cut.Find("[data-testid=episode-ep-117]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Player.CurrentEpisode, Is.EqualTo(SampleData.PodcastEpisodes[1]));
            Assert.That(Player.State, Is.EqualTo(PlayerState.Playing));
            Assert.That(LastEpisodes.Saved, Is.EqualTo(SampleData.PodcastEpisodes[1]));
            Assert.That(nav.Uri, Does.EndWith("/podcasts"));
        });
    }

    [Test]
    public void Back_ReturnsToThePodcastsTab()
    {
        var nav = Context.Services.GetRequiredService<NavigationManager>();
        var cut = RenderShow();

        cut.Find("[data-testid=back]").Click();

        Assert.That(nav.Uri, Does.EndWith("/podcasts"));
    }
}
