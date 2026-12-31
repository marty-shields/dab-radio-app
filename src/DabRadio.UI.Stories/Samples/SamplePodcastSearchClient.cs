using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.UI.Stories.Samples;

/// <summary>Returns the sample shows for any search or lookup; the stories never fail, they show states as parameters.</summary>
public sealed class SamplePodcastSearchClient : IPodcastSearchClient
{
    public Task<ReadResult<IReadOnlyList<PodcastShow>>> SearchAsync(string term, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ReadResult<IReadOnlyList<PodcastShow>>(SampleData.PodcastShows));

    public Task<ReadResult<PodcastShow>> GetShowAsync(string showId, CancellationToken cancellationToken = default) =>
        Task.FromResult(SampleData.PodcastShows.FirstOrDefault(show => show.Id == showId) is { } show
            ? new ReadResult<PodcastShow>(show)
            : new ReadResult<PodcastShow>(new ReadFailed("Unknown show")));
}
