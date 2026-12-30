using System.Globalization;
using DabRadio.E2E.Tests.Device;
using DabRadio.E2E.Tests.Screens;
using Reqnroll;

namespace DabRadio.E2E.Tests.Steps;

/// <summary>Where a scenario starts and what Home shows on a fresh install.</summary>
[Binding]
public sealed class HomeSteps(WebView web)
{
    private const string EmptyStateText = "No station selected";

    [Then(@"^I am on Home titled ""(.*)""$")]
    public void ThenOnHomeTitled(string title) => web.Eventually(() => web.Text("screen-title"), Is.EqualTo(title));

    [Then(@"^home shows the empty state$")]
    public void ThenHomeShowsTheEmptyState() => web.Eventually(() => web.Text("home-idle-message"), Is.EqualTo(EmptyStateText));

    [Then(@"^the screen title is below the status bar$")]
    public void ThenTheTitleClearsTheStatusBar()
    {
        var bars = Native.SystemBars();
        Assert.That(bars, Is.Not.Null, "no status bar in dumpsys window");
        var (topEnd, _) = bars!.Value;
        web.Eventually(() =>
        {
            var edges = web.List(
                "const dpr = devicePixelRatio;" +
                "const title = document.querySelector('[data-testid=screen-title]').getBoundingClientRect().top;" +
                "return [title * dpr];");
            var title = Convert.ToDouble(edges[0], CultureInfo.InvariantCulture);
            return title >= topEnd
                ? "clear"
                : $"title starts at {title:0} px, status bar ends at {topEnd} px";
        }, Is.EqualTo("clear"), "system bars");
    }
}
