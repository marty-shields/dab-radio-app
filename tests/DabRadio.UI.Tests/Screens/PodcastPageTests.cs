using System.Reflection;
using DabRadio.Core.Domain;
using DabRadio.Core.Services;
using DabRadio.UI.Playback;
using DabRadio.UI.Screens;
using DabRadio.UI.Stories.Samples;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace DabRadio.UI.Tests.Screens;

/// <summary>Podcasts shows the playing episode: restored paused on a cold start, playing or failed while the player runs; the list under the card holds the saved shows.</summary>
public class PodcastPageTests : ComponentTestBase
{
    private static readonly PodcastEpisode Episode = SampleData.PodcastEpisodes[0]; // Ep 118, The Daily Build.
    private static readonly PodcastShow Show = SampleData.PodcastShows[0]; // The Daily Build, the episode's show.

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
    public async Task Seeking_the_bar_moves_the_player()
    {
        Player.Show(Episode);
        Player.Duration = TimeSpan.FromMinutes(48);
        SeekModule(withBox: true);
        var cut = Context.Render<PodcastPage>();
        await WaitForRendererAsync();

        // The track spans 200px at x=0: a release at x=150 is three quarters of the 48-minute episode.
        cut.Find("[data-testid=episode-progress-track]").TriggerEvent("onpointerdown", new PointerEventArgs { ClientX = 150, PointerId = 1 });
        cut.Find("[data-testid=episode-progress-track]").TriggerEvent("onpointerup", new PointerEventArgs { ClientX = 150, PointerId = 1 });
        await WaitForRendererAsync();

        Assert.That(Player.Position, Is.EqualTo(TimeSpan.FromMinutes(36)), "the seek reaches the player, which moves playback");
    }

    [Test]
    public async Task Position_change_updates_the_bar()
    {
        Player.Show(Episode);
        Player.Duration = TimeSpan.FromMinutes(48);
        Player.Position = TimeSpan.FromMinutes(10);
        SeekModule();
        var cut = Context.Render<PodcastPage>();
        await WaitForRendererAsync();
        Assert.That(cut.Find("[data-testid=episode-progress-elapsed]").TextContent, Is.EqualTo("10:00"));

        Player.Position = TimeSpan.FromMinutes(20); // The position cache's tick, as the player raises it.
        await WaitForRendererAsync();

        Assert.That(cut.Find("[data-testid=episode-progress-elapsed]").TextContent, Is.EqualTo("20:00"), "the bar follows the player without a navigation");
    }

    [Test]
    public async Task Position_change_without_an_episode_does_not_break()
    {
        SeekModule();
        var cut = Context.Render<PodcastPage>();
        await WaitForRendererAsync();
        var renders = cut.RenderCount;

        Assert.DoesNotThrow(() => Player.Position = TimeSpan.FromMinutes(5));
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid=episode-progress]"), Is.Empty, "no episode, no bar");
            Assert.That(cut.RenderCount, Is.EqualTo(renders), "the guard skips the re-render, so a stale tick cannot spin the UI");
        });
    }

    [Test]
    public async Task Dispose_unsubscribes_position_changed()
    {
        Player.Show(Episode);
        Player.Duration = TimeSpan.FromMinutes(48);
        SeekModule();
        Context.Render<PodcastPage>();
        await WaitForRendererAsync();
        Assert.That(PositionChangedHandlers(), Has.Length.EqualTo(1), "the page is on the player's event list while alive");

        await Context.DisposeComponentsAsync();
        await WaitForRendererAsync();

        Assert.DoesNotThrow(() => Player.Position = TimeSpan.FromMinutes(5), "a disposed page is off the player's event list");

        // A render Blazor asks a disposed component for is a no-op, so the subscription itself is the only
        // observable of the leak: after dispose the page's handler must be off the player's event list.
        Assert.That(PositionChangedHandlers(), Is.Empty, "Dispose took the page's handler off the player's event list");
    }

    private Delegate[] PositionChangedHandlers() =>
        (Action?)typeof(FakeStationPlayer)
            .GetField("PositionChanged", BindingFlags.NonPublic | BindingFlags.Instance)!
            .GetValue(Player) is { } handlers
                ? handlers.GetInvocationList()
                : [];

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
