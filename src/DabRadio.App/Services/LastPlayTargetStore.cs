using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.App.Services;

/// <summary>
/// Keeps the last play target in MAUI preferences, so a session recreated after process death can restore it
/// paused. The podcast tab's cold start reads <c>IEpisodeProgressStore</c> instead; this store is only the
/// session's resumption source.
/// </summary>
public sealed class LastPlayTargetStore
{
    private const string Key = "last-play-target";

    /// <summary>The saved target, or null when none is saved or the saved text can't be read.</summary>
    public LastPlayTarget? Load() => LastPlayTargetCodec.Load(Preferences.Get(Key, string.Empty));

    public void Save(Station station) => Preferences.Set(Key, LastPlayTargetCodec.Save(station));

    public void Save(PodcastEpisode episode, string? playbackUrl, string? artworkUrl) => Preferences.Set(Key, LastPlayTargetCodec.Save(episode, playbackUrl, artworkUrl));
}
