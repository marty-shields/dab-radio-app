using DabRadio.Core.Domain;

namespace DabRadio.Core.Services;

/// <summary>Reads a show's episodes from its RSS feed.</summary>
public interface IPodcastFeedClient
{
    /// <summary>The show's episodes in feed order; entries without a usable enclosure are skipped.</summary>
    Task<ReadResult<IReadOnlyList<PodcastEpisode>>> LoadAsync(PodcastShow show, CancellationToken cancellationToken = default);
}
