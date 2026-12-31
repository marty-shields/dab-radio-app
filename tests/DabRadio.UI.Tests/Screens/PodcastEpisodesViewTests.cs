using DabRadio.Core.Domain;
using DabRadio.UI.Screens;
using DabRadio.UI.Stories.Samples;

namespace DabRadio.UI.Tests.Screens;

public class PodcastEpisodesViewTests : ComponentTestBase
{
    private static readonly PodcastShow Show = SampleData.PodcastShows[0]; // The Daily Build.

    [Test]
    public void Loaded_Renders_a_row_per_episode_with_date_and_duration()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes));

        var rows = cut.FindAll("[data-testid^=episode-]");
        Assert.Multiple(() =>
        {
            Assert.That(rows, Has.Count.EqualTo(3));
            Assert.That(rows[0].TextContent, Does.Contain("Ep 118: Rethinking the cache"));
            Assert.That(rows[0].TextContent, Does.Contain("28 Jan 2026"));
            Assert.That(rows[0].TextContent, Does.Contain("48 min"));
            Assert.That(rows.Select(row => row.GetAttribute("data-testid")),
                Is.EqualTo(new[] { "episode-ep-118", "episode-ep-117", "episode-ep-116" }), "Feed order, newest first.");
        });
    }

    [Test]
    public void Title_is_the_show_name()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes));

        Assert.That(cut.Markup, Does.Contain("The Daily Build"));
    }

    [Test]
    public void ShowHead_Renders_the_art_stand_in_with_the_show_name_and_author()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=show-name]").TextContent, Is.EqualTo("The Daily Build"));
            Assert.That(cut.Find("[data-testid=show-author]").TextContent, Is.EqualTo("Software"));
        });
    }

    [Test]
    public void ShowHead_is_hidden_when_no_show_is_loaded()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Failed, true));

        Assert.That(cut.FindAll("[data-testid=show-name], [data-testid=show-author]"), Is.Empty);
    }

    [Test]
    public async Task Row_Tap_raises_OnPick_with_the_episode()
    {
        PodcastEpisode? picked = null;
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.OnPick, e => picked = e));

        cut.Find("[data-testid=episode-ep-117]").Click();

        Assert.That(picked, Is.EqualTo(SampleData.PodcastEpisodes[1]));
    }

    [Test]
    public void Loading_ShowsTheSpinner()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Loading, true));

        Assert.That(cut.Find("[data-testid=episodes-loading]"), Is.Not.Null);
    }

    [Test]
    public async Task Failed_ShowsLoadFailed_and_retry_raises_OnRetry()
    {
        var retried = 0;
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Failed, true)
            .Add(x => x.OnRetry, () => retried++));

        cut.Find("[data-testid=episodes-failed-retry]").Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=episodes-failed-error]").TextContent, Is.EqualTo("Couldn't load the episodes"));
            Assert.That(retried, Is.EqualTo(1));
        });
    }

    [Test]
    public void Empty_ShowsTheEmptyState()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, []));

        Assert.That(cut.Find("[data-testid=episodes-empty-message]").TextContent, Is.EqualTo("No episodes"));
    }
}
