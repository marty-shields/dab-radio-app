using DabRadio.Core.Services;
using DabRadio.UI.Logging;
using DabRadio.UI.Screens;
using DabRadio.UI.Stories.Samples;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Shields.UI.Components.Layout;

namespace DabRadio.UI.Tests.Screens;

/// <summary>Stations lists the cached UK stations alphabetically, filters them by search, and re-fetches on pull-to-refresh.</summary>
public class StationsPageTests : ComponentTestBase
{
    private FakeLogger<StationsPage> logger = null!;

    [SetUp]
    public void SetUp()
    {
        logger = new FakeLogger<StationsPage>();
        Context.Services.AddSingleton<ILogger<StationsPage>>(logger);
    }

    [Test]
    public void Loads_ShowsTheStationListAlphabetically()
    {
        var cut = Context.Render<StationsPage>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid^=station-]").Select(row => row.QuerySelector("span.text")!.TextContent),
                Is.EqualTo(SampleData.Stations.Select(station => station.Name)),
                "The rows render in the sample's alphabetical order.");
            Assert.That(cut.FindAll(".section .header span.title").Select(header => header.TextContent),
                Is.EqualTo(new[] { "B", "C", "K", "L" }), "One SectionHeader per first letter, in order; the two B stations share one section.");
            Assert.That(cut.FindAll("[data-testid=stations-loading]"), Is.Empty);
            Assert.That(cut.FindAll("[data-testid=stations-failed-error]"), Is.Empty);
            Assert.That(Cache.Loads, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Search_FiltersTheList()
    {
        var cut = Context.Render<StationsPage>();

        cut.Find("[data-testid=search]").Input("radio");
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid^=station-]"), Has.Count.EqualTo(2), "Only the two BBC Radio stations match.");
        });

        cut.Find("[data-testid=search]").Input("zzz");
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid^=station-]"), Is.Empty);
            Assert.That(cut.Find("[data-testid=stations-empty-message]").TextContent, Is.EqualTo("No stations match"));
        });
    }

    [Test]
    public async Task LoadFailed_ShowsTheErrorAndRetryRefetches()
    {
        Cache.Fails = true;
        var cut = Context.Render<StationsPage>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=stations-failed-error]"), Is.Not.Null);
            Assert.That(cut.Find("[data-testid=stations-failed-retry]").GetAttribute("class"), Does.Contain("secondary"),
                "Try again is Secondary, as the wireframe and the story page ask.");
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Does.Contain(UiEvent.StationsLoadFailed));
        });

        Cache.Fails = false;
        cut.Find("[data-testid=stations-failed-retry]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid^=station-]"), Has.Count.EqualTo(SampleData.Stations.Count));
            Assert.That(cut.FindAll("[data-testid=stations-failed-error]"), Is.Empty);
        });
    }

    [Test]
    public async Task Pull_to_refresh_refetches_cache()
    {
        var cut = Context.Render<StationsPage>();
        Assert.That(Cache.Loads, Is.EqualTo(1), "The first load reads the cache.");

        Cache.Stations = [SampleData.Stations[^1]]; // Only LBC remains after the refresh.
        var screen = cut.FindComponent<AppScreen>();
        await screen.Instance.RefreshAsync();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Cache.Refreshes, Is.EqualTo(1), "Pull-to-refresh goes through RefreshAsync, not LoadAsync.");
            Assert.That(Cache.Loads, Is.EqualTo(1));
            Assert.That(cut.FindAll("[data-testid=station-uuid-lbc]"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("[data-testid=station-uuid-bbc-4]"), Is.Empty);
        });
    }

    [Test]
    public async Task Pick_StartsPlaybackSavesTheStationAndReturnsHome()
    {
        var nav = Context.Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("/stations"); // Start away from Home, so the return-home navigation is observable.
        var cut = Context.Render<StationsPage>();
        var capital = SampleData.Stations.First(s => s.StationUuid == "uuid-capital");

        cut.Find("[data-testid=station-uuid-capital]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Player.Current, Is.EqualTo(capital));
            Assert.That(Player.State, Is.EqualTo(PlayerState.Playing));
            Assert.That(Store.Saved, Is.EqualTo(capital));
            Assert.That(nav.Uri, Does.EndWith("/"), "Picking a station returns to Home.");
        });
    }

    [Test]
    public void Empty_ShowsTheEmptyStateWhenNothingIsCached()
    {
        Cache.Stations = [];
        var cut = Context.Render<StationsPage>();

        Assert.That(cut.Find("[data-testid=stations-empty-message]").TextContent, Is.EqualTo("No stations found"));
    }

    [Test]
    public async Task Saved_stations_appear_under_a_Favourites_group()
    {
        await SavedStations.SaveAsync(SampleData.Stations.First(s => s.StationUuid == "uuid-capital"));
        var cut = Context.Render<StationsPage>();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".section .header span.title").Select(header => header.TextContent),
                Is.EqualTo(new[] { "Favourites", "B", "K", "L" }), "The page passes the saved stations to the view, which groups them first.");
            Assert.That(cut.FindAll("[data-testid=station-uuid-capital]"), Has.Count.EqualTo(1));
        });
    }
}
