using System.Security.Cryptography;
using System.Text;

namespace DabRadio.Core.Services;

/// <summary>
/// The show artwork and station favicons a media notification shows, fetched best-effort: any failure — a
/// bad or non-http url, a timeout, a body over the cap, a cancelled token — returns null, so playback
/// carries on without artwork. Completed downloads are cached on disk keyed by url, so a session restored
/// after process death can present the art again without refetching it.
/// </summary>
public sealed class NotificationArtwork : IDisposable
{
    /// <summary>Show artwork and favicons are a few hundred KB at most; past this the response is not the art we asked for.</summary>
    private const int MaxArtworkBytes = 2 * 1024 * 1024;

    /// <summary>Artwork arrives or the notification simply carries no art; ten seconds covers a slow image without outlasting the play.</summary>
    public static readonly TimeSpan DownloadTimeout = TimeSpan.FromSeconds(10);

    /// <summary>The named client the app's registration configures; the factory pool resolves it by this name.</summary>
    public const string HttpClientName = "notification-artwork";

    private readonly string cacheDirectory;
    private readonly HttpClient http;

    /// <summary>Builds the artwork fetcher over an HttpClient the app's registration configures; its connection
    /// comes from the shared factory pool.</summary>
    public NotificationArtwork(HttpClient http, string cacheDirectory)
    {
        this.http = http;
        this.cacheDirectory = cacheDirectory;
    }

    /// <param name="handler">The download transport; tests swap in a fake, the app uses the default handler.</param>
    internal NotificationArtwork(HttpMessageHandler handler, string cacheDirectory)
        : this(new HttpClient(handler), cacheDirectory)
    {
        http.Timeout = DownloadTimeout;
    }

    /// <summary>The cached artwork bytes for the url, or null when nothing is cached or the cache can't be read.</summary>
    public byte[]? LoadCached(string? url)
    {
        if (url is not { Length: > 0 })
        {
            return null;
        }

        try
        {
            var path = CachePath(url);
            return File.Exists(path) ? File.ReadAllBytes(path) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The artwork at the url — the cache first, else a download capped at <see cref="MaxArtworkBytes"/> —
    /// or null on any failure, including a cancelled <paramref name="cancellationToken"/>.</summary>
    public async Task<byte[]?> LoadAsync(string? url, CancellationToken cancellationToken)
    {
        if (!HttpRead.IsHttpUrl(url))
        {
            return null;
        }

        var cached = LoadCached(url);
        if (cached is not null)
        {
            return cached;
        }

        try
        {
            await using var stream = await http.GetStreamAsync(new Uri(url), cancellationToken);
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
            {
                if (buffer.Length + read > MaxArtworkBytes)
                {
                    return null;
                }

                buffer.Write(chunk, 0, read);
            }

            if (buffer.Length == 0)
            {
                return null;
            }

            var bytes = buffer.ToArray();
            Cache(bytes, url);
            return bytes;
        }
        catch (Exception)
        {
            // Offline, a dead host, a cancelled token: the notification carries on without artwork.
            return null;
        }
    }

    /// <summary>The cache file for the url: its sha256 hex, so any url — long or with path characters — maps to one safe name.</summary>
    private string CachePath(string url) =>
        Path.Combine(cacheDirectory, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(url))));

    private void Cache(byte[] bytes, string url)
    {
        try
        {
            Directory.CreateDirectory(cacheDirectory);
            var path = CachePath(url);
            var temp = $"{path}.{Guid.NewGuid():N}.tmp";
            File.WriteAllBytes(temp, bytes);
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception)
        {
            // The cache is best-effort: a full or locked disk just means the next play refetches.
        }
    }

    public void Dispose() => http.Dispose();
}
