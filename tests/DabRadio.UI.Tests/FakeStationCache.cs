using DabRadio.Core.Domain;
using DabRadio.Core.Services;
using DabRadio.UI.Stories.Samples;

namespace DabRadio.UI.Tests;

/// <summary>A station cache the test controls: a list that may fail or change between calls; counts each call.</summary>
public sealed class FakeStationCache : IStationCache
{
    /// <summary>The list the next read returns; the sample list unless a test changes it.</summary>
    public IReadOnlyList<Station> Stations { get; set; } = SampleData.Stations;

    /// <summary>True when the next read fails; the page then shows its failed or empty state.</summary>
    public bool Fails { get; set; }

    public int Loads { get; private set; }

    public int Refreshes { get; private set; }

    public Task<ReadResult<IReadOnlyList<Station>>> LoadAsync(CancellationToken cancellationToken = default)
    {
        Loads++;
        return Task.FromResult(Read());
    }

    public Task<ReadResult<IReadOnlyList<Station>>> RefreshAsync(CancellationToken cancellationToken = default)
    {
        Refreshes++;
        return Task.FromResult(Read());
    }

    private ReadResult<IReadOnlyList<Station>> Read() =>
        Fails ? new ReadFailed() : new ReadResult<IReadOnlyList<Station>>(Stations);
}
