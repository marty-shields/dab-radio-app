using DabRadio.Core.Domain;
using SQLite;

namespace DabRadio.Core.Data;

/// <summary>A saved podcast show row: a full snapshot of the show fields at the moment it was saved.</summary>
public sealed class SavedPodcastShowRecord
{
    /// <summary>The show's iTunes id; one row per id.</summary>
    [PrimaryKey]
    public string Id { get; set; } = "";

    public string FeedUrl { get; set; } = "";

    public string Name { get; set; } = "";

    public string? Author { get; set; }

    public string? ArtworkUrl { get; set; }

    internal static SavedPodcastShowRecord From(PodcastShow show) => new()
    {
        Id = show.Id,
        FeedUrl = show.FeedUrl,
        Name = show.Name,
        Author = show.Author,
        ArtworkUrl = show.ArtworkUrl,
    };

    public PodcastShow ToShow() => new(Id, FeedUrl, Name, Author, ArtworkUrl);
}
