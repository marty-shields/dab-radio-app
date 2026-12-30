namespace DabRadio.Core.Domain;

/// <summary>A radio station as radio-browser.info lists it: identity, stream and the details shown under its name.</summary>
public sealed record Station(
    string StationUuid,
    string Name,
    string StreamUrl,
    string? Favicon,
    string? Codec,
    int? Bitrate,
    bool Hls)
{
    /// <summary>Stream details for the list and the now-playing card: transport and bitrate, e.g. "HLS · 128 kbps"; null when neither is known.</summary>
    public string? Details
    {
        get
        {
            var parts = new List<string>(2);
            var transport = Hls ? "HLS" : Codec;
            if (!string.IsNullOrEmpty(transport))
            {
                parts.Add(transport);
            }

            if (Bitrate is > 0)
            {
                parts.Add($"{Bitrate} kbps");
            }

            return parts.Count == 0 ? null : string.Join(" · ", parts);
        }
    }
}
