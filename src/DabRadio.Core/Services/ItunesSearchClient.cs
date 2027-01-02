using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using DabRadio.Core.Domain;

namespace DabRadio.Core.Services;

/// <summary>Reads podcast shows from iTunes' public search API (no key). Logging is the caller's: a failure comes back as <see cref="ReadFailed"/>.</summary>
public sealed partial class ItunesSearchClient : IPodcastSearchClient, IDisposable
{
    private const string SearchBase = "https://itunes.apple.com/search";
    private const string LookupBase = "https://itunes.apple.com/lookup";

    /// <summary>iTunes serves up to 200 results a page; 25 is one screen of rows.</summary>
    private const int ResultLimit = 25;

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private readonly HttpClient http;

    /// <summary>Builds the client over an HttpClient the app's registration configures; its connection comes
    /// from the shared factory pool.</summary>
    public ItunesSearchClient(HttpClient http)
    {
        this.http = http;
    }

    public ItunesSearchClient()
        : this(new HttpClientHandler())
    {
    }

    internal ItunesSearchClient(HttpMessageHandler handler)
    {
        http = new HttpClient(handler);
        http.Timeout = HttpRead.RequestTimeout;
    }

    public void Dispose() => http.Dispose();

    public async Task<ReadResult<IReadOnlyList<PodcastShow>>> SearchAsync(string term, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(term))
        {
            return new ReadResult<IReadOnlyList<PodcastShow>>([]);
        }

        var uri = $"{SearchBase}?term={Uri.EscapeDataString(term.Trim())}&media=podcast&limit={ResultLimit}";
        var results = await GetAsync(uri, cancellationToken);
        if (results is null)
        {
            return new ReadFailed();
        }

        var shows = ToShows(results.Rows);
        return new ReadResult<IReadOnlyList<PodcastShow>>(shows);
    }

    public async Task<ReadResult<PodcastShow>> GetShowAsync(string showId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(showId))
        {
            return new ReadFailed("No show id");
        }

        var results = await GetAsync($"{LookupBase}?id={Uri.EscapeDataString(showId.Trim())}", cancellationToken);
        List<PodcastShow> shows = results is null ? [] : ToShows(results.Rows);
        return shows.Count == 0 ? new ReadFailed("iTunes found no such podcast") : new ReadResult<PodcastShow>(shows[0]);
    }

    private async Task<Results?> GetAsync(string uri, CancellationToken cancellationToken)
    {
        Results? results;
        try
        {
            using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            var body = await HttpRead.ReadAsStringAsync(response, cancellationToken);
            results = body is null ? null : JsonSerializer.Deserialize<Results>(body, Json);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException)
        {
            return null;
        }

        return results;
    }

    private static List<PodcastShow> ToShows(IReadOnlyList<Row>? rows)
    {
        if (rows is null)
        {
            return [];
        }

        return rows
            .Where(row => !string.IsNullOrWhiteSpace(row.Id) && !string.IsNullOrWhiteSpace(row.Name) && HttpRead.IsHttpUrl(row.FeedUrl))
            .Select(row => new PodcastShow(row.Id!, row.FeedUrl!.Trim(), row.Name!.Trim(), row.Author, row.ArtworkUrl))
            .ToList();
    }

    private sealed record Results(
        [property: JsonPropertyName("results")] IReadOnlyList<Row>? Rows);

    private sealed record Row(
        [property: JsonPropertyName("collectionId"), JsonConverter(typeof(TextOrNumberConverter))] string? Id,
        [property: JsonPropertyName("collectionName")] string? Name,
        [property: JsonPropertyName("artistName")] string? Author,
        [property: JsonPropertyName("feedUrl")] string? FeedUrl,
        [property: JsonPropertyName("artworkUrl600")] string? ArtworkUrl);

    /// <summary>iTunes sends collectionId as a JSON number; reads either token as text so a number does not fail the whole search.</summary>
    private sealed class TextOrNumberConverter : JsonConverter<string?>
    {
        public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.TokenType switch
            {
                JsonTokenType.String => reader.GetString(),
                JsonTokenType.Number => reader.TryGetInt64(out var whole)
                    ? whole.ToString(CultureInfo.InvariantCulture)
                    : reader.GetDouble().ToString("R", CultureInfo.InvariantCulture),
                JsonTokenType.Null => null,
                _ => throw new JsonException($"Expected a string or number, found {reader.TokenType}"),
            };

        public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
        {
            if (value is null)
            {
                writer.WriteNullValue();
            }
            else
            {
                writer.WriteStringValue(value);
            }
        }
    }
}
