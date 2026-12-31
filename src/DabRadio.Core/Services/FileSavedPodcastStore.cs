using System.Text.Json;
using DabRadio.Core.Domain;
using DabRadio.Core.Logging;
using Microsoft.Extensions.Logging;

namespace DabRadio.Core.Services;

/// <summary>
/// Keeps saved shows as JSON in the file the host names. Writes go to a temporary file moved over the old one,
/// so a failed write leaves the previous file whole; a file that cannot be read, or holds another version, yields an
/// empty list, keeps a copy as <c>&lt;name&gt;.bad.json</c> beside it and logs one line.
/// </summary>
public sealed partial class FileSavedPodcastStore : ISavedPodcastStore
{
    /// <summary>The shape this writes; a file of another version is treated as unreadable.</summary>
    private const int Version = 1;

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    private readonly string path;
    private readonly ILogger<FileSavedPodcastStore> logger;
    private IReadOnlyList<PodcastShow>? saved;

    public FileSavedPodcastStore(string path, ILogger<FileSavedPodcastStore> logger)
    {
        this.path = path;
        this.logger = logger;
    }

    public IReadOnlyList<PodcastShow> Saved => Load() ?? [];

    public void Save(PodcastShow show)
    {
        var shows = new List<PodcastShow>(Load() ?? []);
        var index = shows.FindIndex(s => s.Id == show.Id);
        if (index >= 0)
        {
            shows[index] = show;
        }
        else
        {
            shows.Add(show);
        }

        Store(shows);
    }

    public void Remove(PodcastShow show)
    {
        var shows = new List<PodcastShow>(Load() ?? []);
        if (shows.RemoveAll(s => s.Id == show.Id) == 0)
        {
            return; // Nothing saved: no write, and no file appears for a show that was never saved.
        }

        Store(shows);
    }

    /// <summary>The file's shows, or null when the file is missing or could not be read; what it reads it caches.</summary>
    private IReadOnlyList<PodcastShow>? Load()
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
            Log.ReadFailed(logger, file is null ? "the file holds no saved shows" : $"version {file.Version}");
            KeepBadCopy();
            return saved;
        }

        saved = file.Shows ?? [];
        return saved;
    }

    private void Store(IReadOnlyList<PodcastShow> shows)
    {
        var temp = path + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(new SavedFile(Version, shows), Json));
            File.Move(temp, path, overwrite: true);
            saved = shows;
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

    private sealed record SavedFile(int Version, IReadOnlyList<PodcastShow>? Shows);

    private static partial class Log
    {
        [LoggerMessage((int)CoreEvent.PodcastFavouritesReadFailed, LogLevel.Warning, "Saved shows could not be read: {Reason}")]
        public static partial void ReadFailed(ILogger logger, string reason);

        [LoggerMessage((int)CoreEvent.PodcastFavouritesWriteFailed, LogLevel.Warning, "Saved shows could not be written: {Reason}")]
        public static partial void WriteFailed(ILogger logger, string reason);
    }
}
