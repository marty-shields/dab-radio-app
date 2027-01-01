using DabRadio.E2E.Tests.Screens;
using OpenQA.Selenium;
using Reqnroll;

namespace DabRadio.E2E.Tests.Steps;

/// <summary>
/// The episode-download flow: the row's swipe chip downloads, the row's ⬇ follows the download record, and Remove
/// takes it back with the "Download removed" snackbar's Undo. The swipe drives the row's own pointer handlers —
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

    /// <summary>The row's one chip: the swipe wrapper holds the chip strip beside the row.</summary>
    private const string ChipOfRow = """
        const host = arguments[0].closest('[data-listrow]');
        return host ? host.querySelector('button.act') : null;
        """;

    [When(@"I swipe the row of ""(.*)"" and tap its ""(.*)"" chip")]
    public void WhenSwipeRowAndTapChip(string title, string chipLabel)
    {
        var episode = SeedSteps.Episode(title);
        var row = web.Find($"episode-{episode.Id}");
        var open = AppiumSetup.Driver.ExecuteScript(SwipeLeft, row);
        Assert.That(open, Is.True, $"swiping {episode.Id}'s row left did not open it");
        var chip = (IWebElement)AppiumSetup.Driver.ExecuteScript(ChipOfRow, row)!;
        Assert.That(chip.Text.Trim(), Is.EqualTo(chipLabel), "the row's chip was not the one expected");
        chip.Click();
    }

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

    private int MarkCount(string selector) => web.FindAll(selector).Count;
}
