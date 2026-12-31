using System.Text.Json;
using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using Microsoft.Extensions.Logging;

namespace DabRadio.Core.Services;

/// <summary>
/// Keeps saved stations as JSON in the file the host names. Writes go to a temporary file moved over the old one,
/// so a failed write leaves the previous file whole; a file that cannot be read, or holds another version, yields an
/// empty list, keeps a copy as <c>&lt;name&gt;.bad.json</c> beside it and logs one line.
/// </summary>
public sealed partial class FileSavedStationStore : ISavedStationStore
{
    /// <summary>The shape this writes; a file of another version is treated as unreadable.</summary>
    private const int Version = 1;

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    private readonly string path;
    private readonly ILogger<FileSavedStationStore> logger;
    private IReadOnlyList<Station>? saved;

    public FileSavedStationStore(string path, ILogger<FileSavedStationStore> logger)
    {
        this.path = path;
        this.logger = logger;
    }

    public IReadOnlyList<Station> Saved => Load() ?? [];

    public void Save(Station station)
    {
        var stations = new List<Station>(Load() ?? []);
        var index = stations.FindIndex(s => s.StationUuid == station.StationUuid);
        if (index >= 0)
        {
            stations[index] = station;
        }
        else
        {
            stations.Add(station);
        }

        Store(stations);
    }

    public void Remove(Station station)
    {
        var stations = new List<Station>(Load() ?? []);
        if (stations.RemoveAll(s => s.StationUuid == station.StationUuid) == 0)
        {
            return; // Nothing saved: no write, and no file appears for a station that was never saved.
        }

        Store(stations);
    }

    /// <summary>The file's stations, or null when the file is missing or could not be read; what it reads it caches.</summary>
    private IReadOnlyList<Station>? Load()
    {
        if (saved is not null)
        {
            return saved;
        }

        saved = [];
        if (!File.Exists(path))
        {
            return saved; // A fresh install: no file, nothing saved, nothing wrong.
        }

        SavedFile? file;
        try
        {
            file = JsonSerializer.Deserialize<SavedFile>(File.ReadAllText(path), Json);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            Log.ReadFailed(logger, e.Message);
            KeepBadCopy();
            return saved;
        }

        if (file is null || file.Version != Version)
        {
            Log.ReadFailed(logger, file is null ? "the file holds no saved stations" : $"version {file.Version}");
            KeepBadCopy();
            return saved;
        }

        saved = file.Stations ?? [];
        return saved;
    }

    private void Store(IReadOnlyList<Station> stations)
    {
        var temp = path + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(new SavedFile(Version, stations), Json));
            File.Move(temp, path, overwrite: true);
            saved = stations;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.WriteFailed(logger, e.Message);
        }
    }

    /// <summary>Keeps what could not be read as <c>&lt;name&gt;.bad.json</c> beside the file; a diagnostic aid, so best effort.</summary>
    private void KeepBadCopy()
    {
        try
        {
            var bad = Path.Combine(Path.GetDirectoryName(path) ?? ".", Path.GetFileNameWithoutExtension(path) + ".bad.json");
            File.Copy(path, bad, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The read failure is already logged; failing to keep the copy must not add a second one.
        }
    }

    private sealed record SavedFile(int Version, IReadOnlyList<Station>? Stations);

    private static partial class Log
    {
        [LoggerMessage((int)CoreEvent.FavouritesReadFailed, LogLevel.Warning, "Saved stations could not be read: {Reason}")]
        public static partial void ReadFailed(ILogger logger, string reason);

        [LoggerMessage((int)CoreEvent.FavouritesWriteFailed, LogLevel.Warning, "Saved stations could not be written: {Reason}")]
        public static partial void WriteFailed(ILogger logger, string reason);
    }
}
