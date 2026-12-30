using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.UI.Tests;

/// <summary>A last-station store the test controls: a saved station it starts with, and the one it saved last.</summary>
public sealed class FakeLastStationStore : ILastStationStore
{
    /// <summary>The station a cold start restores; null unless a test sets one.</summary>
    public Station? LastStation { get; set; }

    /// <summary>The station the pages saved last, or null when nothing was saved.</summary>
    public Station? Saved { get; private set; }

    public void Save(Station station) => Saved = station;
}
