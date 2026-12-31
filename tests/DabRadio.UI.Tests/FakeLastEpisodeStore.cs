using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.UI.Tests;

/// <summary>A last-episode store the test controls: a saved episode it starts with, and the one the pages saved last.</summary>
public sealed class FakeLastEpisodeStore : ILastEpisodeStore
{
    /// <summary>The episode a cold start restores; null unless a test sets one.</summary>
    public PodcastEpisode? LastEpisode { get; set; }

    /// <summary>The episode the pages saved last, or null when nothing was saved.</summary>
    public PodcastEpisode? Saved { get; private set; }

    public void Save(PodcastEpisode episode) => Saved = episode;
}
