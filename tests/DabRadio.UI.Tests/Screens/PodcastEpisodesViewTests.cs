using AngleSharp.Dom;
using DabRadio.Core.Data;
using DabRadio.Core.Domain;
using DabRadio.UI.Screens;
using DabRadio.UI.Stories.Samples;
using Shields.UI.Components.Actions;
using Shields.UI.Components.Feedback;
using Shields.UI.Components.Lists;

namespace DabRadio.UI.Tests.Screens;

public class PodcastEpisodesViewTests : ComponentTestBase
{
    private static readonly PodcastShow Show = SampleData.PodcastShows[0]; // The Daily Build.

    [Test]
    public void Loaded_Renders_a_row_per_episode_with_title_and_date()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes));

        var rows = cut.FindAll("[data-testid^=episode-]");
        Assert.Multiple(() =>
        {
            Assert.That(rows, Has.Count.EqualTo(3));
            Assert.That(rows[0].TextContent, Does.Contain("Ep 118: Rethinking the cache"));
            Assert.That(rows[0].TextContent, Does.Contain("28 Jan 2026 · 48 min"), "the detail combines the published date and the duration");
            Assert.That(cut.FindAll(".aside"), Is.Empty);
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
    public void Art_ShowsTheShowImage_WhenTheShowHasArtwork()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes));

        Assert.That(cut.Find(".show-head .art img").GetAttribute("src"), Is.EqualTo(Show.ArtworkUrl));
    }

    [Test]
    public void Art_ShowsThePodcastIcon_WhenTheShowHasNoArtwork()
    {
        var show = SampleData.PodcastShows[1]; // Hacking Software, the sample without artwork.
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".show-head .art img"), Is.Empty);
            Assert.That(cut.Find(".show-head .art svg"), Is.Not.Null, "the kit's podcast icon stands in");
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
    public void The_screen_hosts_the_snackbar_so_its_messages_show_here()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindComponents<Snackbar>(), Has.Count.EqualTo(1), "the page's snackbars need a host on this screen");
            Assert.That(cut.FindAll("[data-testid=snackbar]"), Is.Empty, "no message is showing yet");
        });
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
    public void Row_shows_minutes_left_for_in_progress()
    {
        var progress = new[] { new EpisodeProgressRecord { Id = "ep-118", PositionSeconds = 2160, DurationSeconds = 2880 } };
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.Progress, progress));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=episode-ep-118]").TextContent, Does.Contain("12 min left"), "48 minus 36 minutes");
            Assert.That(cut.FindAll("[data-testid=episode-ep-118] .trailing"), Is.Empty, "an in-progress row shows no end mark");
        });
    }

    [Test]
    public void Row_minutes_left_floors_and_clamps_to_one()
    {
        var progress = new[]
        {
            new EpisodeProgressRecord { Id = "ep-118", PositionSeconds = 2879, DurationSeconds = 2880 }, // One second left.
            new EpisodeProgressRecord { Id = "ep-117", PositionSeconds = 2790, DurationSeconds = 2880 }, // Ninety seconds left.
        };
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.Progress, progress));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=episode-ep-118]").TextContent, Does.Contain("1 min left"), "a fraction of a minute clamps to 1, not 0");
            Assert.That(cut.Find("[data-testid=episode-ep-117]").TextContent, Does.Contain("1 min left"), "90 seconds floors to 1, it does not round to 2");
        });
    }

    [Test]
    public void Watched_row_shows_a_success_check_mark()
    {
        var progress = new[] { new EpisodeProgressRecord { Id = "ep-117", Watched = true } };
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.Progress, progress));
        var check = Context.Render<Icon>(p => p
            .Add(x => x.Name, IconName.Check)
            .Add(x => x.Tone, IconTone.Success));

        Assert.Multiple(() =>
        {
            var trailing = cut.Find("[data-testid=episode-ep-117] .trailing");
            Assert.That(trailing.QuerySelector("svg")!.GetAttribute("class"), Does.Contain("success"), "the check takes the success tone");
            Assert.That(trailing.QuerySelector("svg path")!.GetAttribute("d"),
                Is.EqualTo(check.Find("svg path").GetAttribute("d")), "the kit's check glyph, IconName.Check");
            Assert.That(cut.Find("[data-testid=episode-ep-117]").TextContent, Does.Not.Contain("Watched"), "the old badge is gone");
            Assert.That(cut.Find("[data-testid=episode-ep-117]").TextContent, Does.Not.Contain("min left"), "a watched row keeps no position aside");
        });
    }

    [Test]
    public void Untouched_row_keeps_no_resume_aside()
    {
        var progress = new[] { new EpisodeProgressRecord { Id = "ep-118", PositionSeconds = 2160, DurationSeconds = 2880 } };
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.Progress, progress));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=episode-ep-116]").TextContent, Does.Contain("14 Jan 2026 · 45 min"), "the detail carries the published date and duration");
            Assert.That(cut.FindAll("[data-testid=episode-ep-116] .aside"), Is.Empty, "a row with no saved position keeps no resume aside");
        });
    }

    [Test]
    public void Detail_shows_only_the_date_when_the_duration_is_missing()
    {
        var episode = SampleData.PodcastEpisodes[0] with { Duration = null };
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, [episode]));

        Assert.That(cut.Find("[data-testid=episode-ep-118]").TextContent, Does.Contain("28 Jan 2026"), "the date still shows");
        Assert.That(cut.Find("[data-testid=episode-ep-118]").TextContent, Does.Not.Contain("·"), "no middot without the duration");
    }

    [Test]
    public void Detail_shows_only_the_duration_when_the_date_is_missing()
    {
        var episode = SampleData.PodcastEpisodes[0] with { PublishedUtc = null };
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, [episode]));

        Assert.That(cut.Find("[data-testid=episode-ep-118]").TextContent, Does.Contain("48 min"), "the duration still shows");
        Assert.That(cut.Find("[data-testid=episode-ep-118]").TextContent, Does.Not.Contain("·"), "no middot without the date");
    }

    [Test]
    public void Downloaded_row_shows_the_download_mark()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.Downloads, [DownloadRecord("ep-117")]));
        var download = Context.Render<Icon>(p => p.Add(x => x.Name, IconName.Download));

        Assert.Multiple(() =>
        {
            var trailing = cut.Find("[data-testid=episode-ep-117] .trailing");
            Assert.That(trailing.QuerySelector("svg path")!.GetAttribute("d"),
                Is.EqualTo(download.Find("svg path").GetAttribute("d")), "the kit's download glyph, IconName.Download");
            Assert.That(trailing.QuerySelector("svg")!.GetAttribute("class"), Does.Not.Contain("success"), "the mark keeps the text colour");
        });
    }

    [Test]
    public void Downloading_row_shows_its_percent_instead_of_the_date()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.DownloadingId, "ep-118")
            .Add(x => x.Percent, 42));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=episode-ep-118] .detail").TextContent, Is.EqualTo("Downloading · 42%"));
            Assert.That(cut.Find("[data-testid=episode-ep-118]").TextContent, Does.Not.Contain("28 Jan 2026"));
            Assert.That(cut.FindAll("[data-testid=episode-ep-118] .trailing"), Is.Empty, "no end mark while a download runs");
        });
    }

    [Test]
    public void Downloading_row_without_a_percent_shows_no_number()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.DownloadingId, "ep-118"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=episode-ep-118] .detail").TextContent, Is.EqualTo("Downloading"));
            Assert.That(cut.Find("[data-testid=episode-ep-118]").TextContent, Does.Not.Contain("%"));
        });
    }

    [Test]
    public void Queued_row_shows_queued_instead_of_the_date()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.QueuedIds, new[] { "ep-116" }));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=episode-ep-116] .detail").TextContent, Is.EqualTo("Queued"));
            Assert.That(cut.Find("[data-testid=episode-ep-116]").TextContent, Does.Not.Contain("21 Jan 2026"));
            Assert.That(cut.FindAll("[data-testid=episode-ep-116] .trailing"), Is.Empty, "no end mark while a download waits");
        });
    }

    [Test]
    public void fresh_row_offers_download_and_mark_watched()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes));

        var chips = SwipeChips.Chips(cut, "episode-ep-118");
        Assert.Multiple(() =>
        {
            Assert.That(chips.Select(chip => chip.QuerySelector(".label")!.TextContent),
                Is.EqualTo(new[] { "Download", "Mark watched" }), "a fresh row swipes to download or to mark watched");
            Assert.That(chips[0].QuerySelector(".chip")!.GetAttribute("class"), Does.Contain("primary"), "the primary chip invites the download");
            Assert.That(chips[1].QuerySelector(".chip")!.GetAttribute("class"), Does.Contain("primary"), "marking watched invites too");
        });
    }

    [Test]
    public void in_progress_row_offers_download_and_mark_watched()
    {
        var progress = new[] { new EpisodeProgressRecord { Id = "ep-118", PositionSeconds = 2160, DurationSeconds = 2880 } };
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.Progress, progress));

        Assert.Multiple(() =>
        {
            Assert.That(SwipeChips.Chips(cut, "episode-ep-118").Select(chip => chip.QuerySelector(".label")!.TextContent),
                Is.EqualTo(new[] { "Download", "Mark watched" }), "an in-progress row keeps the fresh row's chips");
            Assert.That(cut.Find("[data-testid=episode-ep-118]").TextContent, Does.Contain("12 min left"), "and its place aside");
        });
    }

    [Test]
    public void downloaded_row_offers_remove_and_mark_watched()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.Downloads, [DownloadRecord("ep-117")]));

        var chips = SwipeChips.Chips(cut, "episode-ep-117");
        Assert.Multiple(() =>
        {
            Assert.That(chips.Select(chip => chip.QuerySelector(".label")!.TextContent),
                Is.EqualTo(new[] { "Remove", "Mark watched" }));
            Assert.That(chips[0].QuerySelector(".chip")!.GetAttribute("class"), Does.Contain("danger"), "removing a download is destructive");
            Assert.That(cut.Find("[data-testid=episode-ep-117] .trailing"), Is.Not.Null, "the ⬇ mark stays");
        });
    }

    [Test]
    public void watched_row_offers_download_and_unmark()
    {
        var progress = new[] { new EpisodeProgressRecord { Id = "ep-117", Watched = true } };
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.Progress, progress));

        var chips = SwipeChips.Chips(cut, "episode-ep-117");
        Assert.Multiple(() =>
        {
            Assert.That(chips.Select(chip => chip.QuerySelector(".label")!.TextContent),
                Is.EqualTo(new[] { "Download", "Unwatch" }), "a watched row swipes back to download and to unwatch");
            Assert.That(chips[1].QuerySelector(".chip")!.GetAttribute("class"), Does.Contain("secondary"), "unwatching is not destructive");
            Assert.That(cut.Find("[data-testid=episode-ep-117]").TextContent, Does.Not.Contain("min left"), "watched and in-progress never share a row");
        });
    }

    [Test]
    public void downloading_and_queued_rows_offer_cancel_only()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.DownloadingId, "ep-118")
            .Add(x => x.Percent, 42)
            .Add(x => x.QueuedIds, new[] { "ep-117" }));

        Assert.Multiple(() =>
        {
            foreach (var testId in new[] { "episode-ep-118", "episode-ep-117" })
            {
                var chips = SwipeChips.Chips(cut, testId);
                Assert.That(chips.Select(chip => chip.QuerySelector(".label")!.TextContent),
                    Is.EqualTo(new[] { "Cancel" }), "a download in flight or waiting swipes to Cancel alone");
                Assert.That(chips[0].QuerySelector(".chip")!.GetAttribute("class"), Does.Contain("secondary"), "cancelling is not destructive");
            }
        });
    }

    [Test]
    public void mark_watched_chip_raises_with_episode()
    {
        PodcastEpisode? marked = null;
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.OnMarkWatched, e => marked = e));

        SwipeChips.Chip(cut, "episode-ep-118", "Mark watched").Click();

        Assert.That(marked, Is.EqualTo(SampleData.PodcastEpisodes[0]));
    }

    [Test]
    public void unmark_chip_raises_with_episode()
    {
        PodcastEpisode? unmarked = null;
        var progress = new[] { new EpisodeProgressRecord { Id = "ep-117", Watched = true } };
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.Progress, progress)
            .Add(x => x.OnUnmarkWatched, e => unmarked = e));

        SwipeChips.Chip(cut, "episode-ep-117", "Unwatch").Click();

        Assert.That(unmarked, Is.EqualTo(SampleData.PodcastEpisodes[1]));
    }

    [Test]
    public void tick_shown_when_episodes_listed()
    {
        var marked = 0;
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.OnMarkAllWatched, () => marked++));

        Assert.That(cut.Find("[data-testid=mark-all-watched]").GetAttribute("aria-label"), Is.EqualTo("Mark all watched"));

        cut.Find("[data-testid=mark-all-watched]").Click();

        Assert.That(marked, Is.EqualTo(1));
    }

    [Test]
    public void top_bar_shows_the_tick_then_the_star_flush_right()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes));

        var buttons = cut.FindAll("[data-testid=mark-all-watched], [data-testid=favourite]");
        Assert.Multiple(() =>
        {
            Assert.That(buttons.Select(b => b.GetAttribute("data-testid")),
                Is.EqualTo(new[] { "mark-all-watched", "favourite" }), "the tick leads the top bar's actions, the star follows, flush right");
        });
    }

    [Test]
    public async Task star_shows_save_show_and_toggles()
    {
        var toggled = 0;
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.OnToggleFavourite, () => toggled++));
        var star = Context.Render<Icon>(p => p.Add(x => x.Name, IconName.Star));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=favourite]").GetAttribute("aria-label"), Is.EqualTo("Save show"));
            Assert.That(cut.Find("[data-testid=favourite] svg path").GetAttribute("d"),
                Is.EqualTo(star.Find("svg path").GetAttribute("d")), "the kit's star glyph, IconName.Star");
        });

        await cut.Find("[data-testid=favourite]").ClickAsync();

        Assert.That(toggled, Is.EqualTo(1));
    }

    [Test]
    public void star_filled_when_the_show_is_saved()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.IsFavourite, true));
        var starFilled = Context.Render<Icon>(p => p.Add(x => x.Name, IconName.StarFilled));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=favourite]").GetAttribute("aria-label"), Is.EqualTo("Saved"));
            Assert.That(cut.Find("[data-testid=favourite] svg path").GetAttribute("d"),
                Is.EqualTo(starFilled.Find("svg path").GetAttribute("d")), "the kit's filled star glyph, IconName.StarFilled");
        });
    }

    [Test]
    public void star_hidden_while_loading_failed_or_empty()
    {
        var loading = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Loading, true));
        var failed = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Failed, true));
        var empty = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, []));

        Assert.Multiple(() =>
        {
            Assert.That(loading.FindAll("[data-testid=favourite]"), Is.Empty, "no list, no star");
            Assert.That(failed.FindAll("[data-testid=favourite]"), Is.Empty);
            Assert.That(empty.FindAll("[data-testid=favourite]"), Is.Empty);
        });
    }

    [Test]
    public void tick_hidden_while_loading_failed_or_empty()
    {
        var loading = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Loading, true));
        var failed = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Failed, true));
        var empty = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, []));

        Assert.Multiple(() =>
        {
            Assert.That(loading.FindAll("[data-testid=mark-all-watched]"), Is.Empty, "no list, no tick");
            Assert.That(failed.FindAll("[data-testid=mark-all-watched]"), Is.Empty);
            Assert.That(empty.FindAll("[data-testid=mark-all-watched]"), Is.Empty);
        });
    }

    [Test]
    public void large_list_renders_first_fifty_with_show_more()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastChunkedEpisodes));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid^=episode-]"), Has.Count.EqualTo(50), "the first fifty render, not all fifty-five");
            Assert.That(cut.Find("[data-testid=episode-ep-255]").TextContent, Does.Contain("Ep 255"), "the newest episode leads");
            Assert.That(cut.Find("[data-testid=episodes-show-more]").TextContent, Does.Contain("Show more (5 left)"));
        });

        var small = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes));

        Assert.That(small.FindAll("[data-testid=episodes-show-more]"), Is.Empty, "a list that fits shows every row, no button");
    }

    [Test]
    public void show_more_appends_next_fifty_until_all_shown()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, Episodes(120)));

        cut.Find("[data-testid=episodes-show-more]").Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid^=episode-]"), Has.Count.EqualTo(100), "the tap appends the next fifty");
            Assert.That(cut.Find("[data-testid=episodes-show-more]").TextContent, Does.Contain("Show more (20 left)"), "and the count drops with them");
        });

        cut.Find("[data-testid=episodes-show-more]").Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid^=episode-]"), Has.Count.EqualTo(120), "the last tap shows the rest");
            Assert.That(cut.FindAll("[data-testid=episodes-show-more]"), Is.Empty, "and the button goes when nothing is left");
        });
    }

    [Test]
    public void reload_resets_chunk_to_fifty()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, Episodes(120)));

        cut.Find("[data-testid=episodes-show-more]").Click();
        Assert.That(cut.FindAll("[data-testid^=episode-]"), Has.Count.EqualTo(100), "tapped once, a hundred rows show");

        cut.Render(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, Episodes(60)));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid^=episode-]"), Has.Count.EqualTo(50), "a replaced list starts over at fifty");
            Assert.That(cut.Find("[data-testid=episodes-show-more]").TextContent, Does.Contain("Show more (10 left)"));
        });
    }

    [Test]
    public void lookups_are_not_rebuilt_when_an_unrelated_parameter_changes()
    {
        // The progress list is enumerated only when its dictionary rebuilds; a re-render that keeps the
        // same instance and changes an unrelated parameter must keep the memoized lookup.
        var progress = new CountingList<EpisodeProgressRecord>
        {
            new EpisodeProgressRecord { Id = "ep-118", PositionSeconds = 2160, DurationSeconds = 2880 },
        };
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.Progress, progress));

        Assert.That(progress.Enumerations, Is.EqualTo(1), "the first render builds the lookup");

        cut.Render(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.Progress, progress)
            .Add(x => x.IsFavourite, true));

        Assert.That(progress.Enumerations, Is.EqualTo(1), "an untouched progress list keeps the memoized lookup");
    }

    [Test]
    public void row_states_resolve_with_three_thousand_episodes()
    {
        var episodes = Episodes(3000);
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, episodes)
            .Add(x => x.Progress,
            [
                new EpisodeProgressRecord { Id = "ep-9000", Watched = true },
                new EpisodeProgressRecord { Id = "ep-8999", PositionSeconds = 2160, DurationSeconds = 2880 },
            ])
            .Add(x => x.Downloads, [DownloadRecord(episodes[2])])
            .Add(x => x.QueuedIds, new[] { "ep-8997" })
            .Add(x => x.DownloadingId, "ep-8996")
            .Add(x => x.Percent, 42));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid^=episode-]"), Has.Count.EqualTo(50), "still fifty rows, however long the feed");
            var watched = cut.Find("[data-testid=episode-ep-9000] .trailing");
            Assert.That(watched.QuerySelector("svg")!.GetAttribute("class"), Does.Contain("success"), "row 0: the watched ✓");
            Assert.That(cut.Find("[data-testid=episode-ep-8999]").TextContent, Does.Contain("12 min left"), "row 1: in progress");
            var downloaded = cut.Find("[data-testid=episode-ep-8998] .trailing");
            Assert.That(downloaded.QuerySelector("svg")!.GetAttribute("class"), Does.Not.Contain("success"), "row 2: the downloaded ⬇");
            Assert.That(cut.Find("[data-testid=episode-ep-8997] .detail").TextContent, Is.EqualTo("Queued"), "row 3: waiting its turn");
            Assert.That(cut.Find("[data-testid=episode-ep-8996] .detail").TextContent, Is.EqualTo("Downloading · 42%"), "row 4: in flight");
            Assert.That(cut.FindAll("[data-testid=episode-ep-8995] .trailing"), Is.Empty, "row 5: fresh, no mark");
            Assert.That(cut.Find("[data-testid=episode-ep-8995]").TextContent, Does.Not.Contain("min left"), "and no aside");
        });
    }

    [Test]
    public void Download_chip_raises_OnDownload_with_the_episode()
    {
        PodcastEpisode? downloaded = null;
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.OnDownload, e => downloaded = e));

        SwipeChips.Chip(cut, "episode-ep-118").Click();

        Assert.That(downloaded, Is.EqualTo(SampleData.PodcastEpisodes[0]));
    }

    [Test]
    public void Cancel_chip_raises_OnCancel_with_the_episode_id()
    {
        string? cancelled = null;
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.DownloadingId, "ep-118")
            .Add(x => x.OnCancel, id => cancelled = id));

        SwipeChips.Chip(cut, "episode-ep-118").Click();

        Assert.That(cancelled, Is.EqualTo("ep-118"));
    }

    [Test]
    public void Remove_chip_raises_OnRemove_with_the_episode_id()
    {
        string? removed = null;
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.Downloads, [DownloadRecord("ep-117")])
            .Add(x => x.OnRemove, id => removed = id));

        SwipeChips.Chip(cut, "episode-ep-117").Click();

        Assert.That(removed, Is.EqualTo("ep-117"));
    }

    [Test]
    public async Task Tap_on_an_open_row_closes_it_without_raising_OnPick()
    {
        PodcastEpisode? picked = null;
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.OnPick, e => picked = e));

        var row = cut.FindComponents<ListRow>().First(r => r.Instance.TestId == "episode-ep-117");
        await cut.InvokeAsync(() => row.Instance.SetOpenAsync(true));

        cut.Find("[data-testid=episode-ep-117]").Click();

        Assert.Multiple(() =>
        {
            Assert.That(picked, Is.Null, "a tap on the open row body closes it; it does not play");
            Assert.That(Host(cut, "episode-ep-117").GetAttribute("class"), Does.Not.Contain("open"));
        });
    }

    /// <summary>A download record for an episode, as if its download had completed.</summary>
    private static EpisodeDownloadRecord DownloadRecord(string episodeId) =>
        DownloadRecord(SampleData.PodcastEpisodes.Single(e => e.Id == episodeId));

    /// <summary>A download record for an episode, as if its download had completed.</summary>
    private static EpisodeDownloadRecord DownloadRecord(PodcastEpisode episode) => new()
    {
        Id = episode.Id,
        Title = episode.Title,
        FilePath = $"/downloads/{episode.Id}.mp3",
        SizeBytes = 1024,
        CompletedUtc = DateTimeOffset.UtcNow,
    };

    /// <summary>A generated episode list of <paramref name="count"/> episodes, newest first, for the scale
    /// tests; its ids stay clear of the sample feed's.</summary>
    private static IReadOnlyList<PodcastEpisode> Episodes(int count) =>
    [
        ..Enumerable.Range(0, count).Select(i => new PodcastEpisode(
            $"ep-{9000 - i}",
            "show-scale",
            "Scale Show",
            $"Ep {9000 - i}",
            new DateTimeOffset(2026, 12, 12, 9, 0, 0, TimeSpan.Zero).AddDays(-i),
            "48:00",
            $"https://media.example/ep-{9000 - i}.mp3")),
    ];

    /// <summary>The row's swipe host, the element that carries the chip strip next to the row.</summary>
    private static IElement Host(IRenderedComponent<PodcastEpisodesView> cut, string testId) =>
        cut.FindAll("[data-listrow]").Single(h => h.QuerySelector($"[data-testid={testId}]") is not null);

    /// <summary>A read-only list that counts how many times it was enumerated, so a memoization test can tell a
    /// rebuilt lookup from a kept one.</summary>
    private sealed class CountingList<T> : IReadOnlyList<T>
    {
        private readonly List<T> items = [];

        public int Enumerations { get; private set; }

        public int Count => items.Count;

        public T this[int index] => items[index];

        public void Add(T item) => items.Add(item);

        public IEnumerator<T> GetEnumerator()
        {
            Enumerations++;
            return items.GetEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [Test]
    public void Loading_ShowsTheSpinner()
    {
        var cut = Context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, Show)
            .Add(x => x.Episodes, SampleData.PodcastEpisodes)
            .Add(x => x.Loading, true));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=episodes-loading]"), Is.Not.Null);
            Assert.That(cut.FindAll("[data-testid^=episode-]"), Is.Empty, "Loading replaces the list with the spinner.");
        });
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
