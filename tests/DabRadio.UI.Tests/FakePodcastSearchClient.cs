using DabRadio.Core.Domain;
using DabRadio.Core.Services;
using DabRadio.UI.Stories.Samples;

namespace DabRadio.UI.Tests;

/// <summary>An iTunes search the test controls: the sample shows or a chosen list, and a failure switch; counts each call.</summary>
public sealed class FakePodcastSearchClient : IPodcastSearchClient
{
    /// <summary>The hits the next search returns; the sample shows unless a test changes it.</summary>
    public IReadOnlyList<PodcastShow> Results { get; set; } = SampleData.PodcastShows;

    /// <summary>True when the next search fails.</summary>
    public bool Fails { get; set; }

    /// <summary>When set, each search waits this long before answering, so a test can watch the in-flight state and the answer landing after it.</summary>
    public TimeSpan? Delay { get; set; }

    /// <summary>The show the next lookup returns; the sample show with the id, or null when no sample show has it.</summary>
    public PodcastShow? Show { get; set; }

    /// <summary>True when the next lookup fails; the star then logs and saves nothing.</summary>
    public bool LookupFails { get; set; }

    /// <summary>The term the pages searched last, or null when they searched nothing.</summary>
    public string? LastTerm { get; private set; }

    public int Searches { get; private set; }

    public int Lookups { get; private set; }

    public async Task<ReadResult<IReadOnlyList<PodcastShow>>> SearchAsync(string term, CancellationToken cancellationToken = default)
    {
        Searches++;
        LastTerm = term;
        if (Delay is { } delay)
        {
            await Task.Delay(delay, cancellationToken);
        }

        return Fails ? new ReadFailed() : new ReadResult<IReadOnlyList<PodcastShow>>(Results);
    }

    public Task<ReadResult<PodcastShow>> GetShowAsync(string showId, CancellationToken cancellationToken = default)
    {
        Lookups++;
        if (LookupFails)
        {
            return Task.FromResult(new ReadResult<PodcastShow>(new ReadFailed()));
        }

        var show = Show ?? SampleData.PodcastShows.FirstOrDefault(s => s.Id == showId);
        return Task.FromResult(show is null ? new ReadResult<PodcastShow>(new ReadFailed()) : new ReadResult<PodcastShow>(show));
    }
}
