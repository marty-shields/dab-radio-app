using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.UI.Stories.Samples;

/// <summary>Starts with no saved station; stories pass their own values as parameters.</summary>
public sealed class SampleLastStationStore : ILastStationStore
{
    public Station? LastStation => null;

    public void Save(Station station)
    {
    }
}
