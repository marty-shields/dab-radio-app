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

    /// <summary>Podcast shows as an iTunes search lists them; the first with real artwork that loads, the rest without.</summary>
    public static readonly IReadOnlyList<PodcastShow> PodcastShows =
    [
        new("show-daily-build", "https://feeds.example/daily-build.xml", "The Daily Build", "Software", "https://is1-ssl.mzstatic.com/image/thumb/Podcasts221/v4/de/c5/20/dec52092-6be0-9007-875c-6aa8e690a905/mza_12490014444602578825.jpg/600x600bb.jpg"),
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

    /// <summary>The show the row-state story shows, as the wireframe draws it.</summary>
    public static readonly PodcastShow PodcastStateShow =
        new("show-deep-thinking", "https://feeds.example/deep-thinking.xml", "Deep Thinking", "Monthly", null);

    /// <summary>The six episodes the row-state story shows, newest first: one queued, one downloading, one in
    /// progress, one downloaded, one watched, one fresh.</summary>
    public static readonly IReadOnlyList<PodcastEpisode> PodcastEpisodeStates =
    [
        new("ep-119", "show-deep-thinking", "Deep Thinking", "Ep 119 — Two of a kind", new DateTimeOffset(2026, 12, 12, 9, 0, 0, TimeSpan.Zero), "38:00", "https://media.example/ep-119.mp3"),
        new("ep-118", "show-deep-thinking", "Deep Thinking", "Ep 118 — The one about files", new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero), "44:00", "https://media.example/ep-118.mp3"),
        new("ep-117", "show-deep-thinking", "Deep Thinking", "Ep 117 — Offline thinking", new DateTimeOffset(2026, 12, 5, 9, 0, 0, TimeSpan.Zero), "32:00", "https://media.example/ep-117.mp3"),
        new("ep-116", "show-deep-thinking", "Deep Thinking", "Ep 116 — Swipe to download", new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero), "40:00", "https://media.example/ep-116.mp3"),
        new("ep-115", "show-deep-thinking", "Deep Thinking", "Ep 115 — The long goodbye", new DateTimeOffset(2026, 11, 21, 9, 0, 0, TimeSpan.Zero), "58:00", "https://media.example/ep-115.mp3"),
        new("ep-114", "show-deep-thinking", "Deep Thinking", "Ep 114 — The marathon special", new DateTimeOffset(2026, 11, 14, 9, 0, 0, TimeSpan.Zero), "92:00", "https://media.example/ep-114.mp3"),
    ];

    /// <summary>The progress rows the row-state story shows: <c>ep-117</c> 12 minutes from its end, <c>ep-115</c> watched.</summary>
    public static readonly IReadOnlyList<EpisodeProgressRecord> PodcastEpisodeStateProgress =
    [
        new() { Id = "ep-117", PositionSeconds = 1200, DurationSeconds = 1920 },
        new() { Id = "ep-115", Watched = true },
    ];

    /// <summary>The download record the row-state story shows: <c>ep-116</c>, downloaded.</summary>
    public static readonly IReadOnlyList<EpisodeDownloadRecord> PodcastEpisodeStateDownloads =
    [
        new() { Id = "ep-116", Title = "Ep 116 — Swipe to download", FilePath = "/downloads/ep-116.mp3", SizeBytes = 38_870_000, CompletedUtc = new DateTimeOffset(2026, 11, 29, 8, 0, 0, TimeSpan.Zero) },
    ];

    /// <summary>The 55 episodes the chunked story shows, newest first: the view renders the first fifty and the
    /// "Show more (5 left)" button adds the rest, so a long list stays quick to open and scroll.</summary>
    public static readonly IReadOnlyList<PodcastEpisode> PodcastChunkedEpisodes =
    [
        ..Enumerable.Range(0, 55).Select(i => new PodcastEpisode(
            $"ep-{255 - i}",
            "show-deep-thinking",
            "Deep Thinking",
            $"Ep {255 - i} — The archive deep-dive",
            new DateTimeOffset(2026, 12, 12, 9, 0, 0, TimeSpan.Zero).AddDays(-7 * i),
            "48:00",
            $"https://media.example/ep-{255 - i}.mp3")),
    ];
}
