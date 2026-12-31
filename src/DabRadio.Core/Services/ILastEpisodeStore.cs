using DabRadio.Core.Domain;

namespace DabRadio.Core.Services;

/// <summary>The last episode played, so a cold start can restore it paused. Never autoplays.</summary>
public interface ILastEpisodeStore
{
    PodcastEpisode? LastEpisode { get; }

    void Save(PodcastEpisode episode);
}
