using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.UI.Stories.Samples;

/// <summary>Returns the sample episodes for any show; the stories never fail, they show states as parameters.</summary>
public sealed class SamplePodcastFeedClient : IPodcastFeedClient
{
    public Task<ReadResult<IReadOnlyList<PodcastEpisode>>> LoadAsync(PodcastShow show, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ReadResult<IReadOnlyList<PodcastEpisode>>(SampleData.PodcastEpisodes));
}
