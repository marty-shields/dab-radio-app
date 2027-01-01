using DabRadio.E2E.Tests.Screens;
using OpenQA.Selenium;
using Reqnroll;

namespace DabRadio.E2E.Tests.Steps;

/// <summary>
/// The episode-download flow: the row's swipe chip downloads, the row's ⬇ follows the download record, and Remove
/// takes it back with the "Download removed" snackbar's Undo. A downloading row swipes to Cancel, and an open row
/// hides its chevron and mark until a tap on its body closes it. The swipe drives the row's own pointer handlers —
/// the kit's ListRow listens for the pointer events a touch produces — so the gesture needs no driver touch
/// sequence; every wait is for a signal the app itself gives, never a blind sleep.
/// </summary>
[Binding]
public sealed class EpisodeDownloadsSteps(WebView web)
{
    /// <summary>One left pan past the chip column, then the click the kit swallows after a gesture, so the row stays
    /// open and a later tap on it is not eaten. Returns whether the row's host is open.</summary>
    private const string SwipeLeft = """
        const row = arguments[0];
        const r = row.getBoundingClientRect();
        const y = r.top + r.height / 2;
        const fire = (type, x) => row.dispatchEvent(new PointerEvent(type, {
            bubbles: true, cancelable: true, pointerId: 1, pointerType: 'touch', clientX: x, clientY: y }));
        fire('pointerdown', r.right - 8);
        fire('pointermove', r.right - 32);
        fire('pointermove', r.right - 208);
        fire('pointerup', r.right - 208);
        row.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }));
        return row.closest('[data-listrow]').classList.contains('open');
        """;

    /// <summary>The row's chip with the given label: the swipe wrapper holds the chip strip beside the row, and a
    /// row can wear more than one chip.</summary>
    private const string ChipOfRow = """
        const host = arguments[0].closest('[data-listrow]');
        if (!host) {
            return null;
        }

        const label = arguments[1];
        for (const chip of host.querySelectorAll('button.act')) {
            const text = chip.querySelector('.label');
            if (text && text.textContent.trim() === label) {
                return chip;
            }
        }

        return null;
        """;

    /// <summary>Whether the named row's swipe host is open; null when the row is gone, which is not open.</summary>
    private const string RowOpenState = """
        const row = document.querySelector('[data-testid="' + arguments[0] + '"]');
        const host = row && row.closest('[data-listrow]');
        return host ? host.classList.contains('open') : null;
        """;

    [When(@"I swipe the row of ""(.*)"" and tap its ""(.*)"" chip")]
    public void WhenSwipeRowAndTapChip(string title, string chipLabel)
    {
        var episode = SeedSteps.Episode(title);
        SwipeOpen(episode.Id);
        var row = web.Find($"episode-{episode.Id}");
        var chip = (IWebElement?)AppiumSetup.Driver.ExecuteScript(ChipOfRow, row, chipLabel);
        Assert.That(chip, Is.Not.Null, $"the row's swipe did not offer a {chipLabel} chip");
        chip!.Click();
    }

    [When(@"I swipe the row of ""(.*)"" open")]
    public void WhenSwipeRowOpen(string title) => SwipeOpen(SeedSteps.Episode(title).Id);

    [When(@"I tap the open row of ""(.*)""")]
    public void WhenTapOpenRow(string title) => web.Tap($"episode-{SeedSteps.Episode(title).Id}");

    [Then(@"the row of ""(.*)"" shows a download mark")]
    public void ThenRowShowsDownloadMark(string title)
    {
        var episode = SeedSteps.Episode(title);
        web.Eventually(() => MarkCount($"[data-testid=\"episode-{episode.Id}\"] .trailing svg:not(.success)"), Is.EqualTo(1),
            $"{title}'s row did not show the download mark");
    }

    [Then(@"the row of ""(.*)"" shows no mark")]
    public void ThenRowShowsNoMark(string title)
    {
        var episode = SeedSteps.Episode(title);
        web.WaitUntil(() => MarkCount($"[data-testid=\"episode-{episode.Id}\"] .trailing") == 0,
            $"{title}'s row kept its mark after the remove");
    }

    [Then(@"the row of ""(.*)"" shows it is downloading")]
    public void ThenRowShowsDownloading(string title)
    {
        var episode = SeedSteps.Episode(title);
        web.Eventually(() => web.Text($"episode-{episode.Id}"), Does.Contain("Downloading"),
            $"{title}'s row never showed the downloading detail");
    }

    [Then(@"the row of ""(.*)"" shows ""(.*)"" and wears no mark")]
    public void ThenRowShowsDetailAndWearsNoMark(string title, string detail)
    {
        var episode = SeedSteps.Episode(title);
        web.Eventually(() => web.Text($"episode-{episode.Id}"), Does.Not.Contain("Downloading"),
            $"{title}'s row never left the downloading state");
        Assert.Multiple(() =>
        {
            Assert.That(web.Text($"episode-{episode.Id}"), Does.Contain(detail), $"{title}'s row did not show {detail}");
            Assert.That(MarkCount($"[data-testid=\"episode-{episode.Id}\"] .trailing svg"), Is.EqualTo(0),
                $"{title}'s row wore a mark after the cancel");
        });
    }

    [Then(@"the row of ""(.*)"" closes without playing it")]
    public void ThenRowClosesWithoutPlaying(string title)
    {
        var episode = SeedSteps.Episode(title);
        web.WaitUntil(() => IsRowOpen(episode.Id) is false, $"{title}'s row stayed open after the tap on its body");
        // If the tap had raised the row's action the player's transport would appear; watch for that signal for a
        // few seconds rather than assume, and the episode list must still be the page.
        Assert.That(web.Holds(() => web.Exists("stop"), TimeSpan.FromSeconds(3)), Is.False,
            "the tap on the open row started playback");
        Assert.That(web.Exists($"episode-{episode.Id}"), Is.True, "the tap left the episode list");
    }

    [Then(@"the row of ""(.*)"" hides its chevron and its mark")]
    public void ThenRowHidesChevronAndMark(string title)
    {
        var episode = SeedSteps.Episode(title);
        Assert.That(IsRowOpen(episode.Id), Is.True, "the row was not open, so its hidden marks prove nothing");
        Assert.Multiple(() =>
        {
            Assert.That(MarkCount($"[data-testid=\"episode-{episode.Id}\"] .chevron"), Is.EqualTo(0),
                "the open row kept its chevron");
            Assert.That(MarkCount($"[data-testid=\"episode-{episode.Id}\"] .trailing"), Is.EqualTo(0),
                "the open row kept its trailing mark");
        });
    }

    [Then(@"the row of ""(.*)"" closes and shows its chevron and its mark again")]
    public void ThenRowClosesAndShowsChevronAndMarkAgain(string title)
    {
        var episode = SeedSteps.Episode(title);
        web.WaitUntil(() => IsRowOpen(episode.Id) is false, $"{title}'s row stayed open after the tap on its body");
        web.Eventually(() => MarkCount($"[data-testid=\"episode-{episode.Id}\"] .chevron"), Is.EqualTo(1),
            "the closed row showed no chevron");
        Assert.That(MarkCount($"[data-testid=\"episode-{episode.Id}\"] .trailing svg"), Is.EqualTo(1),
            "the closed row showed no download mark");
    }

    [Then(@"the snackbar says ""(.*)""")]
    public void ThenSnackbarSays(string message)
    {
        web.Eventually(() =>
        {
            var shown = web.FindAll("[data-testid=snackbar-message]");
            return shown.Count == 0 ? "" : shown.First().Text.Trim();
        }, Is.EqualTo(message), $"the snackbar did not say {message}");
    }

    [When(@"I tap the snackbar's Undo")]
    public void WhenTapSnackbarUndo() => web.Tap("snackbar-action");

    /// <summary>Drives the row's own pointer handlers open; the row must start closed, as a fresh row and a chip tap
    /// both leave it.</summary>
    private void SwipeOpen(string episodeId)
    {
        var row = web.Find($"episode-{episodeId}");
        Assert.That(IsRowOpen(episodeId), Is.False, $"{episodeId}'s row was already open before the swipe");
        var open = AppiumSetup.Driver.ExecuteScript(SwipeLeft, row);
        Assert.That(open, Is.True, $"swiping {episodeId}'s row left did not open it");
    }

    private bool IsRowOpen(string episodeId) =>
        AppiumSetup.Driver.ExecuteScript(RowOpenState, $"episode-{episodeId}") is true;

    private int MarkCount(string selector) => web.FindAll(selector).Count;
}
