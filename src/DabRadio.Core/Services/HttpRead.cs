using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace DabRadio.Core.Services;

/// <summary>Guards shared by the HTTP readers: a byte cap on response bodies, an http(s)-only url check and the stalled-request timeout.</summary>
public static class HttpRead
{
    /// <summary>An iTunes search page or a podcast RSS feed is far below this; past it the response is not what we asked for.</summary>
    internal const int MaxBodyBytes = 10 * 1024 * 1024;

    /// <summary>The stalled-request timeout the HTTP readers' registrations and direct-construction seams share:
    /// a stall fails into the caller's retry path instead of hanging it on a half-open request.</summary>
    internal static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);

    /// <summary>Absolute and http or https, case-normalised by <see cref="Uri"/>; false for null, empty or whitespace.</summary>
    public static bool IsHttpUrl([NotNullWhen(true)] string? url) =>
        !string.IsNullOrWhiteSpace(url) && Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    /// <summary>Reads the body up to the cap; null when it exceeds the cap, so the caller fails the read instead of buffering it whole.</summary>
    internal static async Task<string?> ReadAsStringAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxBodyBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }
}
