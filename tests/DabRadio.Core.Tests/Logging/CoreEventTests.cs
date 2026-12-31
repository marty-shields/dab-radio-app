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
            [CoreEvent.FavouritesReadFailed] = 1201,
            [CoreEvent.FavouritesWriteFailed] = 1202,
            [CoreEvent.PodcastFavouritesReadFailed] = 1301,
            [CoreEvent.PodcastFavouritesWriteFailed] = 1302,
            [CoreEvent.EpisodeProgressSaved] = 1401,
            [CoreEvent.EpisodeProgressMarkedWatched] = 1402,
            [CoreEvent.EpisodeProgressStoreFailed] = 1403,
            [CoreEvent.EpisodeProgressTickFailed] = 1404,
        }));
}
