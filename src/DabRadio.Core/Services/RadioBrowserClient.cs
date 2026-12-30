using System.Text.Json;
using System.Text.Json.Serialization;
using DabRadio.Core.Domain;

namespace DabRadio.Core.Services;

/// <summary>Reads the UK station list from radio-browser.info's public API. Logging is the caller's: a failure comes back as <see cref="ReadFailed"/>.</summary>
public sealed partial class RadioBrowserClient : IRadioBrowserClient, IDisposable
{
    /// <summary>Who the request says it is; radio-browser.info asks every client to identify itself.</summary>
    public const string UserAgent = "dabradio/1.0 (https://github.com/marty-shields/dab-radio-app)";

    private static readonly Uri SearchUri = new(
        "https://de1.api.radio-browser.info/json/stations/search?countrycode=GB&hidebroken=true&order=name");

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private readonly HttpClient http;

    public RadioBrowserClient()
        : this(new HttpClientHandler())
    {
    }

    internal RadioBrowserClient(HttpMessageHandler handler)
    {
        http = new HttpClient(handler);
        // A stalled request must fail into the retry path, not hang playback on "Buffering" forever.
        http.Timeout = TimeSpan.FromSeconds(15);
        http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
    }

    /// <summary>Releases the client's HTTP connection.</summary>
    public void Dispose() => http.Dispose();

    public async Task<ReadResult<IReadOnlyList<Station>>> SearchAsync(CancellationToken cancellationToken = default)
    {
        Row[]? rows;
        try
        {
            rows = await http.GetFromJsonAsync<Row[]>(SearchUri, Json, cancellationToken);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException)
        {
            return new ReadFailed();
        }

        if (rows is null)
        {
            return new ReadFailed();
        }

        var stations = rows
            .Where(row => !string.IsNullOrWhiteSpace(row.StationUuid) && !string.IsNullOrWhiteSpace(row.Name) && !string.IsNullOrWhiteSpace(row.UrlResolved))
            .Select(row => new Station(row.StationUuid!, row.Name!.Trim(), row.UrlResolved!, row.Favicon, row.Codec, row.Bitrate, row.Hls == 1))
            // The API lists a station once per stream entry; the list shows each name once.
            .DistinctBy(station => station.Name, StringComparer.OrdinalIgnoreCase)
            .OrderBy(station => station.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new ReadResult<IReadOnlyList<Station>>(stations);
    }

    public async Task<ReadResult<string>> ResolveStreamAsync(Station station, CancellationToken cancellationToken = default)
    {
        var uri = new Uri($"https://all.api.radio-browser.info/json/url/{Uri.EscapeDataString(station.StationUuid)}");
        try
        {
            var body = await http.GetStringAsync(uri, cancellationToken);
            if (string.IsNullOrWhiteSpace(body))
            {
                return new ReadFailed("Empty response");
            }

            // The endpoint answers with a JSON envelope carrying the stream URL, not the URL alone.
            using var doc = JsonDocument.Parse(body);
            if (!doc.RootElement.TryGetProperty("url", out var urlElement) || urlElement.ValueKind != JsonValueKind.String)
            {
                var message = doc.RootElement.TryGetProperty("message", out var messageElement) ? messageElement.GetString() : null;
                return new ReadFailed(string.IsNullOrWhiteSpace(message) ? "No stream URL in response" : message);
            }

            var trimmed = (urlElement.GetString() ?? "").Trim();
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed) || parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps)
            {
                return new ReadFailed("Invalid URL scheme");
            }
            if (string.IsNullOrEmpty(parsed.Host))
            {
                return new ReadFailed("Invalid URL host");
            }
            return new ReadResult<string>(trimmed);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException)
        {
            return new ReadFailed(e.Message);
        }
    }

    private sealed record Row(
        [property: JsonPropertyName("stationuuid")] string? StationUuid,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("url_resolved")] string? UrlResolved,
        [property: JsonPropertyName("favicon")] string? Favicon,
        [property: JsonPropertyName("codec")] string? Codec,
        [property: JsonPropertyName("bitrate")] int? Bitrate,
        [property: JsonPropertyName("hls")] int? Hls);
}
