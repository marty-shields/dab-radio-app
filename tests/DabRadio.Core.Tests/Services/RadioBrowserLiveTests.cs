using System.Text.Json;
using DabRadio.Core.Services;

namespace DabRadio.Core.Tests.Services;

/// <summary>
/// Live probes of the real radio-browser.info API, for debugging stations the app's search never shows.
/// Skipped unless the environment sets DABRADIO_LIVE_RADIO_BROWSER=1; the names to look for come from
/// DABRADIO_LIVE_STATION_TERMS (comma-separated, default "lbc,talksport,talk radio" — talkSPORT is one
/// word, and the station branded talkRADIO is listed as "Talk Radio"). Run with:
/// DABRADIO_LIVE_RADIO_BROWSER=1 dotnet test tests/DabRadio.Core.Tests --filter FullyQualifiedName~RadioBrowserLiveTests
/// </summary>
public class RadioBrowserLiveTests
{
    /// <summary>The list the app fetches, walked page by page as <see cref="RadioBrowserClient"/> does.</summary>
    private const string SearchUrl = "https://de1.api.radio-browser.info/json/stations/search?countrycode=GB&hidebroken=true&order=name";
    private const int PageSize = 1000;

    private static string[] Terms => (Environment.GetEnvironmentVariable("DABRADIO_LIVE_STATION_TERMS") ?? "lbc,talksport,talk radio")
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    [Test]
    public async Task Raw_list_shows_what_radio_browser_returns_for_the_terms()
    {
        RequireLive();

        using var http = NewHttp();
        var rows = await FetchAllPagesAsync(http);
        TestContext.Progress.WriteLine($"{rows.Count} rows in the app's GB list (hidebroken=true, every page)");

        foreach (var term in Terms)
        {
            var matches = rows.Where(row => row.Name?.Contains(term, StringComparison.OrdinalIgnoreCase) == true).ToList();
            TestContext.Progress.WriteLine($"term \"{term}\": {matches.Count} row(s) in the app's list");
            foreach (var row in matches)
            {
                PrintRow(row);
            }

            if (matches.Count > 0)
            {
                continue;
            }

            // Not in the app's list at all: ask the API about the name everywhere, so a station marked
            // broken, listed under another country or missing entirely tells apart.
            var anywhereUrl = $"https://de1.api.radio-browser.info/json/stations/search?name={Uri.EscapeDataString(term)}&order=clickcount&reverse=true&limit=10";
            TestContext.Progress.WriteLine($"  not there; GET {anywhereUrl}");
            var anywhere = await FetchPageAsync(http, anywhereUrl);
            TestContext.Progress.WriteLine($"  {anywhere.Count} row(s) anywhere on radio-browser for \"{term}\"");
            foreach (var row in anywhere)
            {
                PrintRow(row);
            }
        }
    }

    [Test]
    public async Task Client_list_keeps_a_station_for_every_term()
    {
        RequireLive();

        using var client = new RadioBrowserClient();
        var result = await client.SearchAsync();
        var stations = result.Loaded();
        TestContext.Progress.WriteLine($"{stations.Count} stations survive the client's filters");

        foreach (var term in Terms)
        {
            var matches = stations.Where(station => station.Name.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
            TestContext.Progress.WriteLine($"term \"{term}\": {matches.Count} station(s) in the app's search");
            foreach (var station in matches)
            {
                TestContext.Progress.WriteLine($"  {station.StationUuid} | {station.Name} | {station.StreamUrl} | hls={station.Hls} | {station.Bitrate}");
            }
        }

        Assert.Multiple(() =>
        {
            foreach (var term in Terms)
            {
                Assert.That(stations.Any(station => station.Name.Contains(term, StringComparison.OrdinalIgnoreCase)), Is.True,
                    $"no station in the app's list matches \"{term}\"");
            }
        });
    }

    private static HttpClient NewHttp()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd(RadioBrowserClient.UserAgent);
        return http;
    }

    private static async Task<List<RawRow>> FetchAllPagesAsync(HttpClient http)
    {
        var rows = new List<RawRow>();
        for (var offset = 0; ; offset += PageSize)
        {
            var page = await FetchPageAsync(http, $"{SearchUrl}&limit={PageSize}&offset={offset}");
            TestContext.Progress.WriteLine($"GET {SearchUrl}&limit={PageSize}&offset={offset} -> {page.Count} row(s)");
            rows.AddRange(page);
            if (page.Count < PageSize)
            {
                return rows;
            }
        }
    }

    private static async Task<List<RawRow>> FetchPageAsync(HttpClient http, string url)
    {
        using var doc = JsonDocument.Parse(await http.GetStringAsync(url));
        return doc.RootElement.EnumerateArray().Select(Read).ToList();
    }

    private static RawRow Read(JsonElement row)
    {
        static string? Str(JsonElement row, string property) =>
            row.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        static string Number(JsonElement row, string property) =>
            row.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt32().ToString() : "(absent)";

        return new RawRow(
            Str(row, "name"), Str(row, "stationuuid"), Str(row, "countrycode"),
            Number(row, "lastcheckok"), Number(row, "lastchecktime"),
            Str(row, "codec"), Number(row, "bitrate"), Number(row, "hls"), Str(row, "url_resolved"));
    }

    private static void PrintRow(RawRow row) =>
        TestContext.Progress.WriteLine(
            $"  {row.Name} | uuid={row.Uuid} | cc={row.CountryCode} | lastcheckok={row.LastCheckOk} " +
            $"| lastchecktime={row.LastCheckTime} | {row.Codec} {row.Bitrate} hls={row.Hls} | {row.Url}");

    private sealed record RawRow(
        string? Name, string? Uuid, string? CountryCode,
        string LastCheckOk, string LastCheckTime,
        string? Codec, string Bitrate, string Hls, string? Url);

    private static void RequireLive()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("DABRADIO_LIVE_RADIO_BROWSER"), "1", StringComparison.Ordinal))
        {
            Assert.Ignore("set DABRADIO_LIVE_RADIO_BROWSER=1 to run the live radio-browser probes");
        }
    }
}
