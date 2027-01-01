using DabRadio.Core.Logging;

namespace DabRadio.Core.Tests.Logging;

public class CoreEventTests
{
    [Test]
    public void Values_AreUnique() =>
        Assert.That(Enum.GetValues<CoreEvent>().Select(e => (int)e), Is.Unique);

    [Test]
    public void Values_AreInCoresRange() =>
        Assert.That(Enum.GetValues<CoreEvent>().Select(e => (int)e), Is.All.InRange(1000, 1999));

    [Test]
    public void Values_AreFixed() =>
        Assert.That(Enum.GetValues<CoreEvent>().ToDictionary(e => e, e => (int)e), Is.EqualTo(new Dictionary<CoreEvent, int>
        {
            [CoreEvent.StationsFetchStarted] = 1001,
            [CoreEvent.StationsFetched] = 1002,
            [CoreEvent.StationsFetchFailed] = 1003,
            [CoreEvent.CacheServed] = 1101,
            [CoreEvent.CacheStored] = 1102,
            [CoreEvent.CacheFailed] = 1103,
            [CoreEvent.SavedStationsStoreFailed] = 1203,
            [CoreEvent.SavedPodcastsStoreFailed] = 1303,
            [CoreEvent.EpisodeProgressSaved] = 1401,
            [CoreEvent.EpisodeProgressMarkedWatched] = 1402,
            [CoreEvent.EpisodeProgressStoreFailed] = 1403,
            [CoreEvent.EpisodeProgressTickFailed] = 1404,
            [CoreEvent.DownloadStarted] = 1501,
            [CoreEvent.DownloadProgress] = 1502,
            [CoreEvent.DownloadCompleted] = 1503,
            [CoreEvent.DownloadFailed] = 1504,
            [CoreEvent.DownloadEvicted] = 1505,
            [CoreEvent.DownloadStoreFailed] = 1506,
        }));
}
