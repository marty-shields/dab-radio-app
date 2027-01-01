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

/// <summary>Podcasts shows the playing episode: restored paused on a cold start, playing or failed while the player runs; its star saves the episode's show and the list under the card holds the saved shows.</summary>
public class PodcastPageTests : ComponentTestBase
{
    private static readonly PodcastEpisode Episode = SampleData.PodcastEpisodes[0]; // Ep 118, The Daily Build.
    private static readonly PodcastShow Show = SampleData.PodcastShows[0]; // The Daily Build, the episode's show.

    private FakeLogger<PodcastPage> logger = null!;

    [SetUp]
    public void SetUp()
    {
        logger = new FakeLogger<PodcastPage>();
        Context.Services.AddSingleton<ILogger<PodcastPage>>(logger);
    }

    [Test]
    public async Task Nav_PodcastsItemCurrentRadioReturns()
    {
        var nav = Context.Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("/podcasts");
        var cut = Context.Render<PodcastPage>();

        Assert.That(cut.Find("[data-testid=nav-podcasts]").GetAttribute("aria-current"), Is.EqualTo("page"), "The Podcasts item is the current tab.");

        cut.Find("[data-testid=nav-podcasts]").Click();
        await WaitForRendererAsync();
        Assert.That(nav.Uri, Does.EndWith("/podcasts"), "The current tab raises nothing.");

        cut.Find("[data-testid=nav-radio]").Click();
        await WaitForRendererAsync();
        Assert.That(nav.Uri, Does.EndWith("/"), "The Radio item returns to the Radio tab.");
    }

    [Test]
    public async Task Nav_SwitchingTabsKeepsTheEpisodePlaying()
    {
        Player.Play(Episode);
        var cut = Context.Render<PodcastPage>();

        cut.Find("[data-testid=nav-radio]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Player.State, Is.EqualTo(PlayerState.Playing), "Tab switching never stops playback.");
            Assert.That(Player.CurrentEpisode, Is.EqualTo(Episode));
        });
    }

    [Test]
    public async Task AddButton_NavigatesToPodcastSearch()
    {
        var nav = Context.Services.GetRequiredService<NavigationManager>();
        var cut = Context.Render<PodcastPage>();

        cut.Find("[data-testid=add-button]").Click();
        await WaitForRendererAsync();

        Assert.That(nav.Uri, Does.EndWith("/podcasts/search"));
    }

    [Test]
    public async Task Restores_last_episode_paused()
    {
        Progress.Seed(Episode, 600, 2880); // In progress, 10 minutes in.

        var cut = Context.Render<PodcastPage>();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Player.CurrentEpisode, Is.EqualTo(Episode), "the cold start restores the in-progress row");
            Assert.That(cut.Find("[data-testid=now-playing]").TextContent, Does.Contain(Episode.Title));
            Assert.That(cut.FindAll("[data-testid=play]"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("[data-testid=stop]"), Is.Empty);
        });
        Assert.That(Player.State, Is.EqualTo(PlayerState.Stopped), "A cold start never autoplays.");
    }

    [Test]
    public async Task Restores_SkipsTheEpisodeWhenRadioHoldsThePlayer()
    {
        Progress.Seed(Episode, 600, 2880);
        Player.Show(SampleData.Stations[0]);

        Context.Render<PodcastPage>();
        await WaitForRendererAsync();

        Assert.That(Player.CurrentEpisode, Is.Null, "the restored episode would take the player from the station");
    }

    [Test]
    public async Task Restores_SkipsTheEpisodeWhenOneIsPlaying()
    {
        Progress.Seed(Episode, 600, 2880);
        Player.Play(SampleData.PodcastEpisodes[1]);

        Context.Render<PodcastPage>();
        await WaitForRendererAsync();

        Assert.That(Player.CurrentEpisode, Is.EqualTo(SampleData.PodcastEpisodes[1]), "the restore never stops a running stream");
    }

    [Test]
    public async Task Play_StartsTheEpisode()
    {
        Player.Show(Episode);
        var cut = Context.Render<PodcastPage>();

        cut.Find("[data-testid=play]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Player.CurrentEpisode, Is.EqualTo(Episode));
            Assert.That(Player.State, Is.EqualTo(PlayerState.Playing));
            Assert.That(cut.FindAll("[data-testid=stop]"), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Mark_watch_deletes_progress_and_hides_check()
    {
        Player.Show(Episode);
        Progress.Seed(Episode, 600, 2880);
        var cut = Context.Render<PodcastPage>();
        await WaitForRendererAsync();

        await cut.Find("[data-testid=mark-watched]").ClickAsync();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Progress.MarkedWatched, Is.EqualTo(new[] { Episode.Id }));
            Assert.That(Progress.Rows.Single().PositionSeconds, Is.EqualTo(0), "marking watched drops any saved place");
            Assert.That(Downloader.Deleted, Is.EqualTo(new[] { Episode.Id }), "watching frees the episode's download at once");
            Assert.That(cut.FindAll("[data-testid=mark-watched]"), Is.Empty, "the check disappears where it stood, no navigation");
            Assert.That(cut.Find("[data-testid=now-playing]"), Is.Not.Null);
        });
    }

    [Test]
    public void Idle_ShowsTheEmptyState()
    {
        var cut = Context.Render<PodcastPage>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=podcast-idle-message]").TextContent, Is.EqualTo("No episode selected"));
            Assert.That(cut.FindAll("[data-testid=now-playing]"), Is.Empty);
        });
    }

    [Test]
    public void Favourites_hidden_when_empty()
    {
        var cut = Context.Render<PodcastPage>();

        Assert.That(cut.FindAll(".section"), Is.Empty);
    }

    [Test]
    public async Task Favourites_list_shows_the_saved_shows()
    {
        await SavedPodcasts.SaveAsync(SampleData.PodcastShows[2]); // Software Unscripted, so the row is not the list's first.
        var cut = Context.Render<PodcastPage>();
        await WaitForRendererAsync();

        Assert.That(cut.Find("[data-testid=podcast-show-unscripted]").TextContent, Does.Contain("Software Unscripted"));
    }

    [Test]
    public async Task Star_SavesTheEpisodesShowAndFillsTheStar()
    {
        Player.Show(Episode);
        var cut = Context.Render<PodcastPage>();

        await cut.Find("[data-testid=favourite]").ClickAsync();
        await WaitForRendererAsync();

        var saved = await SavedPodcasts.GetSavedAsync();
        Assert.Multiple(() =>
        {
            Assert.That(saved, Is.EqualTo(new[] { Show }), "the show is looked up by the episode's show id");
            Assert.That(PodcastSearch.Lookups, Is.EqualTo(1));
            Assert.That(cut.Find("[data-testid=favourite]").GetAttribute("aria-label"), Is.EqualTo("Saved"));
        });
    }

    [Test]
    public async Task Star_Twice_UnsavesTheShow()
    {
        Player.Show(Episode);
        await SavedPodcasts.SaveAsync(Show);
        var cut = Context.Render<PodcastPage>();
        await WaitForRendererAsync();
        Assert.That(cut.Find("[data-testid=favourite]").GetAttribute("aria-label"), Is.EqualTo("Saved"));

        await cut.Find("[data-testid=favourite]").ClickAsync();
        await WaitForRendererAsync();

        var saved = await SavedPodcasts.GetSavedAsync();
        Assert.Multiple(() =>
        {
            Assert.That(saved, Is.Empty);
            Assert.That(cut.Find("[data-testid=favourite]").GetAttribute("aria-label"), Is.EqualTo("Save show"));
            Assert.That(PodcastSearch.Lookups, Is.EqualTo(0), "unsaving needs no lookup");
        });
    }

    [Test]
    public async Task Star_WhenTheLookupFails_LogsAndSavesNothing()
    {
        Player.Show(Episode);
        PodcastSearch.LookupFails = true;
        var cut = Context.Render<PodcastPage>();

        await cut.Find("[data-testid=favourite]").ClickAsync();
        await WaitForRendererAsync();

        var saved = await SavedPodcasts.GetSavedAsync();
        Assert.Multiple(() =>
        {
            Assert.That(saved, Is.Empty);
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Does.Contain(UiEvent.PodcastShowSaveFailed));
        });
    }

    [Test]
    public async Task FavouritesRow_TapOpensTheEpisodes()
    {
        await SavedPodcasts.SaveAsync(Show);
        Player.Show(Episode);
        var nav = Context.Services.GetRequiredService<NavigationManager>();
        var cut = Context.Render<PodcastPage>();
        await WaitForRendererAsync();

        cut.Find("[data-testid=podcast-show-daily-build]").Click();
        await WaitForRendererAsync();

        Assert.That(nav.Uri, Does.EndWith("/podcasts/episodes/show-daily-build"));
    }

    [Test]
    public async Task SettingsButton_OpensSettings()
    {
        var nav = Context.Services.GetRequiredService<NavigationManager>();
        var cut = Context.Render<PodcastPage>();

        cut.Find("[data-testid=settings]").Click();
        await WaitForRendererAsync();

        Assert.That(nav.Uri, Does.EndWith("/settings"));
    }
}
