using DabRadio.Core.Data;
using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using DabRadio.Core.Services;
using DabRadio.Core.Tests.Fixtures;
using Microsoft.Extensions.Logging.Testing;

namespace DabRadio.Core.Tests;

/// <summary>The tracker saves the playing episode's position, marks it watched once it reaches its end, and does
/// nothing when no episode plays — no save, no flush, no watch. Its loop ticks on its own until disposed, and a
/// failed tick never stops it.</summary>
public class EpisodeProgressTrackerTests
{
    private static readonly PodcastEpisode Episode = new(
        "ep-118",
        "show-daily-build",
        "The Daily Build",
        "Ep 118: Rethinking the cache",
        new DateTimeOffset(2026, 1, 28, 0, 0, 0, TimeSpan.Zero),
        "48:00",
        "https://feeds.example/ep-118.mp3");

    private static readonly PodcastEpisode EpisodeTwo = new(
        "ep-119",
        "show-daily-build",
        "The Daily Build",
        "Ep 119: Shipping the queue",
        new DateTimeOffset(2026, 2, 4, 0, 0, 0, TimeSpan.Zero),
        "48:00",
        "https://feeds.example/ep-119.mp3");

    private FakeStationPlayer player = null!;
    private RecordingStore store = null!;
    private FakeEpisodeDownloader downloader = null!;
    private FakeLogger<EpisodeProgressTracker> logger = null!;
    private EpisodeProgressTracker tracker = null!;

    [SetUp]
    public void SetUp()
    {
        player = new FakeStationPlayer();
        store = new RecordingStore();
        downloader = new FakeEpisodeDownloader();
        logger = new FakeLogger<EpisodeProgressTracker>();
        tracker = new EpisodeProgressTracker(player, store, downloader, logger);
    }

    [TearDown]
    public void TearDown() => tracker.Dispose();

    [Test]
    public async Task Tick_saves_position_while_playing()
    {
        player.State = PlayerState.Playing;
        player.CurrentEpisode = Episode;
        player.Position = TimeSpan.FromSeconds(2160);
        player.Duration = TimeSpan.FromSeconds(2880);

        await tracker.TickAsync();

        Assert.Multiple(() =>
        {
            Assert.That(store.Saved, Is.EqualTo(new[] { (Episode, TimeSpan.FromSeconds(2160), TimeSpan.FromSeconds(2880)) }));
            Assert.That(store.MarkedWatched, Is.Empty);
            Assert.That(downloader.Deleted, Is.Empty, "saving progress does not touch a download");
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Is.EqualTo(new[] { CoreEvent.EpisodeProgressSaved }));
        });
    }

    [Test]
    public async Task Tick_marks_watch_at_completion_and_logs()
    {
        player.State = PlayerState.Playing;
        player.CurrentEpisode = Episode;
        player.Position = TimeSpan.FromSeconds(2880); // At the end of the 48-minute episode.
        player.Duration = TimeSpan.FromSeconds(2880);

        await tracker.TickAsync();

        Assert.Multiple(() =>
        {
            Assert.That(store.MarkedWatched, Is.EqualTo(new[] { Episode.Id }));
            Assert.That(store.Saved, Is.Empty, "a completed episode is watched, not saved");
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Is.EqualTo(new[] { CoreEvent.EpisodeProgressMarkedWatched }));
        });
    }

    [Test]
    public async Task watched_deletes_download()
    {
        player.State = PlayerState.Playing;
        player.CurrentEpisode = Episode;
        player.Position = TimeSpan.FromSeconds(2880); // At the end of the 48-minute episode.
        player.Duration = TimeSpan.FromSeconds(2880);

        await tracker.TickAsync();

        Assert.Multiple(() =>
        {
            Assert.That(store.MarkedWatched, Is.EqualTo(new[] { Episode.Id }));
            Assert.That(downloader.Deleted, Is.EqualTo(new[] { Episode.Id }), "watching an episode frees its downloaded file at once");
        });
    }

    [Test]
    public async Task Tick_marks_watch_when_the_position_overshoots_the_duration()
    {
        player.State = PlayerState.Playing;
        player.CurrentEpisode = Episode;
        player.Position = TimeSpan.FromSeconds(2900); // Past the 48-minute end: the player can overshoot.
        player.Duration = TimeSpan.FromSeconds(2880);

        await tracker.TickAsync();

        Assert.Multiple(() =>
        {
            Assert.That(store.MarkedWatched, Is.EqualTo(new[] { Episode.Id }));
            Assert.That(store.Saved, Is.Empty, "an overshoot is watched, not saved");
        });
    }

    [Test]
    public async Task Tick_does_nothing_when_paused()
    {
        player.State = PlayerState.Stopped; // Paused: the player holds the episode but is not playing it.
        player.CurrentEpisode = Episode;
        player.Position = TimeSpan.FromSeconds(2160);
        player.Duration = TimeSpan.FromSeconds(2880);

        await tracker.TickAsync();

        Assert.Multiple(() =>
        {
            Assert.That(store.Saved, Is.Empty, "no flush on pause");
            Assert.That(store.MarkedWatched, Is.Empty);
            Assert.That(LoggedEvents.Of(logger), Is.Empty);
        });
    }

    [Test]
    public async Task Tick_does_nothing_when_idle()
    {
        player.State = PlayerState.Stopped;
        player.CurrentEpisode = null;
        player.Position = TimeSpan.FromSeconds(2160);

        await tracker.TickAsync();

        Assert.Multiple(() =>
        {
            Assert.That(store.Saved, Is.Empty);
            Assert.That(store.MarkedWatched, Is.Empty);
            Assert.That(LoggedEvents.Of(logger), Is.Empty);
        });
    }

    [Test]
    public async Task Tick_saves_nothing_at_position_zero()
    {
        player.State = PlayerState.Playing;
        player.CurrentEpisode = Episode;
        player.Position = TimeSpan.Zero; // The player has not moved and never reported a duration.
        player.Duration = null;

        await tracker.TickAsync();

        Assert.Multiple(() =>
        {
            Assert.That(store.Saved, Is.Empty, "position zero is not a progress save");
            Assert.That(store.MarkedWatched, Is.Empty);
            Assert.That(LoggedEvents.Of(logger), Is.Empty, "no 1401 or 1402 at position zero");
        });
    }

    [Test]
    public void Interval_is_five_seconds() =>
        Assert.That(EpisodeProgressTracker.Interval, Is.EqualTo(TimeSpan.FromSeconds(5)));

    [Test]
    public void Pause_or_stop_saves_position_immediately()
    {
        player.Play(Episode);
        player.Position = TimeSpan.FromSeconds(2160);
        player.Duration = TimeSpan.FromSeconds(2880);

        player.Stop(); // Pause and Stop are the same state: the player holds the episode but is not playing it.

        Assert.Multiple(() =>
        {
            Assert.That(store.Saved, Is.EqualTo(new[] { (Episode, TimeSpan.FromSeconds(2160), TimeSpan.FromSeconds(2880)) }));
            Assert.That(store.MarkedWatched, Is.Empty, "a stop never marks watched");
            Assert.That(downloader.Deleted, Is.Empty, "a stop never deletes a download");
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Is.EqualTo(new[] { CoreEvent.EpisodeProgressSaved }));
        });
    }

    [Test]
    public void Switch_saves_the_old_episode_position()
    {
        player.Play(Episode);
        player.Position = TimeSpan.FromSeconds(2160);
        player.Duration = TimeSpan.FromSeconds(2880);

        player.Play(EpisodeTwo); // Straight to Playing: the handler saves the old episode, then tracks the new one.

        Assert.Multiple(() =>
        {
            Assert.That(store.Saved, Is.EqualTo(new[] { (Episode, TimeSpan.FromSeconds(2160), TimeSpan.FromSeconds(2880)) }),
                "the switch saved the old episode's place");
            Assert.That(store.MarkedWatched, Is.Empty);
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Is.EqualTo(new[] { CoreEvent.EpisodeProgressSaved }));
        });
    }

    [Test]
    public void State_change_save_skips_zero_position()
    {
        player.Play(Episode); // Position stays at zero: the player never reported a place.

        player.Stop();

        Assert.Multiple(() =>
        {
            Assert.That(store.Saved, Is.Empty, "position zero is not a progress save");
            Assert.That(store.MarkedWatched, Is.Empty);
            Assert.That(LoggedEvents.Of(logger), Is.Empty, "no 1401 or 1402 at position zero");
        });
    }

    [Test]
    public void State_change_save_skips_a_watched_row()
    {
        store.Record = new EpisodeProgressRecord { Id = Episode.Id, Watched = true };
        player.Play(Episode);
        player.Position = TimeSpan.FromSeconds(2160);
        player.Duration = TimeSpan.FromSeconds(2880);

        player.Stop();

        Assert.Multiple(() =>
        {
            Assert.That(store.Saved, Is.Empty, "a watched row keeps no position; the save must not overwrite it");
            Assert.That(store.MarkedWatched, Is.Empty);
            Assert.That(LoggedEvents.Of(logger), Is.Empty, "a skipped save logs nothing");
        });
    }

    [Test]
    public void State_change_save_never_marks_watched()
    {
        player.Play(Episode);
        player.Position = TimeSpan.FromSeconds(2880); // At the completion line of the 48-minute episode.
        player.Duration = TimeSpan.FromSeconds(2880);

        player.Stop();

        Assert.Multiple(() =>
        {
            Assert.That(store.Saved, Is.EqualTo(new[] { (Episode, TimeSpan.FromSeconds(2880), TimeSpan.FromSeconds(2880)) }),
                "the completion check is the playing tick's job; the stop only saves the place");
            Assert.That(store.MarkedWatched, Is.Empty);
            Assert.That(downloader.Deleted, Is.Empty);
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Is.EqualTo(new[] { CoreEvent.EpisodeProgressSaved }),
                "1401 and no 1402");
        });
    }

    [Test]
    public void Dispose_unsubscribes_from_state_changes()
    {
        player.Play(Episode);
        player.Position = TimeSpan.FromSeconds(2160);
        player.Duration = TimeSpan.FromSeconds(2880);

        tracker.Dispose();
        player.Stop();

        Assert.Multiple(() =>
        {
            Assert.That(store.Saved, Is.Empty, "no save happens after Dispose");
            Assert.That(LoggedEvents.Of(logger), Is.Empty);
        });
    }

    [Test]
    public async Task Loop_ticks_on_its_own_until_disposed()
    {
        var loopPlayer = new FakeStationPlayer { State = PlayerState.Playing, CurrentEpisode = Episode, Position = TimeSpan.FromSeconds(2160), Duration = TimeSpan.FromSeconds(2880) };
        var loopStore = new RecordingStore();
        var loopLogger = new FakeLogger<EpisodeProgressTracker>();
        using var fast = new EpisodeProgressTracker(loopPlayer, loopStore, new FakeEpisodeDownloader(), loopLogger, TimeSpan.FromMilliseconds(20));

        Assert.That(await WaitForAsync(() => loopStore.Saved.Count >= 2), Is.True, "the timer calls TickAsync on its own");

        fast.Dispose();
        var saved = loopStore.Saved.Count;
        await Task.Delay(TimeSpan.FromMilliseconds(150)); // Several intervals.

        Assert.That(loopStore.Saved.Count, Is.EqualTo(saved), "Dispose stops the loop");
    }

    [Test]
    public async Task Loop_survives_a_failed_tick_and_logs_it()
    {
        var loopPlayer = new FakeStationPlayer { State = PlayerState.Playing, CurrentEpisode = Episode, Position = TimeSpan.FromSeconds(2160), Duration = TimeSpan.FromSeconds(2880) };
        var failing = new FailingOnceStore();
        var loopLogger = new FakeLogger<EpisodeProgressTracker>();
        using var fast = new EpisodeProgressTracker(loopPlayer, failing, new FakeEpisodeDownloader(), loopLogger, TimeSpan.FromMilliseconds(20));

        Assert.That(await WaitForAsync(() => failing.Saved.Count == 1), Is.True, "the loop keeps ticking after a failed tick");

        Assert.Multiple(() =>
        {
            Assert.That(LoggedEvents.Of(loopLogger).Select(e => e.Id), Does.Contain(CoreEvent.EpisodeProgressTickFailed));
            Assert.That(LoggedEvents.Of(loopLogger).Select(e => e.Id).Count(id => id == CoreEvent.EpisodeProgressTickFailed), Is.EqualTo(1), "the failed tick logged once, the loop moved on");
        });
    }

    private static async Task<bool> WaitForAsync(Func<bool> condition, TimeSpan? timeout = null)
    {
        var deadline = Environment.TickCount64 + (int)(timeout ?? TimeSpan.FromSeconds(5)).TotalMilliseconds;
        while (Environment.TickCount64 < deadline)
        {
            if (condition())
            {
                return true;
            }

            await Task.Delay(10);
        }

        return condition();
    }

    /// <summary>Records what the tracker asked the store to do; reads come back from <see cref="Record"/>, which a
    /// watched-row test presets, and are otherwise empty.</summary>
    private sealed class RecordingStore : IEpisodeProgressStore
    {
        public List<(PodcastEpisode Episode, TimeSpan Position, TimeSpan Duration)> Saved { get; } = [];

        public List<string> MarkedWatched { get; } = [];

        public EpisodeProgressRecord? Record { get; set; }

        public Task SaveProgressAsync(PodcastEpisode episode, TimeSpan position, TimeSpan duration)
        {
            Saved.Add((episode, position, duration));
            return Task.CompletedTask;
        }

        public Task MarkWatchedAsync(PodcastEpisode episode)
        {
            MarkedWatched.Add(episode.Id);
            return Task.CompletedTask;
        }

        public Task MarkWatchedBatchAsync(IReadOnlyList<PodcastEpisode> episodes) => Task.CompletedTask;

        public Task UnmarkWatchedAsync(PodcastEpisode episode) => Task.CompletedTask;

        public Task<EpisodeProgressRecord?> GetAsync(string id) =>
            Task.FromResult(Record is { Id: var recordId } && recordId == id ? Record : null);

        public Task<PodcastEpisode?> LastInProgressAsync() => Task.FromResult<PodcastEpisode?>(null);

        public Task<IReadOnlyList<EpisodeProgressRecord>> AllAsync() => Task.FromResult<IReadOnlyList<EpisodeProgressRecord>>([]);
    }

    /// <summary>A downloader that records what the tracker asked it to delete; everything else stays empty, the
    /// tracker never calls it.</summary>
    private sealed class FakeEpisodeDownloader : IEpisodeDownloader
    {
        public List<string> Deleted { get; } = [];

        public string? ActiveId => null;

        public int? Percent => null;

        public IReadOnlyList<string> QueuedIds => [];

        public event Action? StateChanged
        {
            add { }
            remove { }
        }

        public event Action<EpisodeDownloadRecord>? Evicted
        {
            add { }
            remove { }
        }

        public Task<ReadResult<EpisodeDownloadResult>> DownloadAsync(PodcastEpisode episode) =>
            Task.FromResult(new ReadResult<EpisodeDownloadResult>(EpisodeDownloadResult.Completed));

        public Task CancelAsync(string episodeId) => Task.CompletedTask;

        public Task RemoveAsync(string episodeId) => Task.CompletedTask;

        public Task UndoRemoveAsync(string episodeId) => Task.CompletedTask;

        public Task DeleteAsync(string episodeId)
        {
            Deleted.Add(episodeId);
            return Task.CompletedTask;
        }
    }

    /// <summary>A store whose first save throws, as a released player might; later saves record normally.</summary>
    private sealed class FailingOnceStore : IEpisodeProgressStore
    {
        public List<PodcastEpisode> Saved { get; } = [];

        private bool first = true;

        public Task SaveProgressAsync(PodcastEpisode episode, TimeSpan position, TimeSpan duration)
        {
            if (first)
            {
                first = false;
                throw new InvalidOperationException("The player was released.");
            }

            Saved.Add(episode);
            return Task.CompletedTask;
        }

        public Task MarkWatchedAsync(PodcastEpisode episode) => Task.CompletedTask;

        public Task MarkWatchedBatchAsync(IReadOnlyList<PodcastEpisode> episodes) => Task.CompletedTask;

        public Task UnmarkWatchedAsync(PodcastEpisode episode) => Task.CompletedTask;

        public Task<EpisodeProgressRecord?> GetAsync(string id) => Task.FromResult<EpisodeProgressRecord?>(null);

        public Task<PodcastEpisode?> LastInProgressAsync() => Task.FromResult<PodcastEpisode?>(null);

        public Task<IReadOnlyList<EpisodeProgressRecord>> AllAsync() => Task.FromResult<IReadOnlyList<EpisodeProgressRecord>>([]);
    }
}
