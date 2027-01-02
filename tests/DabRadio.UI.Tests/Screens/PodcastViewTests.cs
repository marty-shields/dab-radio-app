using DabRadio.Core.Domain;
using DabRadio.Core.Services;
using DabRadio.UI.Screens;
using DabRadio.UI.Stories.Samples;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Shields.UI.Components.Feedback;

namespace DabRadio.UI.Tests.Screens;

public class PodcastViewTests : ComponentTestBase
{
    private static readonly PodcastEpisode Episode = SampleData.PodcastEpisodes[0]; // Ep 118, published 28 Jan 2026, 48:00.
    private static readonly PodcastShow Show = SampleData.PodcastShows[0]; // The Daily Build, the episode's show.

    [Test]
    public void Idle_ShowsTheEmptyState()
    {
        var cut = Context.Render<PodcastView>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=podcast-idle-message]").TextContent, Is.EqualTo("No episode selected"));
            Assert.That(cut.Find("[data-testid=podcast-idle-hint]").TextContent, Does.Contain("Search"));
        });
    }

    [Test]
    public void Playing_ShowsTheCardWithTitleShowAndDate()
    {
        var cut = Context.Render<PodcastView>(p => p
            .Add(x => x.Episode, Episode)
            .Add(x => x.State, PlayerState.Playing));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=episode-name]").TextContent, Is.EqualTo(Episode.Title));
            Assert.That(cut.Find("[data-testid=episode-details]").TextContent, Is.EqualTo("The Daily Build · 28 Jan 2026"));
            Assert.That(cut.FindAll("[data-testid=stop]"), Has.Count.EqualTo(1), "Playing shows Pause.");
        });
    }

    [Test]
    public void Art_ShowsTheShowImage_WhenTheShowHasArtwork()
    {
        var cut = Context.Render<PodcastView>(p => p
            .Add(x => x.Episode, Episode)
            .Add(x => x.ArtworkUrl, "https://static.example/daily-build.png"));

        Assert.That(cut.Find(".playing .art img").GetAttribute("src"), Is.EqualTo("https://static.example/daily-build.png"));
    }

    [Test]
    public void Art_ShowsThePodcastIcon_WhenTheShowHasNoArtwork()
    {
        var cut = Context.Render<PodcastView>(p => p
            .Add(x => x.Episode, Episode)); // No ArtworkUrl, as while the page is still resolving.

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".playing .art img"), Is.Empty);
            Assert.That(cut.Find(".playing .art svg"), Is.Not.Null, "the kit's podcast icon stands in");
        });
    }

    [Test]
    public void Episode_without_date_or_duration_omits_those_parts()
    {
        var bare = Episode with { PublishedUtc = null, Duration = null };
        var cut = Context.Render<PodcastView>(p => p
            .Add(x => x.Episode, bare)
            .Add(x => x.State, PlayerState.Stopped));

        Assert.That(cut.Find("[data-testid=episode-details]").TextContent, Is.EqualTo("The Daily Build"));
    }

    [Test]
    public void Buffering_ShowsTheSpinner()
    {
        var cut = Context.Render<PodcastView>(p => p
            .Add(x => x.Episode, Episode)
            .Add(x => x.State, PlayerState.Buffering));

        Assert.That(cut.Find("[data-testid=podcast-buffering]"), Is.Not.Null);
    }

    [Test]
    public async Task Failed_ShowsTheErrorAndRetry()
    {
        PodcastEpisode? played = null;
        var cut = Context.Render<PodcastView>(p => p
            .Add(x => x.Episode, Episode)
            .Add(x => x.State, PlayerState.Failed)
            .Add(x => x.ErrorReason, "Connection failure")
            .Add(x => x.OnPlay, e => played = e));

        cut.Find("[data-testid=podcast-retry]").Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=podcast-error-reason]").TextContent, Is.EqualTo("Connection failure"));
            Assert.That(played, Is.EqualTo(Episode));
        });
    }

    [Test]
    public async Task Star_TogglesAndShowsItsState()
    {
        var toggled = 0;
        var cut = Context.Render<PodcastView>(p => p
            .Add(x => x.Episode, Episode)
            .Add(x => x.IsFavourite, false)
            .Add(x => x.OnToggleFavourite, () => toggled++));

        Assert.That(cut.Find("[data-testid=favourite]").GetAttribute("aria-label"), Is.EqualTo("Save show"));

        cut.Find("[data-testid=favourite]").Click();

        Assert.That(toggled, Is.EqualTo(1));
    }

    [Test]
    public void Star_Filled_whenTheShowIsSaved()
    {
        var cut = Context.Render<PodcastView>(p => p
            .Add(x => x.Episode, Episode)
            .Add(x => x.IsFavourite, true));

        Assert.That(cut.Find("[data-testid=favourite]").GetAttribute("aria-label"), Is.EqualTo("Saved"));
    }

    [Test]
    public void card_has_no_mark_watched_button()
    {
        SeekModule();
        foreach (var state in new[] { PlayerState.Playing, PlayerState.Stopped, PlayerState.Buffering, PlayerState.Failed })
        {
            var cut = Context.Render<PodcastView>(p => p
                .Add(x => x.Episode, Episode)
                .Add(x => x.State, state)
                .Add(x => x.Position, TimeSpan.FromMinutes(12))
                .Add(x => x.Duration, TimeSpan.FromMinutes(48)));

            Assert.Multiple(() =>
            {
                Assert.That(cut.FindAll("[data-testid=mark-watched]"), Is.Empty, $"watched management lives on the episode list, not the card, while {state}");
                Assert.That(cut.Find("[data-testid=favourite]"), Is.Not.Null, $"the star stays the card's only corner button while {state}");
            });
        }
    }

    [Test]
    public void progress_bar_shows_elapsed_and_total()
    {
        SeekModule();
        var cut = Context.Render<PodcastView>(p => p
            .Add(x => x.Episode, Episode)
            .Add(x => x.State, PlayerState.Playing)
            .Add(x => x.Position, TimeSpan.FromMinutes(12))
            .Add(x => x.Duration, TimeSpan.FromMinutes(48))); // 48:00

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=episode-progress]"), Is.Not.Null);
            Assert.That(cut.Find("[data-testid=episode-progress-elapsed]").TextContent, Is.EqualTo("12:00"));
            Assert.That(cut.Find("[data-testid=episode-progress-total]").TextContent, Is.EqualTo("48:00"));
            Assert.That(cut.Find("[data-testid=episode-progress-track]").GetAttribute("aria-label"), Is.EqualTo("Episode position"));
        });
    }

    [Test]
    public void progress_bar_hidden_without_duration()
    {
        var cut = Context.Render<PodcastView>(p => p
            .Add(x => x.Episode, Episode)
            .Add(x => x.State, PlayerState.Playing)
            .Add(x => x.Position, TimeSpan.FromMinutes(12)));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid=episode-progress]"), Is.Empty, "an unknown duration hides the bar");
            Assert.That(cut.FindAll("[data-testid=episode-progress-elapsed], [data-testid=episode-progress-total]"), Is.Empty);
        });
    }

    [Test]
    public void progress_bar_hidden_while_buffering_or_failed()
    {
        SeekModule();
        var buffering = Context.Render<PodcastView>(p => p
            .Add(x => x.Episode, Episode)
            .Add(x => x.State, PlayerState.Buffering)
            .Add(x => x.Position, TimeSpan.FromMinutes(12))
            .Add(x => x.Duration, TimeSpan.FromMinutes(48)));
        var failed = Context.Render<PodcastView>(p => p
            .Add(x => x.Episode, Episode)
            .Add(x => x.State, PlayerState.Failed)
            .Add(x => x.ErrorReason, "Connection failure")
            .Add(x => x.Position, TimeSpan.FromMinutes(12))
            .Add(x => x.Duration, TimeSpan.FromMinutes(48)));

        Assert.Multiple(() =>
        {
            Assert.That(buffering.FindAll("[data-testid=episode-progress]"), Is.Empty, "buffering replaces the transport");
            Assert.That(failed.FindAll("[data-testid=episode-progress]"), Is.Empty, "failed replaces the transport");
        });
    }

    [Test]
    public void progress_bar_shows_while_paused()
    {
        SeekModule();
        var cut = Context.Render<PodcastView>(p => p
            .Add(x => x.Episode, Episode)
            .Add(x => x.State, PlayerState.Stopped)
            .Add(x => x.Position, TimeSpan.FromMinutes(12))
            .Add(x => x.Duration, TimeSpan.FromMinutes(48)));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=episode-progress]"), Is.Not.Null, "a paused episode keeps its frozen bar");
            Assert.That(cut.Find("[data-testid=episode-progress-elapsed]").TextContent, Is.EqualTo("12:00"));
        });
    }

    [Test]
    public void seek_raises_on_seek_with_position()
    {
        var seeked = new List<TimeSpan>();
        SeekModule(withBox: true);
        var cut = Context.Render<PodcastView>(p => p
            .Add(x => x.Episode, Episode)
            .Add(x => x.State, PlayerState.Playing)
            .Add(x => x.Position, TimeSpan.Zero)
            .Add(x => x.Duration, TimeSpan.FromMinutes(48))
            .Add(x => x.OnSeek, position => seeked.Add(position)));

        // The track spans 200px at x=0: a tap at x=50 is the quarter of a 48-minute episode.
        cut.Find("[data-testid=episode-progress-track]").TriggerEvent("onpointerdown", new PointerEventArgs { ClientX = 50, PointerId = 1 });
        cut.Find("[data-testid=episode-progress-track]").TriggerEvent("onpointerup", new PointerEventArgs { ClientX = 50, PointerId = 1 });

        Assert.That(seeked, Is.EqualTo(new[] { TimeSpan.FromMinutes(12) }));
    }

    [Test]
    public async Task Snackbar_shows_service_message()
    {
        var snackbar = Context.Services.GetRequiredService<SnackbarService>();
        var cut = Context.Render<PodcastView>(p => p.Add(x => x.Episode, Episode));

        snackbar.Show("Ep 118 is past its end — marked watched");
        await WaitForRendererAsync();

        Assert.That(cut.Find("[data-testid=snackbar-message]").TextContent,
            Is.EqualTo("Ep 118 is past its end — marked watched"), "the toast rides inside the screen, above the nav");
    }

    [Test]
    public void Favourites_hidden_when_empty()
    {
        var cut = Context.Render<PodcastView>(p => p
            .Add(x => x.Episode, Episode)
            .Add(x => x.Favourites, []));

        Assert.That(cut.FindAll(".section"), Is.Empty);
    }

    [Test]
    public async Task FavouritesRow_TapRaisesOnOpenShow()
    {
        PodcastShow? opened = null;
        var cut = Context.Render<PodcastView>(p => p
            .Add(x => x.Episode, Episode)
            .Add(x => x.Favourites, SampleData.PodcastShows)
            .Add(x => x.OnOpenShow, s => opened = s));

        cut.Find("[data-testid=podcast-show-unscripted]").Click();

        Assert.That(opened, Is.EqualTo(SampleData.PodcastShows[2]));
    }
}
