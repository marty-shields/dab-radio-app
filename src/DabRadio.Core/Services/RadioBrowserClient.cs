using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using DabRadio.Core.Domain;

namespace DabRadio.Core.Services;

/// <summary>Reads the UK station list from radio-browser.info's public API. Logging is the caller's: a failure comes back as <see cref="ReadFailed"/>.</summary>
public sealed partial class RadioBrowserClient : IRadioBrowserClient, IDisposable
{
    /// <summary>Who the request says it is; radio-browser.info asks every client to identify itself.</summary>
    public const string UserAgent = "dabradio/1.0 (https://github.com/marty-shields/dab-radio-app)";

    private static readonly Uri SearchUri = new(
        "https://de1.api.radio-browser.info/json/stations/search?countrycode=GB&hidebroken=true&order=name");

    /// <summary>The API serves the list in pages of this many rows; the app needs every station, so the walk ends only on a short page.</summary>
    private const int PageSize = 1000;

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    // Trailing text that says nothing about which station a stream is: quality tags ("(128k)",
    // "(320kbps)"), transport/region tags ("(Official HLS)", "(UK-HLS-Akamai)", "(UK only)") and
    // descriptive tails after a colon. Brackets holding a place name ("(Leeds)") are two different
    // community stations, so they are not markers and stay separate.
    private const string Marker = @"\d+\s*k(?:bps)?|uk|hls|mp3|aac|only|official|akamai|hq";

    private static readonly Regex MarkerSuffix = new(
        $@"\s*\(\s*(?:{Marker})(?:[\s,–-]*(?:{Marker}))*\s*\)\s*$|\s*:\s.*$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly HttpClient http;

    /// <summary>Builds the client over an HttpClient the app's registration configures; its connection comes
    /// from the shared factory pool.</summary>
    public RadioBrowserClient(HttpClient http)
    {
        this.http = http;
    }

    public RadioBrowserClient()
        : this(new HttpClientHandler())
    {
    }

    internal RadioBrowserClient(HttpMessageHandler handler)
    {
        http = new HttpClient(handler);
        ApplyRequestDefaults(http);
    }

    /// <summary>The request defaults the app's registration and the direct-construction seams share: a stalled
    /// request must fail into the retry path, not hang playback on "Buffering" forever, and the API asks every
    /// client to identify itself.</summary>
    internal static void ApplyRequestDefaults(HttpClient http)
    {
        http.Timeout = HttpRead.RequestTimeout;
        http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
    }

    public void Dispose() => http.Dispose();

    public async Task<ReadResult<IReadOnlyList<Station>>> SearchAsync(CancellationToken cancellationToken = default)
    {
        List<Row> rows = [];
        try
        {
            // One page holds only the first alphabet of stations; without the walk, every station past
            // the last name of a full page is missing from the app.
            for (var offset = 0; ; offset += PageSize)
            {
                var page = await http.GetFromJsonAsync<Row[]>($"{SearchUri}&limit={PageSize}&offset={offset}", Json, cancellationToken);
                if (page is null)
                {
                    return new ReadFailed();
                }

                rows.AddRange(page);
                if (page.Length < PageSize)
                {
                    break;
                }
            }
        }
        catch (Exception e) when (e is HttpRequestException or JsonException)
        {
            return new ReadFailed();
        }

        var stations = rows
            .Where(row => !string.IsNullOrWhiteSpace(row.StationUuid) && !string.IsNullOrWhiteSpace(row.Name) && !string.IsNullOrWhiteSpace(row.UrlResolved))
            .Select(row => new Station(row.StationUuid!, row.Name!.Trim(), row.UrlResolved!, row.Favicon, row.Codec, row.Bitrate, row.Hls == 1))
            // The API lists a station once per stream entry ("BBC Radio 1", "… (128k)", "… (320kbps)"…);
            // the list shows each station once: group by the name without its quality suffix and keep the
            // most usable variant — https before cleartext, then the higher bitrate.
            .GroupBy(DedupKey, StringComparer.OrdinalIgnoreCase)
            .Select(group => group
                .OrderByDescending(station => station.StreamUrl.StartsWith("https:", StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(station => station.Bitrate ?? 0)
                .First() with
            { Name = group.Key })
            .OrderBy(station => station.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new ReadResult<IReadOnlyList<Station>>(stations);
    }

    private static string DedupKey(Station station)
    {
        var name = station.Name.Trim();
        for (var pass = 0; pass < 3; pass++)
        {
            var stripped = MarkerSuffix.Replace(name, string.Empty);
            stripped = string.Join(' ', stripped.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (stripped == name)
            {
                break;
            }

            name = stripped;
        }

        return name;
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
