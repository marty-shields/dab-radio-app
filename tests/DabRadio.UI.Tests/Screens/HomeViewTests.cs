using DabRadio.Core.Domain;
using DabRadio.Core.Services;
using DabRadio.UI.Screens;
using DabRadio.UI.Stories.Samples;
using Microsoft.AspNetCore.Components;
using Shields.UI.Components.Actions;

namespace DabRadio.UI.Tests.Screens;

public class HomeViewTests : ComponentTestBase
{
    private static readonly Station Station = SampleData.Stations[0];

    [Test]
    public void Failed_ShowsErrorMessageAndRetry()
    {
        var cut = Context.Render<HomeView>(p => p
            .Add(x => x.Station, Station)
            .Add(x => x.State, PlayerState.Failed)
            .Add(x => x.ErrorReason, "Stream unavailable"));

        var markup = cut.Markup;
        Assert.Multiple(() =>
        {
            Assert.That(markup, Does.Contain("data-testid=\"home-error\""));
            Assert.That(markup, Does.Contain("home-error-reason"));
            Assert.That(markup, Does.Contain("home-retry"));
            Assert.That(markup, Does.Contain("Stream unavailable"));
        });
    }

    [Test]
    public void Playing_WithArtwork_ShowsTheImage()
    {
        var station = SampleData.Stations[1]; // BBC Radio 6 Music, the sample with artwork.
        var cut = Context.Render<HomeView>(p => p
            .Add(x => x.Station, station)
            .Add(x => x.State, PlayerState.Playing));

        Assert.That(cut.Markup, Does.Contain(station.Favicon));
    }

    [Test]
    public void Playing_WithoutArtwork_ShowsTheRadioIcon()
    {
        var cut = Context.Render<HomeView>(p => p
            .Add(x => x.Station, Station)
            .Add(x => x.State, PlayerState.Playing));

        Assert.That(cut.Markup, Does.Not.Contain("<img"));
    }

    [Test]
    public async Task Retry_RaisesOnPlay()
    {
        Station? played = null;
        var cut = Context.Render<HomeView>(p => p
            .Add(x => x.Station, Station)
            .Add(x => x.State, PlayerState.Failed)
            .Add(x => x.ErrorReason, "boom")
            .Add(x => x.OnPlay, EventCallback.Factory.Create<Station>(Context, _ => { played = _; })));

        var button = cut.Find("[data-testid='home-retry']");
        await button.ClickAsync();

        Assert.That(played, Is.EqualTo(Station));
    }

    [Test]
    public void Favourite_Unsaved_ShowsTheOutlineStarAndSaveLabel()
    {
        var cut = Context.Render<HomeView>(p => p
            .Add(x => x.Station, Station)
            .Add(x => x.State, PlayerState.Playing));
        var outline = Context.Render<IconButton>(p => p.Add(x => x.Icon, IconName.Star));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=favourite]").GetAttribute("aria-label"), Is.EqualTo("Save station"));
            Assert.That(StarPath(cut), Is.EqualTo(StarPath(outline)), "the kit's outline star, IconName.Star");
        });
    }

    [Test]
    public void Favourite_Saved_ShowsTheFilledStarAndSavedLabel()
    {
        var cut = Context.Render<HomeView>(p => p
            .Add(x => x.Station, Station)
            .Add(x => x.State, PlayerState.Playing)
            .Add(x => x.IsFavourite, true));
        var filled = Context.Render<IconButton>(p => p.Add(x => x.Icon, IconName.StarFilled));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=favourite]").GetAttribute("aria-label"), Is.EqualTo("Saved"));
            Assert.That(StarPath(cut), Is.EqualTo(StarPath(filled)), "the kit's filled star, IconName.StarFilled");
        });
    }

    [Test]
    public async Task Favourite_Tap_RaisesOnToggleFavourite()
    {
        var toggles = 0;
        var cut = Context.Render<HomeView>(p => p
            .Add(x => x.Station, Station)
            .Add(x => x.State, PlayerState.Playing)
            .Add(x => x.OnToggleFavourite, EventCallback.Factory.Create(this, () => toggles++)));

        await cut.Find("[data-testid=favourite]").ClickAsync();

        Assert.That(toggles, Is.EqualTo(1));
    }

    [Test]
    public void Nav_ShowsRadioCurrentPodcastsAndRaisedSearchButton()
    {
        var cut = Context.Render<HomeView>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=bottom-nav]"), Is.Not.Null);
            Assert.That(cut.Find("[data-testid=nav-radio]").GetAttribute("aria-current"), Is.EqualTo("page"));
            Assert.That(cut.Find("[data-testid=nav-radio]").TextContent, Does.Contain("Radio"));
            Assert.That(cut.Find("[data-testid=nav-podcasts]").GetAttribute("aria-current"), Is.Null);
            Assert.That(cut.Find("[data-testid=nav-podcasts]").TextContent, Does.Contain("Podcasts"));
            Assert.That(cut.Find("[data-testid=add-button]").TextContent, Does.Contain("Search"));
        });
    }

    [Test]
    public void TopBar_HasSettingsOnly()
    {
        var cut = Context.Render<HomeView>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=settings]"), Is.Not.Null);
            Assert.That(cut.FindAll("header button"), Has.Count.EqualTo(1), "the top bar holds Settings only; Stations moved to the bar's raised button");
        });
    }

    [Test]
    public void Favourites_ListUnderCard_HidesWhenEmpty()
    {
        var cut = Context.Render<HomeView>(p => p
            .Add(x => x.Station, Station)
            .Add(x => x.State, PlayerState.Playing));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Not.Contain("Favourites"));
            Assert.That(cut.FindAll("[data-testid^=station-uuid-]"), Is.Empty);
        });
    }

    [Test]
    public void Favourites_ListUnderCard_ShowsSavedAlphabetical()
    {
        var capital = SampleData.Stations.First(s => s.StationUuid == "uuid-capital");
        var bbc6 = SampleData.Stations.First(s => s.StationUuid == "uuid-bbc-6");
        // Saved in save order, not alphabetical; the list under the card sorts by name.
        var cut = Context.Render<HomeView>(p => p
            .Add(x => x.Station, Station)
            .Add(x => x.State, PlayerState.Playing)
            .Add(x => x.Favourites, [capital, bbc6]));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".section .header span.title").Single().TextContent, Is.EqualTo("Favourites"));
            Assert.That(cut.FindAll(".section span.text").Select(row => row.TextContent),
                Is.EqualTo(new[] { "BBC Radio 6 Music", "Capital FM" }), "the saved rows sort by name, not by save order");
        });
    }

    [Test]
    public void Idle_ShowsNoStar()
    {
        var cut = Context.Render<HomeView>(p => p.Add(x => x.State, PlayerState.Stopped));

        Assert.That(cut.FindAll("[data-testid=favourite]"), Is.Empty, "the star belongs to the tuned station's card");
    }

    private static string? StarPath(IRenderedComponent<HomeView> cut) =>
        cut.Find("[data-testid=favourite] svg path").GetAttribute("d");

    private static string? StarPath(IRenderedComponent<IconButton> icon) => icon.Find("svg path").GetAttribute("d");
}
