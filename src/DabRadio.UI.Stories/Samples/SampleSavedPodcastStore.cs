using DabRadio.Core.Domain;
using DabRadio.Core.Services;

namespace DabRadio.UI.Stories.Samples;

/// <summary>An in-memory saved-podcast store that starts empty; the stories pass their own values as parameters.</summary>
public sealed class SampleSavedPodcastStore : ISavedPodcastStore
{
    private readonly List<PodcastShow> saved = [];

    public IReadOnlyList<PodcastShow> Saved => saved;

    public void Save(PodcastShow show)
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
    }

    public void Remove(PodcastShow show) => saved.RemoveAll(s => s.Id == show.Id);
}
