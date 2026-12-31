namespace DabRadio.Core.Domain;

/// <summary>A podcast show as the iTunes search lists it: identity, feed for its episodes, and the details shown under its name.</summary>
public sealed record PodcastShow(
    string Id,
    string FeedUrl,
    string Name,
    string? Author,
    string? ArtworkUrl);
