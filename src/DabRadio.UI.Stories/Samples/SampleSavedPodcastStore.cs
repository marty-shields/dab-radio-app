using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.UI.Stories.Samples;

/// <summary>An in-memory saved-podcast store that starts empty; the stories pass their own values as parameters.</summary>
public sealed class SampleSavedPodcastStore : ISavedPodcastStore
{
    private readonly List<PodcastShow> saved = [];

    public Task<IReadOnlyList<PodcastShow>> GetSavedAsync() => Task.FromResult<IReadOnlyList<PodcastShow>>(saved);

    public Task SaveAsync(PodcastShow show)
    {
        var index = saved.FindIndex(s => s.Id == show.Id);
        if (index >= 0)
        {
            saved[index] = show;
        }
        else
        {
            saved.Add(show);
        }
        return Task.CompletedTask;
    }

    public Task RemoveAsync(PodcastShow show)
    {
        saved.RemoveAll(s => s.Id == show.Id);
        return Task.CompletedTask;
    }
}
