using DabRadio.E2E.Tests.Screens;
using Reqnroll;

namespace DabRadio.E2E.Tests.Steps;

/// <summary>The station list's search: typing filters the rows live, without a submit.</summary>
[Binding]
public sealed class StationsSteps(WebView web)
{
    /// <summary>Every station row's <c>data-testid</c>, in screen order.</summary>
    private const string StationRowTestIds = """
        return [...document.querySelectorAll('[data-testid^="station-"]')].map(row => row.getAttribute('data-testid'));
        """;

    [When(@"I search stations for ""(.*)""")]
    public void WhenISearchStationsFor(string term) => web.Type("search", term);

    [Then(@"the stations list shows only ""(.*)""")]
    public void ThenTheStationsListShowsOnly(string name)
    {
        var uuid = SeedSteps.Seeded.Single(station => station.Name == name).Uuid;
        web.Eventually(
            () => web.Strings(StationRowTestIds),
            Is.EqualTo(new[] { $"station-{uuid}" }),
            "the filtered list did not show only the matching station");
    }
}
