using DabRadio.Core.Data;
using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using DabRadio.Core.Services;
using DabRadio.Core.Tests.Fixtures;
using Microsoft.Extensions.Logging.Testing;

namespace DabRadio.Core.Tests;

/// <summary>The tracker saves the playing episode's position, marks it watched once it reaches its end, and does
/// nothing when no episode plays — no save, no flush, no watch.</summary>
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

    private FakeStationPlayer player = null!;
    private RecordingStore store = null!;
    private FakeLogger<EpisodeProgressTracker> logger = null!;
    private EpisodeProgressTracker tracker = null!;

    [SetUp]
    public void SetUp()
    {
        player = new FakeStationPlayer();
        store = new RecordingStore();
        logger = new FakeLogger<EpisodeProgressTracker>();
        tracker = new EpisodeProgressTracker(player, store, logger);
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

    /// <summary>Records what the tracker asked the store to do; the reads stay empty, the tracker never makes them.</summary>
    private sealed class RecordingStore : IEpisodeProgressStore
    {
        public List<(PodcastEpisode Episode, TimeSpan Position, TimeSpan Duration)> Saved { get; } = [];

        public List<string> MarkedWatched { get; } = [];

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

        public Task<EpisodeProgressRecord?> GetAsync(string id) => Task.FromResult<EpisodeProgressRecord?>(null);

        public Task<PodcastEpisode?> LastInProgressAsync() => Task.FromResult<PodcastEpisode?>(null);

        public Task<IReadOnlyList<EpisodeProgressRecord>> AllAsync() => Task.FromResult<IReadOnlyList<EpisodeProgressRecord>>([]);
    }
}
