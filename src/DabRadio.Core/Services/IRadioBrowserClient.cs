using DabRadio.Core.Domain;

namespace DabRadio.Core.Services;

/// <summary>The UK station list from radio-browser.info, name-ordered with broken stations hidden.</summary>
public interface IRadioBrowserClient
{
    Task<ReadResult<IReadOnlyList<Station>>> SearchAsync(CancellationToken cancellationToken = default);

    Task<ReadResult<string>> ResolveStreamAsync(Station station, CancellationToken cancellationToken = default);
}
