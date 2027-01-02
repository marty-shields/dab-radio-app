using DabRadio.Core.Services;
using DabRadio.UI.Playback;
using DabRadio.UI.Stories.Samples;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace DabRadio.UI.Tests;

/// <summary>
/// Creates a fresh bUnit context for each test with the UI's services (<see cref="UiServiceCollectionExtensions.AddUi"/>),
/// a <see cref="FakeTimeProvider"/> that never moves, a <see cref="FakeStationPlayer"/>, a <see cref="FakeStationCache"/>,
/// a <see cref="FakeLastStationStore"/>, a <see cref="SampleSavedStationStore"/>, a <see cref="SampleSavedPodcastStore"/>,
/// a <see cref="FakeEpisodeProgressStore"/>, a <see cref="FakeEpisodeDownloadStore"/>, a <see cref="FakeEpisodeDownloader"/>, a <see cref="FakePodcastSearchClient"/>
/// and a <see cref="FakePodcastFeedClient"/>, all of which tests may replace or set up.
/// </summary>
public abstract class ComponentTestBase
{
    protected BunitContext Context { get; private set; } = null!;

    /// <summary>The stub player the rendered pages use; holds the tuned station and its state, and makes no sound.</summary>
    protected FakeStationPlayer Player { get; private set; } = null!;

    /// <summary>The station cache the rendered pages read; the sample list unless a test makes it fail or change it.</summary>
    protected FakeStationCache Cache { get; private set; } = null!;

    /// <summary>The last-station store the rendered pages use; holds nothing unless a test sets <see cref="FakeLastStationStore.LastStation"/>.</summary>
    protected FakeLastStationStore Store { get; private set; } = null!;

    /// <summary>The saved-stations store the rendered pages use; empty unless a test saves into it.</summary>
    protected SampleSavedStationStore SavedStations { get; private set; } = null!;

    /// <summary>The saved-podcasts store the rendered pages use; empty unless a test saves into it.</summary>
    protected SampleSavedPodcastStore SavedPodcasts { get; private set; } = null!;

    /// <summary>The episode progress store the rendered pages use; holds no rows unless a test seeds one.</summary>
    protected FakeEpisodeProgressStore Progress { get; private set; } = null!;

    /// <summary>The download store the rendered pages use; holds no records unless a test seeds one.</summary>
    protected FakeEpisodeDownloadStore DownloadStore { get; private set; } = null!;

    /// <summary>The downloader the rendered pages use; records their calls and downloads nothing.</summary>
    protected FakeEpisodeDownloader Downloader { get; private set; } = null!;

    /// <summary>The iTunes search the rendered pages use; the sample shows unless a test makes it fail or change it.</summary>
    protected FakePodcastSearchClient PodcastSearch { get; private set; } = null!;

    /// <summary>The feed the rendered pages use; the sample episodes unless a test makes it fail or change it.</summary>
    protected FakePodcastFeedClient PodcastFeed { get; private set; } = null!;

    [SetUp]
    public void CreateContext()
    {
        Context = new BunitContext();
        Cache = new FakeStationCache();
        Store = new FakeLastStationStore();
        SavedStations = new SampleSavedStationStore();
        SavedPodcasts = new SampleSavedPodcastStore();
        Progress = new FakeEpisodeProgressStore();
        Player = new FakeStationPlayer(Progress); // The player resumes episodes from the same store the pages read.
        DownloadStore = new FakeEpisodeDownloadStore();
        Downloader = new FakeEpisodeDownloader { Store = DownloadStore };
        PodcastSearch = new FakePodcastSearchClient();
        PodcastFeed = new FakePodcastFeedClient();
        Context.Services.AddUi();
        Context.Services.AddSingleton<TimeProvider>(new FakeTimeProvider());
        Context.Services.AddSingleton<IStationPlayer>(Player);
        Context.Services.AddSingleton<IStationCache>(Cache);
        Context.Services.AddSingleton<ILastStationStore>(Store);
        Context.Services.AddSingleton<ISavedStationStore>(SavedStations);
        Context.Services.AddSingleton<ISavedPodcastStore>(SavedPodcasts);
        Context.Services.AddSingleton<IEpisodeProgressStore>(Progress);
        Context.Services.AddSingleton<IEpisodeDownloadStore>(DownloadStore);
        Context.Services.AddSingleton<IEpisodeDownloader>(Downloader);
        Context.Services.AddSingleton<IPodcastSearchClient>(PodcastSearch);
        Context.Services.AddSingleton<IPodcastFeedClient>(PodcastFeed);
        Context.Services.AddSingleton<IAppVersion>(new SampleAppVersion());
    }

    /// <summary>Stubs the kit SeekBar's pointer module: the import, the listen call, and — with a box — the
    /// geometry a tap needs (the track spans 200px at x=0, so a clientX is the position's share of the episode).</summary>
    protected void SeekModule(bool withBox = false)
    {
        var module = Context.JSInterop.SetupModule("./_content/Shields.UI/Components/Inputs/SeekBar.razor.js");
        module.SetupVoid("listen", _ => true);
        if (withBox)
        {
            module.Setup<double[]>("begin", _ => true).SetResult([0d, 200d]);
        }
    }

    [TearDown]
    public void DisposeContext() => Context.Dispose();

    /// <summary>
    /// Waits until the renderer has run the work queued so far, such as a component continuing after a fake call completes or
    /// a timer ticks, and is idle. bUnit's synchronous events (<c>Click()</c>, <c>Input()</c>) are queued, not run, while the renderer
    /// is busy, and a queued call's task completes before the renderer has finished the work item that ran it. So this repeats
    /// until a no-op runs straight away on the calling thread, which the renderer only does when nothing else holds it.
    /// </summary>
    protected async Task WaitForRendererAsync()
    {
        while (true)
        {
            var caller = Environment.CurrentManagedThreadId;
            var ranOn = 0;
            var work = Context.Renderer.Dispatcher.InvokeAsync(() => ranOn = Environment.CurrentManagedThreadId);
            if (ranOn == caller)
            {
                return;
            }

            await work;
        }
    }

    /// <summary>
    /// Waits until the assertion passes and then until the renderer is idle. bUnit checks the assertion inside the render that makes
    /// it pass and lets the test go on while the renderer is still busy with the rest of that work, so a <c>Click()</c> made then is
    /// queued and has not run by the next <c>Find</c>.
    /// </summary>
    protected async Task WaitForSettledAsync<TComponent>(IRenderedComponent<TComponent> cut, Action assertion)
        where TComponent : IComponent
    {
        cut.WaitForAssertion(assertion);
        await WaitForRendererAsync();
    }
}
