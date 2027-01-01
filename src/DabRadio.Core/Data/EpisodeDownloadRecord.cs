using SQLite;

namespace DabRadio.Core.Data;

/// <summary>One downloaded episode: where its file lives and when the download finished. A record exists only for
/// complete downloads; the queue of not-yet-downloaded episodes is in memory only and never reaches disk.</summary>
public sealed class EpisodeDownloadRecord
{
    /// <summary>The episode's id; one row per download.</summary>
    [PrimaryKey]
    public string Id { get; set; } = "";

    /// <summary>The episode's title, kept so the eviction snackbar can name it without the feed.</summary>
    public string Title { get; set; } = "";

    /// <summary>Absolute path of the downloaded file under the downloads directory.</summary>
    public string FilePath { get; set; } = "";

    /// <summary>The file's size in bytes, as the download finished it.</summary>
    public long SizeBytes { get; set; }

    /// <summary>When the download finished (UTC); the cap's eviction removes the oldest record first.</summary>
    public DateTimeOffset CompletedUtc { get; set; }
}
