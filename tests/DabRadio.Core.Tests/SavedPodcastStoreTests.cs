using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using DabRadio.Core.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace DabRadio.Core.Tests;

/// <summary>The saved-podcasts file: a round trip through it, one entry per show id, an atomic write, and a corrupt file kept aside.</summary>
public class SavedPodcastStoreTests
{
    private static readonly PodcastShow Test = new("show-test", "https://feeds.example/test.xml", "Test Show", "Tester", "https://static.example/test.png");

    private string folder = "";
    private string path = "";
    private FakeLogger<FileSavedPodcastStore> logger = null!;

    [SetUp]
    public void SetUp()
    {
        folder = Path.Combine(Path.GetTempPath(), $"dabradio-podcasts-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        path = Path.Combine(folder, "saved-podcasts.json");
        logger = new FakeLogger<FileSavedPodcastStore>();
    }

    [TearDown]
    public void TearDown() => Directory.Delete(folder, recursive: true);

    [Test]
    public void Save_round_trips_through_the_file()
    {
        NewStore().Save(Test);

        Assert.That(NewStore().Saved, Is.EqualTo(new[] { Test }), "a later store, as a restart, reads what was saved");
    }

    [Test]
    public void Saving_twice_keeps_one_entry_per_id()
    {
        var store = NewStore();
        store.Save(Test);
        store.Save(Test with { Name = "Test Show HD" });

        Assert.That(store.Saved, Is.EqualTo(new[] { Test with { Name = "Test Show HD" } }), "the newer entry replaces the saved one");
        Assert.That(NewStore().Saved, Has.Count.EqualTo(1));
    }

    [Test]
    public void Remove_deletes_the_saved_show()
    {
        var store = NewStore();
        store.Save(Test);

        store.Remove(Test);

        Assert.Multiple(() =>
        {
            Assert.That(store.Saved, Is.Empty);
            Assert.That(NewStore().Saved, Is.Empty, "the removal reached the file");
        });
    }

    [Test]
    public void Removing_an_unsaved_show_does_nothing()
    {
        var store = NewStore();

        store.Remove(Test);

        Assert.Multiple(() =>
        {
            Assert.That(store.Saved, Is.Empty);
            Assert.That(File.Exists(path), Is.False, "no file appears for a show that was never saved");
        });
    }

    [Test]
    public void Save_leaves_the_file_and_no_temporary_beside_it()
    {
        NewStore().Save(Test);

        Assert.Multiple(() =>
        {
            Assert.That(Directory.GetFiles(folder), Is.EqualTo(new[] { path }), "the write went through a temp file and moved over it");
            Assert.That(NewStore().Saved, Is.EqualTo(new[] { Test }));
        });
    }

    [Test]
    public void Failed_temporary_write_leaves_the_previous_file_whole()
    {
        var store = NewStore();
        store.Save(Test);

        Directory.CreateDirectory(path + ".tmp"); // The temp path is now a directory, so the next write to it fails.
        store.Save(Test with { Name = "Test Show HD" });

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(path), Does.Not.Contain("Test Show HD"), "the failed write left the first save untouched");
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Does.Contain(CoreEvent.PodcastFavouritesWriteFailed));
        });
    }

    [Test]
    public void Missing_file_loads_empty()
    {
        var store = NewStore();

        Assert.Multiple(() =>
        {
            Assert.That(store.Saved, Is.Empty);
            Assert.That(LoggedEvents.Of(logger), Is.Empty, "a fresh install is not a failure");
        });
    }

    [Test]
    public void Corrupt_file_loads_empty_keeps_a_copy_and_logs()
    {
        File.WriteAllText(path, "{ not json");

        var store = NewStore();
        var saved = store.Saved; // The store reads the file lazily, on the first access to what it saved.
        var logged = LoggedEvents.Of(logger);

        Assert.Multiple(() =>
        {
            Assert.That(saved, Is.Empty);
            Assert.That(File.ReadAllText(BadCopy()), Is.EqualTo("{ not json"), "the corrupt file is kept aside");
            Assert.That(logged, Has.Count.EqualTo(1), "one line says why the file was set aside");
            Assert.That(logged[0].Id, Is.EqualTo(CoreEvent.PodcastFavouritesReadFailed));
            Assert.That(logged[0].Level, Is.EqualTo(LogLevel.Warning));
            Assert.That(logged[0].Message, Does.StartWith("Saved shows could not be read"));
        });
    }

    [Test]
    public void Another_version_loads_empty_keeps_a_copy_and_logs()
    {
        File.WriteAllText(path, """{"Version":2,"Shows":[{"Id":"show-test","FeedUrl":"https://feeds.example/test.xml","Name":"Test Show","Author":"Tester","ArtworkUrl":"https://static.example/test.png"}]}""");

        var store = NewStore();
        var saved = store.Saved;

        Assert.Multiple(() =>
        {
            Assert.That(saved, Is.Empty, "a file of another version is not the shape this reads");
            Assert.That(File.Exists(BadCopy()), Is.True);
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Does.Contain(CoreEvent.PodcastFavouritesReadFailed));
        });
    }

    private FileSavedPodcastStore NewStore() => new(path, logger);

    private string BadCopy() => Path.Combine(folder, "saved-podcasts.bad.json");
}
