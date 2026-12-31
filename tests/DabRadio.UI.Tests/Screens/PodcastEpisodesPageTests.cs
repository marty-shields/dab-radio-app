using DabRadio.Core.Domain;
using DabRadio.Core.Services;
using DabRadio.UI.Logging;
using DabRadio.UI.Screens;
using DabRadio.UI.Stories.Samples;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Shields.UI.Components.Feedback;

namespace DabRadio.UI.Tests.Screens;

/// <summary>The episode list resolves the show — the saved record or an iTunes lookup — fetches its feed, and a tap plays the episode,
/// resuming at its saved place or, past its end, marking it watched with a toast — and returns to the Podcasts tab.</summary>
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
        await SavedPodcasts.SaveAsync(Show);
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
            var failure = LoggedEvents.Of(logger).Single(e => e.Id == UiEvent.PodcastEpisodesLoadFailed);
            Assert.That(failure.Message, Does.Contain("the show could not be resolved"), "the log says why it failed");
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
            var failure = LoggedEvents.Of(logger).Single(e => e.Id == UiEvent.PodcastEpisodesLoadFailed);
            Assert.That(failure.Message, Does.Contain("the fake feed failed"), "the log carries the feed's reason");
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
    public async Task Pick_resumes_at_saved_position()
    {
        await SavedPodcasts.SaveAsync(Show);
        var episode = SampleData.PodcastEpisodes[1]; // Ep 117, 52:00.
        Progress.Seed(episode, 1200, 3120); // 20 of 52 minutes in.
        var nav = Context.Services.GetRequiredService<NavigationManager>();
        var cut = RenderShow();
        await WaitForRendererAsync();

        cut.Find("[data-testid=episode-ep-117]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Player.CurrentEpisode, Is.EqualTo(episode));
            Assert.That(Player.State, Is.EqualTo(PlayerState.Playing));
            Assert.That(Player.Position, Is.EqualTo(TimeSpan.FromSeconds(1200)), "playback resumes where the row left off");
            Assert.That(Progress.MarkedWatched, Is.Empty);
            Assert.That(nav.Uri, Does.EndWith("/podcasts"));
        });
    }

    [Test]
    public async Task Pick_watched_or_new_starts_at_zero()
    {
        await SavedPodcasts.SaveAsync(Show);
        Progress.Seed(SampleData.PodcastEpisodes[0], 900, 2880, watched: true); // A watched row keeps no place in the store; the place guards against a resume regression.
        var nav = Context.Services.GetRequiredService<NavigationManager>();
        var cut = RenderShow();
        await WaitForRendererAsync();

        cut.Find("[data-testid=episode-ep-118]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Player.CurrentEpisode, Is.EqualTo(SampleData.PodcastEpisodes[0]));
            Assert.That(Player.Position, Is.EqualTo(TimeSpan.Zero), "a watched episode plays from the start");
        });

        cut.Find("[data-testid=episode-ep-116]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Player.CurrentEpisode, Is.EqualTo(SampleData.PodcastEpisodes[2]), "an episode with no row plays from the start");
            Assert.That(Player.Position, Is.EqualTo(TimeSpan.Zero));
            Assert.That(nav.Uri, Does.EndWith("/podcasts"));
        });
    }

    [Test]
    public async Task Pick_past_end_marks_watch_and_toasts()
    {
        await SavedPodcasts.SaveAsync(Show);
        var episode = SampleData.PodcastEpisodes[1]; // Ep 117, 52:00.
        Progress.Seed(episode, 3120, 3120); // At the end, still unwatched.
        var snackbar = Context.Services.GetRequiredService<SnackbarService>();
        var nav = Context.Services.GetRequiredService<NavigationManager>();
        var cut = RenderShow();
        await WaitForRendererAsync();

        cut.Find("[data-testid=episode-ep-117]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Progress.MarkedWatched, Is.EqualTo(new[] { episode.Id }));
            Assert.That(snackbar.Current!.Text, Is.EqualTo($"{episode.Title} is past its end — marked watched"));
            Assert.That(Player.CurrentEpisode, Is.EqualTo(episode));
            Assert.That(Player.Position, Is.EqualTo(TimeSpan.Zero), "it plays from the start");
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
