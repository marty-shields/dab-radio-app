using DabRadio.E2E.Tests.Screens;
using Reqnroll;

namespace DabRadio.E2E.Tests.Steps;

/// <summary>The favourites flow: the star on Home's card saves the tuned station, and Stations groups it under "Favourites".</summary>
[Binding]
public sealed class FavouritesSteps(WebView web)
{
    private const string StationRows = "[data-testid^=\"station-\"]";

    /// <summary>Each section as "title|testid,testid" in screen order; the seeded stations both start with "E".</summary>
    private const string Sections = """
        return [...document.querySelectorAll('.section')].map(section => {
            const title = section.querySelector('.header span.title')?.textContent?.trim() ?? '';
            const rows = [...section.querySelectorAll('[data-testid^="station-"]')]
                .map(row => row.getAttribute('data-testid'));
            return `${title}|${rows.join(',')}`;
        });
        """;

    [Then(@"the star shows unsaved")]
    public void ThenStarUnsaved() => StarIs("Save station");

    [When(@"I star the station on Home")]
    public void WhenStarTheStation() => web.Tap("favourite");

    [Then(@"the star shows saved")]
    public void ThenStarSaved() => StarIs("Saved");

    [When(@"I open Stations")]
    public void WhenOpenStations()
    {
        web.Tap("add-button");
        web.WaitUntil(() => web.FindAll(StationRows).Count > 0, "no station rows");
    }

    [When(@"I go back to Home")]
    public void WhenGoBackToHome()
    {
        web.Tap("back");
        web.WaitUntil(() => web.Exists("favourite"), "Home did not show the tuned station's card");
    }

    [Then(@"the station is under the Favourites group and not under its letter")]
    public void ThenUnderFavourites()
    {
        Assert.That(web.Strings(Sections),
            Is.EqualTo(new[] { $"Favourites|station-{SeedSteps.Seeded[0].Uuid}", $"E|station-{SeedSteps.Seeded[1].Uuid}" }),
            "the saved station leads under Favourites, and its letter section keeps only the unsaved one");
    }

    [Then(@"the station is back under its letter and the Favourites group is gone")]
    public void ThenBackUnderItsLetter()
    {
        Assert.That(web.Strings(Sections),
            Is.EqualTo(new[] { $"E|station-{SeedSteps.Seeded[0].Uuid},station-{SeedSteps.Seeded[1].Uuid}" }),
            "with nothing saved, both stations sit under their letter again");
    }

    private void StarIs(string label) =>
        web.Eventually(() => web.Attribute("favourite", "aria-label"), Is.EqualTo(label), $"the star did not show {label}");
}
