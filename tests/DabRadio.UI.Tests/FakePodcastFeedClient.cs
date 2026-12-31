using DabRadio.Core.Domain;
using DabRadio.Core.Services;
using DabRadio.UI.Stories.Samples;

namespace DabRadio.UI.Tests;

/// <summary>A feed the test controls: the sample episodes or a chosen list, and a failure switch; counts each call.</summary>
public sealed class FakePodcastFeedClient : IPodcastFeedClient
{
    /// <summary>The episodes the next load returns; the sample list unless a test changes it.</summary>
    public IReadOnlyList<PodcastEpisode> Episodes { get; set; } = SampleData.PodcastEpisodes;

    /// <summary>True when the next load fails; the page then shows its failed state.</summary>
    public bool Fails { get; set; }

    /// <summary>The reason a failed load reports; the page logs it with the failure.</summary>
    public string? FailureReason { get; set; } = "the fake feed failed";

    public int Loads { get; private set; }

    /// <summary>The show the pages fetched last, or null when they fetched nothing.</summary>
    public PodcastShow? LastShow { get; private set; }

    public Task<ReadResult<IReadOnlyList<PodcastEpisode>>> LoadAsync(PodcastShow show, CancellationToken cancellationToken = default)
    {
        Loads++;
        LastShow = show;
        return Task.FromResult(Fails ? new ReadFailed(FailureReason) : new ReadResult<IReadOnlyList<PodcastEpisode>>(Episodes));
    }
}
