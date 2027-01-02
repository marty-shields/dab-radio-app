using AngleSharp.Dom;
using DabRadio.Core.Domain;
using DabRadio.Core.Services;
using DabRadio.UI.Screens;
using DabRadio.UI.Stories;
using DabRadio.UI.Stories.Samples;
using Shields.UI.Components.Lists;
using Shields.UI.Theme;

namespace DabRadio.UI.Tests.Stories;

/// <summary>A screen state: its stories section and story name, and how to render it.</summary>
/// <param name="Section">Stories title after <see cref="StoryTitles.Prefix"/>, e.g. "Screens/Home".</param>
/// <param name="Name">Story name.</param>
/// <param name="Render">Renders the state with every callback set and returns its elements.</param>
public sealed record ScreenState(string Section, string Name, Func<BunitContext, IReadOnlyList<IElement>> Render)
{
    public override string ToString() => $"{StoryTitles.Prefix}/{Section}/{Name}";
}

/// <summary>Every screen state that has a story, in story order. Renders mirror the stories, with every callback set.</summary>
public static class ScreenStates
{
    public static IReadOnlyList<ScreenState> All { get; } =
    [
        new("Screens/Home", "Idle", c => Home(c, null, PlayerState.Stopped)),
        new("Screens/Home", "Playing", c => Home(c, SampleData.Stations[0], PlayerState.Playing)),
        new("Screens/Home", "Paused", c => Home(c, SampleData.Stations[0], PlayerState.Stopped)),
        new("Screens/Home", "Buffering", c => Home(c, SampleData.Stations[0], PlayerState.Buffering)),
        new("Screens/Home", "Failed", c => Home(c, SampleData.Stations[0], PlayerState.Failed)),
        new("Screens/Home", "Saved", c => Home(c, SampleData.Stations[0], PlayerState.Playing, isFavourite: true)),
        new("Screens/Home", "Favourites", c => Home(c, SampleData.Stations[0], PlayerState.Playing, favourites: Favourites)),

        new("Screens/Stations", "Alphabetical", c => Stations(c, SampleData.Stations, "")),
        new("Screens/Stations", "Favourites", c => Stations(c, SampleData.Stations, "", saved: Favourites)),
        new("Screens/Stations", "Searching", c => Stations(c, SampleData.Stations, "ra")),
        new("Screens/Stations", "No matches", c => Stations(c, SampleData.Stations, "zzz")),
        new("Screens/Stations", "Loading", c => Stations(c, [], "", loading: true)),
        new("Screens/Stations", "Load failed", c => Stations(c, [], "", failed: true)),
        new("Screens/Stations", "Empty", c => Stations(c, [], "")),

        new("Screens/Podcasts", "Playing", c => Podcasts(c, SampleData.PodcastEpisodes[0], PlayerState.Playing, favourites: SampleData.PodcastShows)),
        new("Screens/Podcasts", "Empty", c => Podcasts(c, null, PlayerState.Stopped)),

        new("Screens/PodcastSearch", "Results", c => PodcastSearch(c, SampleData.PodcastShows, "software", favourites: PodcastFavourites)),
        new("Screens/PodcastSearch", "Zero matches", c => PodcastSearch(c, [], "zzz")),
        new("Screens/PodcastSearch", "Load failed", c => PodcastSearch(c, [], "software", failed: true)),

        new("Screens/PodcastEpisodes", "Loaded", c => PodcastEpisodeStates(c, open: false, isFavourite: true)),
        new("Screens/PodcastEpisodes", "Swiped", c => PodcastEpisodeStates(c, open: true)),
        new("Screens/PodcastEpisodes", "Chunked", c => PodcastEpisodes(c, SampleData.PodcastStateShow, SampleData.PodcastChunkedEpisodes)),
        new("Screens/PodcastEpisodes", "Load failed", c => PodcastEpisodes(c, SampleData.PodcastShows[0], [], failed: true)),

        new("Screens/Settings", "System", c => Settings(c, ThemePreference.System)),
        new("Screens/Settings", "Light", c => Settings(c, ThemePreference.Light)),
        new("Screens/Settings", "Dark", c => Settings(c, ThemePreference.Dark)),
    ];

    /// <summary>The two stations the Home and Stations "Favourites" stories save, in save order; the views show them alphabetically.</summary>
    private static readonly IReadOnlyList<Station> Favourites =
    [
        SampleData.Stations.First(s => s.StationUuid == "uuid-capital"),
        SampleData.Stations.First(s => s.StationUuid == "uuid-bbc-6"),
    ];

    /// <summary>The two shows the PodcastSearch "Results" story's Favourites group leads with, in save order.</summary>
    private static readonly IReadOnlyList<PodcastShow> PodcastFavourites =
    [
        SampleData.PodcastShows.First(s => s.Id == "show-unscripted"),
        SampleData.PodcastShows.First(s => s.Id == "show-daily-build"),
    ];

    private static IReadOnlyList<IElement> Home(
        BunitContext context, Station? station, PlayerState state, bool isFavourite = false, IReadOnlyList<Station>? favourites = null) =>
        context.Render<HomeView>(p => p
            .Add(x => x.Station, station)
            .Add(x => x.State, state)
            .Add(x => x.IsFavourite, isFavourite)
            .Add(x => x.Favourites, favourites ?? [])
            .Add(x => x.ErrorReason, state == PlayerState.Failed ? "Stream unavailable" : null)
            .Add(x => x.OnPlay, (Station _) => { })
            .Add(x => x.OnStop, () => { })
            .Add(x => x.OnPrevious, () => { })
            .Add(x => x.OnNext, () => { })
            .Add(x => x.OnOpenSettings, () => { })
            .Add(x => x.OnToggleFavourite, () => { })
            .Add(x => x.OnOpenStation, (Station _) => { })
            .Add(x => x.OnNavigate, (_) => { })
            .Add(x => x.OnAdd, () => { })).FindAll("*");

    private static IReadOnlyList<IElement> Stations(
        BunitContext context, IReadOnlyList<Station> stations, string search,
        IReadOnlyList<Station>? saved = null, bool loading = false, bool failed = false) =>
        context.Render<StationsView>(p => p
            .Add(x => x.Stations, stations)
            .Add(x => x.Saved, saved ?? [])
            .Add(x => x.Search, search)
            .Add(x => x.Loading, loading)
            .Add(x => x.Failed, failed)
            .Add(x => x.OnSearchChanged, (string _) => { })
            .Add(x => x.OnRetry, () => { })
            .Add(x => x.OnRefresh, () => { })
            .Add(x => x.OnBack, () => { })
            .Add(x => x.OnPick, (Station _) => { })).FindAll("*");

    private static IReadOnlyList<IElement> Podcasts(
        BunitContext context, PodcastEpisode? episode, PlayerState state, IReadOnlyList<PodcastShow>? favourites = null) =>
        context.Render<PodcastView>(p => p
            .Add(x => x.Episode, episode)
            .Add(x => x.State, state)
            .Add(x => x.ErrorReason, state == PlayerState.Failed ? "Stream unavailable" : null)
            .Add(x => x.Favourites, favourites ?? [])
            .Add(x => x.OnPlay, (PodcastEpisode _) => { })
            .Add(x => x.OnStop, () => { })
            .Add(x => x.OnNavigate, (_) => { })
            .Add(x => x.OnAdd, () => { })
            .Add(x => x.OnOpenShow, (PodcastShow _) => { })
            .Add(x => x.OnOpenSettings, () => { })).FindAll("*");

    private static IReadOnlyList<IElement> PodcastSearch(
        BunitContext context, IReadOnlyList<PodcastShow> results, string search,
        IReadOnlyList<PodcastShow>? favourites = null, bool failed = false) =>
        context.Render<PodcastSearchView>(p => p
            .Add(x => x.Favourites, favourites ?? [])
            .Add(x => x.Results, results)
            .Add(x => x.Search, search)
            .Add(x => x.Failed, failed)
            .Add(x => x.OnSearchChanged, (string _) => { })
            .Add(x => x.OnSearchSubmitted, () => { })
            .Add(x => x.OnRetry, () => { })
            .Add(x => x.OnBack, () => { })
            .Add(x => x.OnPick, (PodcastShow _) => { })).FindAll("*");

    private static IReadOnlyList<IElement> PodcastEpisodes(
        BunitContext context, PodcastShow? show, IReadOnlyList<PodcastEpisode> episodes, bool failed = false) =>
        context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, show)
            .Add(x => x.Episodes, episodes)
            .Add(x => x.Failed, failed)
            .Add(x => x.OnBack, () => { })
            .Add(x => x.OnRetry, () => { })
            .Add(x => x.OnPick, (PodcastEpisode _) => { })
            .Add(x => x.OnToggleFavourite, () => { })).FindAll("*");

    /// <summary>The six row states at rest, as the story shows them; <paramref name="open"/> opens every row the
    /// way a drag would, so the swiped state's markup is what the test checks.</summary>
    private static IReadOnlyList<IElement> PodcastEpisodeStates(BunitContext context, bool open, bool isFavourite = false)
    {
        var cut = context.Render<PodcastEpisodesView>(p => p
            .Add(x => x.Show, SampleData.PodcastStateShow)
            .Add(x => x.Episodes, SampleData.PodcastEpisodeStates)
            .Add(x => x.Progress, SampleData.PodcastEpisodeStateProgress)
            .Add(x => x.Downloads, SampleData.PodcastEpisodeStateDownloads)
            .Add(x => x.DownloadingId, "ep-118")
            .Add(x => x.Percent, 42)
            .Add(x => x.QueuedIds, new[] { "ep-119" })
            .Add(x => x.IsFavourite, isFavourite)
            .Add(x => x.OnBack, () => { })
            .Add(x => x.OnRetry, () => { })
            .Add(x => x.OnPick, (PodcastEpisode _) => { })
            .Add(x => x.OnDownload, (PodcastEpisode _) => { })
            .Add(x => x.OnCancel, (string _) => { })
            .Add(x => x.OnRemove, (string _) => { })
            .Add(x => x.OnToggleFavourite, () => { }));

        if (open)
        {
            foreach (var row in cut.FindComponents<ListRow>())
            {
                cut.InvokeAsync(() => row.Instance.SetOpenAsync(true)).GetAwaiter().GetResult();
            }
        }

        return cut.FindAll("*");
    }

    private static IReadOnlyList<IElement> Settings(BunitContext context, ThemePreference theme) =>
        context.Render<SettingsView>(p => p
            .Add(x => x.Theme, theme)
            .Add(x => x.Version, "1.0.0")
            .Add(x => x.OnThemeChanged, (ThemePreference _) => { })).FindAll("*");
}
