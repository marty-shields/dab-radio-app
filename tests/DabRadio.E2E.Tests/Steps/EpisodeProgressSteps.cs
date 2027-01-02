using System.Text;
using DabRadio.E2E.Tests.Device;
using DabRadio.E2E.Tests.Screens;
using OpenQA.Selenium;
using Reqnroll;

namespace DabRadio.E2E.Tests.Steps;

/// <summary>
/// The episode-progress flow: the seeded show's rows, the tracker's save, the card's progress bar and its seek,
/// the list's watched management, and the cold start's restore. The save has no UI signal, so the wait reads the
/// app's own log line for it (event 1401), which Debug builds write — these scenarios run against the Debug app,
/// whose log the failure artifacts already pull.
/// </summary>
[Binding]
public sealed class EpisodeProgressSteps(WebView web, Native native)
{
    private const string EpisodeRows = "[data-testid^=\"episode-\"]";

    /// <summary>A press near the bar's right end: the track's geometry gives the x, and the drag's registration
    /// (the kit's <c>dragging</c> class) is the signal the component is ready for the release. The pointer events
    /// drive the bar's own handlers, as the swipe steps drive the row's. The press stands the kit's pointer capture
    /// down first: the kit's <c>begin</c> asks the browser to capture the pointer, and a synthetic pointer is no
    /// active pointer, so the browser refuses and the component drops the press. A real touch gets the capture, and
    /// the drag needs none of it here, as every event is dispatched on the track itself.</summary>
    private const string PressBarNearEnd = """
        const track = document.querySelector('[data-testid="episode-progress-track"]');
        const capture = track.setPointerCapture.bind(track);
        track.setPointerCapture = pointerId => {
            try {
                capture(pointerId);
            } catch {
                // The synthetic pointer is no active pointer: the browser refuses the capture, the press carries on.
            }
        };
        const box = track.getBoundingClientRect();
        window.__seekX = box.x + box.width * 0.95;
        track.dispatchEvent(new PointerEvent('pointerdown', {
            bubbles: true, cancelable: true, pointerId: 7, pointerType: 'touch',
            clientX: window.__seekX, clientY: box.y + box.height / 2 }));
        """;

    private const string ReleaseBar = """
        const track = document.querySelector('[data-testid="episode-progress-track"]');
        track.dispatchEvent(new PointerEvent('pointerup', {
            bubbles: true, cancelable: true, pointerId: 7, pointerType: 'touch',
            clientX: window.__seekX, clientY: track.getBoundingClientRect().y + 1 }));
        """;

    private const string BarIsDragging =
        "return document.querySelector('[data-testid=\"episode-progress-track\"]').classList.contains('dragging');";

    /// <summary>The snackbar's surface against the first row whose trailing area it covers: at the point where the
    /// two overlap, the topmost element must be the snackbar or one of its parts — on a kit without the layer bands
    /// the row's marks and borders paint over the snackbar instead. A list that does not overflow puts no row under
    /// the snackbar, which fails the check rather than passing it vacuously.</summary>
    private const string SnackbarCoversRow = """
        const snackbar = document.querySelector('[data-testid="snackbar"]');
        if (!snackbar) return 'no snackbar';
        const bar = snackbar.getBoundingClientRect();
        for (const row of document.querySelectorAll('[data-testid^="episode-"]')) {
            const r = (row.querySelector('.trailing') ?? row).getBoundingClientRect();
            const x0 = Math.max(r.left, bar.left), x1 = Math.min(r.right, bar.right);
            const y0 = Math.max(r.top, bar.top), y1 = Math.min(r.bottom, bar.bottom);
            if (x0 >= x1 || y0 >= y1) continue;
            const x = (x0 + x1) / 2, y = (y0 + y1) / 2;
            const at = document.elementFromPoint(x, y);
            if (at === snackbar || snackbar.contains(at)) return null;
            return `(${Math.round(x)}, ${Math.round(y)}) in ${innerWidth}x${innerHeight}: ` +
                (at ? `${at.tagName.toLowerCase()}.${at.className} ${at.getAttribute('data-testid') ?? ''}` : 'nothing') +
                ' paints over the snackbar';
        }
        return 'no row sits under the snackbar — the list does not overflow';
        """;

    [When(@"I open the seeded podcast")]
    public void WhenOpenSeededPodcast()
    {
        web.Tap("nav-podcasts");
        web.Tap($"podcast-{SeedSteps.ShowId}");
        web.WaitUntil(() => web.FindAll(EpisodeRows).Count == SeedSteps.SeededEpisodes.Length,
            $"the seeded show did not list its {SeedSteps.SeededEpisodes.Length} episodes");
    }

    [When(@"I play the episode ""(.*)""")]
    public void WhenPlayEpisode(string title)
    {
        web.Tap($"episode-{SeedSteps.Episode(title).Id}");
        web.Eventually(() => web.Exists("stop"), Is.True, $"playing {title}");
    }

    [When(@"I stop playback")]
    public void WhenStopPlayback() => web.Tap("stop");

    [When(@"I tap the progress bar near its end")]
    public void WhenTapProgressBarNearEnd()
    {
        web.Eventually(() => web.Exists("episode-progress"), Is.True, "the card showed no progress bar to tap");
        web.Run(PressBarNearEnd);
        web.WaitUntil(() => web.Run(BarIsDragging) is true, "the bar did not take the press");
        web.Run(ReleaseBar);
    }

    [When(@"I tap the mark-all-watched tick")]
    public void WhenTapMarkAllWatchedTick() => web.Tap("mark-all-watched");

    [When(@"I restart the app")]
    public void WhenRestartApp()
    {
        AppiumSetup.Adb.Shell("am", "force-stop", AppiumSetup.App.Package);
        native.Launch();
    }

    [Then(@"every episode row shows ""(.*)"" and none shows a mark")]
    public void ThenEveryRowShowsDateAndNoMark(string detail)
    {
        foreach (var episode in SeedSteps.SeededEpisodes)
        {
            Assert.That(web.Text($"episode-{episode.Id}"), Does.Contain(detail), $"{episode.Id}'s row did not show {detail}");
        }

        Assert.That(MarkCount("[data-testid^=episode-] .trailing svg"), Is.EqualTo(0), "no episode is watched or downloaded yet");
    }

    [Then(@"the app saves the progress of ""(.*)""")]
    public void ThenAppSavesProgress(string title) => WaitEpisodeSaved(SeedSteps.Episode(title).Id);

    [Then(@"the row of ""(.*)"" shows ""(.*)""")]
    public void ThenRowShows(string title, string aside) =>
        Assert.That(web.Text($"episode-{SeedSteps.Episode(title).Id}"), Does.Contain(aside), $"the row did not show {aside}");

    [Then(@"the row of ""(.*)"" shows a watched check")]
    public void ThenRowShowsWatchedCheck(string title)
    {
        var episode = SeedSteps.Episode(title);
        Assert.That(web.FindAll($"[data-testid=\"episode-{episode.Id}\"] .trailing svg.icon.success"), Has.Count.EqualTo(1),
            "the row did not show the watched check");
        Assert.That(MarkCount("[data-testid^=episode-] .trailing svg"), Is.EqualTo(1), "only the watched episode's row shows a check");
    }

    [Then(@"the now-playing card shows the progress bar with a ""(.*)"" total")]
    public void ThenCardShowsProgressBarWithTotal(string total)
    {
        web.Eventually(() => web.Exists("episode-progress"), Is.True, "the card showed no progress bar");
        Assert.That(web.Text("episode-progress-total"), Is.EqualTo(total), "the bar showed the wrong total");
    }

    [Then(@"the progress bar's elapsed is past ""(.*)""")]
    public void ThenElapsedPast(string start) =>
        web.Eventually(() => web.Text("episode-progress-elapsed"), Is.Not.EqualTo(start),
            "the elapsed label never moved as playback went on");

    [Then(@"the progress bar's elapsed jumps close to the ""(.*)"" total")]
    public void ThenElapsedJumpsCloseToTotal(string total)
    {
        var end = ParseClock(total);
        web.Eventually(() => ParseClock(web.Text("episode-progress-elapsed")), Is.GreaterThan(end - 60),
            "the tap did not seek the bar near where it landed");
        Assert.That(ParseClock(web.Text("episode-progress-elapsed")), Is.LessThanOrEqualTo(end),
            "the seek went past the episode's end");
    }

    [Then(@"every episode row shows a watched check")]
    public void ThenEveryRowShowsWatchedCheck() =>
        web.WaitUntil(() => SeedSteps.SeededEpisodes.All(episode =>
            MarkCount($"[data-testid=\"episode-{episode.Id}\"] .trailing svg.icon.success") == 1),
            "not every episode row showed the watched check");

    [Then(@"the snackbar floats over the rows beneath it")]
    public void ThenSnackbarFloatsOverRows()
    {
        web.Eventually(() => web.Exists("snackbar"), Is.True, "marking the show watched showed no snackbar");
        var problem = web.Run(SnackbarCoversRow) as string;
        Assert.That(problem, Is.Null, problem ?? "the snackbar covered no row");
    }

    [Then(@"the row of ""(.*)"" shows no download mark")]
    public void ThenRowShowsNoDownloadMark(string title)
    {
        var episode = SeedSteps.Episode(title);
        web.Eventually(() => MarkCount($"[data-testid=\"episode-{episode.Id}\"] .trailing svg:not(.success)"),
            Is.EqualTo(0), "watching the episode did not remove its download mark");
    }

    [Then(@"the row of ""(.*)"" shows no minutes left")]
    public void ThenRowShowsNoMinutesLeft(string title) =>
        Assert.That(web.Text($"episode-{SeedSteps.Episode(title).Id}"), Does.Not.Contain("min left"),
            "the row still shows minutes left");

    [Then(@"the Podcasts tab shows ""(.*)"" restored paused")]
    public void ThenRestoredPaused(string title)
    {
        web.Tap("nav-podcasts");
        web.Eventually(() => web.Exists("episode-name"), Is.True, "the cold start did not restore the episode");
        Assert.Multiple(() =>
        {
            Assert.That(web.Text("episode-name"), Is.EqualTo(title), "the cold start restored the wrong episode");
            Assert.That(web.Exists("stop"), Is.False, "the restored episode must not autoplay");
            Assert.That(web.Exists("play"), Is.True, "the restored episode offers no Play");
        });
    }

    [Then(@"the Podcasts tab shows no episode")]
    public void ThenPodcastsIdle()
    {
        web.Tap("nav-podcasts");
        web.Eventually(() => web.Exists("podcast-idle"), Is.True, "the cold start restored an episode it should not have");
        Assert.That(web.Exists("now-playing"), Is.False, "the tab still shows a now-playing card");
    }

    private int MarkCount(string selector) => web.FindAll(selector).Count;

    /// <summary>The clock label "m:ss", or "h:mm:ss" past an hour, as seconds.</summary>
    private static int ParseClock(string label)
    {
        var parts = label.Split(':');
        return parts.Length == 2
            ? int.Parse(parts[0]) * 60 + int.Parse(parts[1])
            : int.Parse(parts[0]) * 3600 + int.Parse(parts[1]) * 60 + int.Parse(parts[2]);
    }

    /// <summary>
    /// Waits for the app's confirmation that the row landed: the tracker logs the save (event 1401) when it writes,
    /// and the save has no UI signal. The log file appears with the app's first write, so a failed pull just keeps
    /// waiting; the 10-second save loop needs well under the 30-second deadline.
    /// </summary>
    private void WaitEpisodeSaved(string episodeId)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                var log = Encoding.UTF8.GetString(AppiumSetup.Driver.PullFile(AppiumSetup.App.LogPath));
                if (log.Contains($"Episode progress saved for {episodeId}"))
                {
                    return;
                }
            }
            catch (WebDriverException)
            {
                // The log file does not exist until the app's first write.
            }

            Thread.Sleep(TimeSpan.FromSeconds(1));
        }

        Assert.Fail($"the app never logged saving the progress of {episodeId}");
    }
}
