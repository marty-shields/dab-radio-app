using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.UI.Stories.Samples;

/// <summary>Always succeeds with the sample list, so the stories never wait on the network.</summary>
public sealed class SampleStationCache : IStationCache
{
    public Task<ReadResult<IReadOnlyList<Station>>> LoadAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<ReadResult<IReadOnlyList<Station>>>(new ReadResult<IReadOnlyList<Station>>(SampleData.Stations));

    public Task<ReadResult<IReadOnlyList<Station>>> RefreshAsync(CancellationToken cancellationToken = default) => LoadAsync(cancellationToken);
}
