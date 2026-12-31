using DabRadio.Core.Domain;
using SQLite;

namespace DabRadio.Core.Data;

/// <summary>A saved station row: a full snapshot of the station fields at the moment it was saved.</summary>
public sealed class SavedStationRecord
{
    /// <summary>The station's uuid; one row per uuid.</summary>
    [PrimaryKey]
    public string StationUuid { get; set; } = "";

    public string Name { get; set; } = "";

    public string StreamUrl { get; set; } = "";

    public string? Favicon { get; set; }

    public string? Codec { get; set; }

    public int? Bitrate { get; set; }

    public bool Hls { get; set; }

    internal static SavedStationRecord From(Station station) => new()
    {
        StationUuid = station.StationUuid,
        Name = station.Name,
        StreamUrl = station.StreamUrl,
        Favicon = station.Favicon,
        Codec = station.Codec,
        Bitrate = station.Bitrate,
        Hls = station.Hls,
    };

    public Station ToStation() => new(StationUuid, Name, StreamUrl, Favicon, Codec, Bitrate, Hls);
}
