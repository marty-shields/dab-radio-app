using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using DabRadio.Core.Domain;

namespace DabRadio.Core.Services;

/// <summary>Reads episodes from a show's RSS feed with <see cref="XDocument"/>. Logging is the caller's: a failure comes back as <see cref="ReadFailed"/>.</summary>
public sealed partial class RssPodcastFeedClient : IPodcastFeedClient, IDisposable
{
    private readonly HttpClient http;

    public RssPodcastFeedClient()
        : this(new HttpClientHandler())
    {
    }

    internal RssPodcastFeedClient(HttpMessageHandler handler)
    {
        http = new HttpClient(handler);
        http.Timeout = TimeSpan.FromSeconds(15);
    }

    /// <summary>Releases the client's HTTP connection.</summary>
    public void Dispose() => http.Dispose();

    public async Task<ReadResult<IReadOnlyList<PodcastEpisode>>> LoadAsync(PodcastShow show, CancellationToken cancellationToken = default)
    {
        if (!HttpRead.IsHttpUrl(show.FeedUrl))
        {
            return new ReadFailed("The show's feed url is not http or https");
        }

        XDocument? document;
        try
        {
            using var response = await http.GetAsync(show.FeedUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            var body = await HttpRead.ReadAsStringAsync(response, cancellationToken);
            document = body is null ? null : XDocument.Parse(body, LoadOptions.None);
        }
        catch (Exception e) when (e is HttpRequestException or XmlException)
        {
            return new ReadFailed();
        }

        if (document is null)
        {
            return new ReadFailed();
        }

        var items = document.Root?.Element("channel")?.Elements("item") ?? [];
        var episodes = new List<PodcastEpisode>();
        foreach (var item in items)
        {
            var episode = ToEpisode(item, show);
            if (episode is not null)
            {
                episodes.Add(episode);
            }
        }

        return new ReadResult<IReadOnlyList<PodcastEpisode>>(episodes);
    }

    /// <summary>The item as an episode, or null when it has no title or no http(s) enclosure to play.</summary>
    private static PodcastEpisode? ToEpisode(XElement item, PodcastShow show)
    {
        var title = Value(item, "title");
        var enclosure = item.Element("enclosure")?.Attribute("url")?.Value; // The url is an attribute, not an element.
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(enclosure))
        {
            return null;
        }

        enclosure = enclosure.Trim();

        if (!HttpRead.IsHttpUrl(enclosure))
        {
            return null;
        }

        DateTimeOffset? published = null;
        if (DateTimeOffset.TryParse(Value(item, "pubDate"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            published = date;
        }

        // Matched by local name: feeds put it in the itunes namespace, but not all do.
        var duration = item.Elements().FirstOrDefault(e => e.Name.LocalName == "duration")?.Value;
        return new PodcastEpisode(
            Value(item, "guid") is { Length: > 0 } guid ? guid : enclosure,
            show.Id,
            show.Name,
            title,
            published,
            string.IsNullOrWhiteSpace(duration) ? null : duration.Trim(),
            enclosure);
    }

    private static string? Value(XElement? element, string name)
    {
        var value = element?.Element(name)?.Value;
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
