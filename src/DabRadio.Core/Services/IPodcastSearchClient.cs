using DabRadio.Core.Domain;

namespace DabRadio.Core.Services;

/// <summary>Finds podcast shows on iTunes and looks one up by id, for the episode list of a show that is not saved yet.</summary>
public interface IPodcastSearchClient
{
    /// <summary>Shows whose name matches <paramref name="term"/>; at most 25, in the order iTunes returns them.</summary>
    Task<ReadResult<IReadOnlyList<PodcastShow>>> SearchAsync(string term, CancellationToken cancellationToken = default);

    /// <summary>The show with this iTunes id, or a failure when the lookup finds nothing.</summary>
    Task<ReadResult<PodcastShow>> GetShowAsync(string showId, CancellationToken cancellationToken = default);
}
