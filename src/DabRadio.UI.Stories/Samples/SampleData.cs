using DabRadio.Core.Data;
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

    /// <summary>Podcast shows as an iTunes search lists them; one with artwork, one without.</summary>
    public static readonly IReadOnlyList<PodcastShow> PodcastShows =
    [
        new("show-daily-build", "https://feeds.example/daily-build.xml", "The Daily Build", "Software", "https://static.example/daily-build.png"),
        new("show-hacking", "https://feeds.example/hacking-software.xml", "Hacking Software", "Security", null),
        new("show-unscripted", "https://feeds.example/unscripted.xml", "Software Unscripted", "Developer lives", null),
    ];

    /// <summary>Episodes of <see cref="PodcastShows">show-daily-build</see>, newest first as its feed lists them.</summary>
    public static readonly IReadOnlyList<PodcastEpisode> PodcastEpisodes =
    [
        new("ep-118", "show-daily-build", "The Daily Build", "Ep 118: Rethinking the cache", new DateTimeOffset(2026, 1, 28, 9, 0, 0, TimeSpan.Zero), "48:00", "https://media.example/ep-118.mp3"),
        new("ep-117", "show-daily-build", "The Daily Build", "Ep 117: The build that built itself", new DateTimeOffset(2026, 1, 21, 9, 0, 0, TimeSpan.Zero), "52:00", "https://media.example/ep-117.mp3"),
        new("ep-116", "show-daily-build", "The Daily Build", "Ep 116: One hundred episodes", new DateTimeOffset(2026, 1, 14, 9, 0, 0, TimeSpan.Zero), "45:00", "https://media.example/ep-116.mp3"),
    ];

    /// <summary>The progress rows the <c>PodcastEpisodes</c> story shows for <see cref="PodcastEpisodes"/>: the first
    /// episode in progress, the second watched, the last untouched.</summary>
    public static readonly IReadOnlyList<EpisodeProgressRecord> PodcastEpisodeProgress =
    [
        new() { Id = "ep-118", PositionSeconds = 2160, DurationSeconds = 2880 },
        new() { Id = "ep-117", Watched = true },
    ];
}
