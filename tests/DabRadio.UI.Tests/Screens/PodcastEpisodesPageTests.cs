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
/// resuming at its saved place or, past its end, marking it watched with a toast — and returns to the Podcasts tab. The rows'
/// swipe chips download, cancel or remove the episode's download, with the too-large, failed, removed (Undo) and evicted
/// snackbars; a downloader state tick re-renders the rows, while a completion, an eviction, a remove or an undo re-reads
/// the records the ⬇ marks read.</summary>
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
    public async Task Pick_replaces_a_playing_station_and_resumes_at_its_saved_position()
    {
        await SavedPodcasts.SaveAsync(Show);
        var episode = SampleData.PodcastEpisodes[1]; // Ep 117, 52:00.
        Progress.Seed(episode, 1200, 3120); // 20 of 52 minutes in.
        Player.Play(SampleData.Stations[0]); // The radio holds the player.
        var cut = RenderShow();
        await WaitForRendererAsync();

        cut.Find("[data-testid=episode-ep-117]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Player.Current, Is.Null, "playing the episode replaces the tuned station");
            Assert.That(Player.CurrentEpisode, Is.EqualTo(episode));
            Assert.That(Player.State, Is.EqualTo(PlayerState.Playing));
            Assert.That(Player.Position, Is.EqualTo(TimeSpan.FromSeconds(1200)), "playback resumes where the row left off");
        });
    }

    [Test]
    public async Task Pick_resumes_an_episode_that_gained_a_position_while_playing()
    {
        await SavedPodcasts.SaveAsync(Show);
        var episode = SampleData.PodcastEpisodes[1]; // Ep 117.
        Player.Play(episode); // Plays from 0 with no row yet, the cold card's play.
        Progress.Seed(episode, 1200, 3120); // The tracker's save while it played.
        var cut = RenderShow();
        await WaitForRendererAsync();

        cut.Find("[data-testid=episode-ep-117]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Player.CurrentEpisode, Is.EqualTo(episode));
            Assert.That(Player.Position, Is.EqualTo(TimeSpan.FromSeconds(1200)), "picking the same episode again resumes where playback left off — it must not restart at 0");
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
            Assert.That(Downloader.Deleted, Is.EqualTo(new[] { episode.Id }), "watching frees the episode's download at once");
            Assert.That(snackbar.Current!.Text, Is.EqualTo($"{episode.Title} is past its end — marked watched"));
            Assert.That(Player.CurrentEpisode, Is.EqualTo(episode));
            Assert.That(Player.Position, Is.EqualTo(TimeSpan.Zero), "it plays from the start");
            Assert.That(nav.Uri, Does.EndWith("/podcasts"));
        });
    }

    [Test]
    public async Task Download_chip_starts_the_download()
    {
        await SavedPodcasts.SaveAsync(Show);
        var cut = RenderShow();
        await WaitForRendererAsync();

        SwipeChips.Chip(cut, "episode-ep-118").Click();
        await WaitForRendererAsync();

        Assert.That(Downloader.Downloaded, Is.EqualTo(new[] { SampleData.PodcastEpisodes[0] }));
    }

    [Test]
    public async Task Download_too_large_shows_the_snackbar_and_logs()
    {
        await SavedPodcasts.SaveAsync(Show);
        Downloader.DownloadResult = new ReadResult<EpisodeDownloadResult>(EpisodeDownloadResult.TooLarge);
        var snackbar = Context.Services.GetRequiredService<SnackbarService>();
        var cut = RenderShow();
        await WaitForRendererAsync();

        SwipeChips.Chip(cut, "episode-ep-116").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(snackbar.Current!.Text, Is.EqualTo("Episode too large to download"));
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Does.Contain(UiEvent.PodcastEpisodeTooLarge));
        });
    }

    [Test]
    public async Task Download_failure_shows_the_snackbar_and_logs_the_reason()
    {
        await SavedPodcasts.SaveAsync(Show);
        Downloader.DownloadResult = new ReadResult<EpisodeDownloadResult>(new ReadFailed("disk full"));
        var snackbar = Context.Services.GetRequiredService<SnackbarService>();
        var cut = RenderShow();
        await WaitForRendererAsync();

        SwipeChips.Chip(cut, "episode-ep-116").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(snackbar.Current!.Text, Is.EqualTo("Download failed"));
            var failure = LoggedEvents.Of(logger).Single(e => e.Id == UiEvent.PodcastDownloadFailed);
            Assert.That(failure.Message, Does.Contain("disk full"), "the log carries the downloader's reason");
        });
    }

    [Test]
    public async Task Remove_shows_undo_snackbar_and_undo_bring_the_download_back()
    {
        await SavedPodcasts.SaveAsync(Show);
        var episode = SampleData.PodcastEpisodes[1]; // Ep 117.
        DownloadStore.Seed(episode);
        var snackbar = Context.Services.GetRequiredService<SnackbarService>();
        var cut = RenderShow();
        await WaitForRendererAsync();

        SwipeChips.Chip(cut, "episode-ep-117").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Downloader.Removed, Is.EqualTo(new[] { episode.Id }));
            Assert.That(snackbar.Current!.Text, Is.EqualTo("Download removed"));
            Assert.That(snackbar.Current.ActionLabel, Is.EqualTo("Undo"));
            Assert.That(cut.FindAll("[data-testid=episode-ep-117] .trailing"), Is.Empty, "the ⬇ goes at once");
        });

        await snackbar.InvokeActionAsync(snackbar.Current!);
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Downloader.Undone, Is.EqualTo(new[] { episode.Id }));
            Assert.That(snackbar.Current, Is.Null, "running the action dismisses the snackbar");
            Assert.That(cut.Find("[data-testid=episode-ep-117] .trailing"), Is.Not.Null, "Undo brings the ⬇ back");
        });
    }

    [Test]
    public async Task Progress_tick_rerenders_without_re_reading_the_store()
    {
        await SavedPodcasts.SaveAsync(Show);
        var cut = RenderShow();
        await WaitForRendererAsync();
        var reads = DownloadStore.AllReads;

        Downloader.ActiveId = SampleData.PodcastEpisodes[0].Id; // Ep 118.
        Downloader.Percent = 42;
        Downloader.RaiseStateChanged();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=episode-ep-118] .detail").TextContent, Is.EqualTo("Downloading · 42%"), "the percent reaches the row through the re-render");
            Assert.That(DownloadStore.AllReads, Is.EqualTo(reads), "a tick re-renders; it does not re-read the records");
        });
    }

    [Test]
    public async Task Completed_download_re_reads_the_store_so_the_mark_follows()
    {
        await SavedPodcasts.SaveAsync(Show);
        var cut = RenderShow();
        await WaitForRendererAsync();

        SwipeChips.Chip(cut, "episode-ep-118").Click();
        await WaitForRendererAsync();

        Assert.That(cut.Find("[data-testid=episode-ep-118] .trailing"), Is.Not.Null, "the completed download's record re-reads, so the ⬇ follows without a navigation");
    }

    [Test]
    public async Task Eviction_shows_the_snackbar_and_logs()
    {
        await SavedPodcasts.SaveAsync(Show);
        var episode = SampleData.PodcastEpisodes[2]; // Ep 116.
        var record = DownloadStore.Seed(episode);
        var snackbar = Context.Services.GetRequiredService<SnackbarService>();
        var cut = RenderShow();
        await WaitForRendererAsync();

        Downloader.RaiseEvicted(record);
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(snackbar.Current!.Text, Is.EqualTo($"Freed space — removed {episode.Title}"));
            var evicted = LoggedEvents.Of(logger).Single(e => e.Id == UiEvent.PodcastDownloadEvicted);
            Assert.That(evicted.Message, Does.Contain(episode.Title), "the log names what went");
        });
    }

    [Test]
    public async Task bulk_tick_marks_all_unwatched_episodes()
    {
        await SavedPodcasts.SaveAsync(Show);
        var cut = RenderShow();
        await WaitForRendererAsync();

        cut.Find("[data-testid=mark-all-watched]").Click();
        await WaitForRendererAsync();

        Assert.That(Progress.MarkedWatched,
            Is.EqualTo(new[] { "ep-118", "ep-117", "ep-116" }), "every episode of the show, newest first");
    }

    [Test]
    public async Task bulk_tick_leaves_watched_episodes_untouched()
    {
        await SavedPodcasts.SaveAsync(Show);
        Progress.Seed(SampleData.PodcastEpisodes[1], 0, 0, watched: true); // Ep 117 already watched.
        DownloadStore.Seed(SampleData.PodcastEpisodes[1]); // Even a watched row's download is left alone.
        var cut = RenderShow();
        await WaitForRendererAsync();

        cut.Find("[data-testid=mark-all-watched]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Progress.MarkedWatched, Is.EqualTo(new[] { "ep-118", "ep-116" }), "the watched row is not rewritten");
            Assert.That(Downloader.Deleted, Is.Empty, "and its download stays");
        });
    }

    [Test]
    public async Task bulk_tick_deletes_newly_watched_downloads()
    {
        await SavedPodcasts.SaveAsync(Show);
        DownloadStore.Seed(SampleData.PodcastEpisodes[0]); // Ep 118 downloaded, unwatched.
        var cut = RenderShow();
        await WaitForRendererAsync();

        cut.Find("[data-testid=mark-all-watched]").Click();
        await WaitForRendererAsync();

        Assert.That(Downloader.Deleted, Is.EqualTo(new[] { "ep-118" }), "watched and downloaded never coexist");
    }

    [Test]
    public async Task bulk_tick_marks_episodes_without_downloads()
    {
        await SavedPodcasts.SaveAsync(Show);
        var cut = RenderShow();
        await WaitForRendererAsync();

        cut.Find("[data-testid=mark-all-watched]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Progress.MarkedWatched, Has.Count.EqualTo(3));
            Assert.That(Downloader.Deleted, Is.Empty, "no download record, no delete call");
        });
    }

    [Test]
    public async Task bulk_tick_reports_count_in_snackbar()
    {
        await SavedPodcasts.SaveAsync(Show);
        Progress.Seed(SampleData.PodcastEpisodes[0], 0, 0, watched: true); // One of the three already watched.
        var snackbar = Context.Services.GetRequiredService<SnackbarService>();
        var cut = RenderShow();
        await WaitForRendererAsync();

        cut.Find("[data-testid=mark-all-watched]").Click();
        await WaitForRendererAsync();

        Assert.That(snackbar.Current!.Text, Is.EqualTo("Marked 2 episodes watched"), "the count is what the tick marked, not the list's size");
    }

    [Test]
    public async Task bulk_tick_with_nothing_to_mark_shows_no_snackbar()
    {
        await SavedPodcasts.SaveAsync(Show);
        foreach (var episode in SampleData.PodcastEpisodes)
        {
            Progress.Seed(episode, 0, 0, watched: true);
        }

        var snackbar = Context.Services.GetRequiredService<SnackbarService>();
        var cut = RenderShow();
        await WaitForRendererAsync();

        cut.Find("[data-testid=mark-all-watched]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(snackbar.Current, Is.Null, "nothing marked, nothing to say");
            Assert.That(Progress.MarkedWatched, Is.Empty);
        });
    }

    [Test]
    public async Task bulk_tick_refreshes_the_list()
    {
        await SavedPodcasts.SaveAsync(Show);
        var cut = RenderShow();
        await WaitForRendererAsync();

        cut.Find("[data-testid=mark-all-watched]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            foreach (var episode in SampleData.PodcastEpisodes)
            {
                Assert.That(cut.Find($"[data-testid=episode-{episode.Id}] .trailing"), Is.Not.Null, $"{episode.Id} wears its ✓");
            }
        });
    }

    [Test]
    public async Task mark_all_passes_only_unwatched_episodes_in_one_bulk_call()
    {
        await SavedPodcasts.SaveAsync(Show);
        Progress.Seed(SampleData.PodcastEpisodes[1], 0, 0, watched: true); // Ep 117 already watched.
        var cut = RenderShow();
        await WaitForRendererAsync();

        cut.Find("[data-testid=mark-all-watched]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Progress.MarkedWatchedBatches, Has.Count.EqualTo(1), "one bulk call, not one per episode");
            Assert.That(Progress.MarkedWatchedBatches[0].Select(e => e.Id), Is.EqualTo(new[] { "ep-118", "ep-116" }), "the watched row stays out, feed order");
        });
    }

    [Test]
    public async Task mark_all_shows_spinner_while_running_and_tick_afterwards()
    {
        await SavedPodcasts.SaveAsync(Show);
        var gate = new TaskCompletionSource();
        Progress.BatchGate = gate.Task;
        var cut = RenderShow();
        await WaitForRendererAsync();

        cut.Find("[data-testid=mark-all-watched]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=mark-all-watched-busy]"), Is.Not.Null, "the tap has an immediate answer");
            Assert.That(cut.FindAll("[data-testid=mark-all-watched]"), Is.Empty, "the tick gives way to the spinner");
        });

        gate.SetResult();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=mark-all-watched]"), Is.Not.Null, "the tick returns when the batch lands");
            Assert.That(cut.FindAll("[data-testid=mark-all-watched-busy]"), Is.Empty);
            Assert.That(Progress.MarkedWatched, Is.EqualTo(new[] { "ep-118", "ep-117", "ep-116" }), "the batch applied while it ran");
        });
    }

    [Test]
    public async Task mark_all_snackbar_reports_count_and_is_silent_when_nothing_to_mark()
    {
        await SavedPodcasts.SaveAsync(Show);
        Progress.Seed(SampleData.PodcastEpisodes[0], 0, 0, watched: true); // One of the three already watched.
        var snackbar = Context.Services.GetRequiredService<SnackbarService>();
        var cut = RenderShow();
        await WaitForRendererAsync();

        cut.Find("[data-testid=mark-all-watched]").Click();
        await WaitForRendererAsync();

        Assert.That(snackbar.Current!.Text, Is.EqualTo("Marked 2 episodes watched"), "the count is what the tick marked, not the list's size");

        snackbar.Dismiss();
        cut.Find("[data-testid=mark-all-watched]").Click(); // Every row is watched now.
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(snackbar.Current, Is.Null, "nothing marked, nothing to say");
            Assert.That(Progress.MarkedWatchedBatches, Has.Count.EqualTo(2), "the second tap still reaches the store");
            Assert.That(Progress.MarkedWatchedBatches[1], Is.Empty, "with nothing in it");
        });
    }

    [Test]
    public async Task mark_all_removes_downloads_only_where_present()
    {
        await SavedPodcasts.SaveAsync(Show);
        DownloadStore.Seed(SampleData.PodcastEpisodes[1]); // Ep 117 holds the show's only download record.
        var cut = RenderShow();
        await WaitForRendererAsync();

        cut.Find("[data-testid=mark-all-watched]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Progress.MarkedWatched, Is.EqualTo(new[] { "ep-118", "ep-117", "ep-116" }), "all three still get marked");
            Assert.That(Downloader.Deleted, Is.EqualTo(new[] { "ep-117" }), "only the episode with a record loses its file");
        });
    }

    [Test]
    public async Task mark_watched_chip_marks_and_deletes_download()
    {
        await SavedPodcasts.SaveAsync(Show);
        DownloadStore.Seed(SampleData.PodcastEpisodes[0]); // Ep 118 downloaded.
        var cut = RenderShow();
        await WaitForRendererAsync();

        SwipeChips.Chip(cut, "episode-ep-118", "Mark watched").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Progress.MarkedWatched, Is.EqualTo(new[] { "ep-118" }));
            Assert.That(Downloader.Deleted, Is.EqualTo(new[] { "ep-118" }), "watching frees the file at once");
            Assert.That(cut.Find("[data-testid=episode-ep-118] .trailing"), Is.Not.Null, "the row wears its ✓");
        });
    }

    [Test]
    public async Task mark_watched_chip_without_download_just_marks()
    {
        await SavedPodcasts.SaveAsync(Show);
        var cut = RenderShow();
        await WaitForRendererAsync();

        SwipeChips.Chip(cut, "episode-ep-116", "Mark watched").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Progress.MarkedWatched, Is.EqualTo(new[] { "ep-116" }));
            Assert.That(Downloader.Deleted, Is.Empty, "no download, no delete call");
        });
    }

    [Test]
    public async Task unmark_chip_clears_the_row()
    {
        await SavedPodcasts.SaveAsync(Show);
        var episode = SampleData.PodcastEpisodes[1]; // Ep 117.
        Progress.Seed(episode, 0, 0, watched: true);
        var cut = RenderShow();
        await WaitForRendererAsync();

        SwipeChips.Chip(cut, "episode-ep-117", "Unwatch").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Progress.Unmarked, Is.EqualTo(new[] { episode.Id }));
            Assert.That(cut.FindAll("[data-testid=episode-ep-117] .trailing"), Is.Empty, "the ✓ goes");
            Assert.That(cut.Find("[data-testid=episode-ep-117]").TextContent, Does.Contain("Jan"), "the date returns");
        });
    }

    [Test]
    public async Task Star_SavesTheShow()
    {
        var cut = RenderShow(); // Unsaved: resolution looks the show up once, and the star's tap must not look again.
        await WaitForRendererAsync();
        var lookups = PodcastSearch.Lookups;

        Assert.That(cut.Find("[data-testid=favourite]").GetAttribute("aria-label"), Is.EqualTo("Save show"));

        await cut.Find("[data-testid=favourite]").ClickAsync();
        await WaitForRendererAsync();

        var saved = await SavedPodcasts.GetSavedAsync();
        Assert.Multiple(() =>
        {
            Assert.That(saved, Is.EqualTo(new[] { Show }), "the star saves the whole show");
            Assert.That(cut.Find("[data-testid=favourite]").GetAttribute("aria-label"), Is.EqualTo("Saved"), "the star fills");
            Assert.That(PodcastSearch.Lookups, Is.EqualTo(lookups), "the star's path does no iTunes lookup");
        });
    }

    [Test]
    public async Task Star_Twice_UnsavesTheShowWithoutALookup()
    {
        await SavedPodcasts.SaveAsync(Show);
        var cut = RenderShow();
        await WaitForRendererAsync();
        Assert.That(cut.Find("[data-testid=favourite]").GetAttribute("aria-label"), Is.EqualTo("Saved"));

        await cut.Find("[data-testid=favourite]").ClickAsync();
        await WaitForRendererAsync();

        var saved = await SavedPodcasts.GetSavedAsync();
        Assert.Multiple(() =>
        {
            Assert.That(saved, Is.Empty);
            Assert.That(cut.Find("[data-testid=favourite]").GetAttribute("aria-label"), Is.EqualTo("Save show"));
            Assert.That(PodcastSearch.Lookups, Is.EqualTo(0), "the saved record feeds the screen; unsaving needs no lookup");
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
