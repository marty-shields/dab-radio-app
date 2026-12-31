using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.UI.Stories.Samples;

/// <summary>Starts with no saved episode; stories pass their own values as parameters.</summary>
public sealed class SampleLastEpisodeStore : ILastEpisodeStore
{
    public PodcastEpisode? LastEpisode => null;

    public void Save(PodcastEpisode episode)
    {
    }
}
