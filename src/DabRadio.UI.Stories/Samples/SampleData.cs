using DabRadio.Core.Domain;

namespace DabRadio.UI.Stories.Samples;

/// <summary>Sample station data for the stories and the UI tests, in the alphabetical order the list shows.</summary>
public static class SampleData
{
    /// <summary>A UK station list as radio-browser.info returns it: three with artwork and details, one without.</summary>
    public static readonly IReadOnlyList<Station> Stations =
    [
        new("uuid-bbc-4", "BBC Radio 4", "https://stream.example/bbc-4.mp3", null, "MP3", 96, false),
        new("uuid-bbc-6", "BBC Radio 6 Music", "https://stream.example/bbc-6.m3u8", "https://static.example/bbc-6.png", "HLS", 320, true),
        new("uuid-capital", "Capital FM", "https://stream.example/capital.m3u8", "https://static.example/capital.png", "HLS", 192, true),
        new("uuid-kiss", "Kiss", "https://stream.example/kiss.m3u8", null, "HLS", 128, true),
        new("uuid-lbc", "LBC", "https://stream.example/lbc.mp3", null, "MP3", 64, false),
    ];
}
