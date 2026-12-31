using DabRadio.Core.Domain;

namespace DabRadio.Core.Services;

/// <summary>Podcast shows the listener saved as favourites, keyed by iTunes id so they survive changes to the show data.</summary>
public interface ISavedPodcastStore
{
    /// <summary>The saved shows, in the order they were saved.</summary>
    IReadOnlyList<PodcastShow> Saved { get; }

    /// <summary>Saves a show; saving one already saved replaces its entry, so one id keeps one entry.</summary>
    void Save(PodcastShow show);

    /// <summary>Removes a show; removing one that is not saved does nothing.</summary>
    void Remove(PodcastShow show);
}
