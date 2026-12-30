using DabRadio.Core.Domain;

namespace DabRadio.Core.Services;

/// <summary>The last station tuned to, so a cold start can restore it paused. Never autoplays.</summary>
public interface ILastStationStore
{
    Station? LastStation { get; }

    void Save(Station station);
}
