using DabRadio.Core.Data;
using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.UI.Tests;

/// <summary>A download store the test controls: rows a test seeds, reads served from them, and writes recorded.
/// <see cref="RemoveAsync"/> mirrors the real store — the row goes at once; <see cref="ResolvePlaybackUrlAsync"/>
/// serves the row's file path while the row exists and the episode's enclosure otherwise.</summary>
public sealed class FakeEpisodeDownloadStore : IEpisodeDownloadStore
{
    /// <summary>The rows the reads serve; a test seeds one per download it cares about.</summary>
    public List<EpisodeDownloadRecord> Rows { get; } = [];

    /// <summary>The saves the pages asked for, in order.</summary>
    public List<EpisodeDownloadRecord> Saved { get; } = [];

    /// <summary>The ids removed, in order.</summary>
    public List<string> Removed { get; } = [];

    /// <summary>How many times <see cref="AllAsync"/> served a read; a page that re-reads on every downloader
    /// tick instead of only where a record changes shows up here.</summary>
    public int AllReads { get; private set; }

    /// <summary>Adds a row for an episode, as if its download had completed; the test can then remove it again.</summary>
    public EpisodeDownloadRecord Seed(PodcastEpisode episode, string filePath = "/downloads/episode.mp3", long sizeBytes = 1024)
    {
        var row = new EpisodeDownloadRecord
        {
            Id = episode.Id,
            Title = episode.Title,
            FilePath = filePath,
            SizeBytes = sizeBytes,
            CompletedUtc = DateTimeOffset.UtcNow,
        };
        Rows.Add(row);
        return row;
    }

    public Task<EpisodeDownloadRecord?> GetAsync(string id) => Task.FromResult(Rows.FirstOrDefault(r => r.Id == id));

    public Task<IReadOnlyList<EpisodeDownloadRecord>> AllAsync()
    {
        AllReads++;
        return Task.FromResult<IReadOnlyList<EpisodeDownloadRecord>>(Rows.ToList()); // A copy, as SQLite's fresh read serves one.
    }

    public Task SaveAsync(EpisodeDownloadRecord record)
    {
        Saved.Add(record);
        var index = Rows.FindIndex(r => r.Id == record.Id);
        if (index >= 0)
        {
            Rows[index] = record;
        }
        else
        {
            Rows.Add(record);
        }

        return Task.CompletedTask;
    }

    public Task RemoveAsync(string id)
    {
        Removed.Add(id);
        Rows.RemoveAll(r => r.Id == id);
        return Task.CompletedTask;
    }

    public Task<string> ResolvePlaybackUrlAsync(PodcastEpisode episode)
    {
        var row = Rows.FirstOrDefault(r => r.Id == episode.Id);
        return Task.FromResult(row?.FilePath ?? episode.EnclosureUrl);
    }
}
