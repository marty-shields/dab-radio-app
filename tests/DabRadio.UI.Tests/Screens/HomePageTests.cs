using DabRadio.Core.Domain;
using DabRadio.Core.Services;
using DabRadio.UI.Screens;
using DabRadio.UI.Stories.Samples;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace DabRadio.UI.Tests.Screens;

/// <summary>Home shows the tuned station: restored paused on a cold start, and playing, stopped or buffering while the player runs; its star saves it and the card shows the live record over the snapshot.</summary>
public class HomePageTests : ComponentTestBase
{
    private static readonly Station Last = SampleData.Stations[0]; // BBC Radio 4, first in the alphabetical list.

    [Test]
    public void Restores_last_station_paused()
    {
        Store.LastStation = Last;

        var cut = Context.Render<HomePage>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=now-playing]").TextContent, Does.Contain(Last.Name));
            Assert.That(cut.FindAll("[data-testid=play]"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("[data-testid=stop]"), Is.Empty);
        });
        Assert.That(Player.State, Is.EqualTo(PlayerState.Stopped), "A cold start never autoplays.");
    }

    [Test]
    public async Task Step_WhenTheListCannotBeLoaded_KeepsTheRestoredStation()
    {
        Store.LastStation = Last;
        Cache.Fails = true;
        var cut = Context.Render<HomePage>();

        cut.Find("[data-testid=next]").Click();
        await WaitForRendererAsync();

        Assert.That(cut.Find("[data-testid=station-name]").TextContent, Is.EqualTo(Last.Name));
    }

    [Test]
    public async Task PlayerFailure_ShowsTheErrorCard()
    {
        Store.LastStation = Last;
        var cut = Context.Render<HomePage>();

        Player.SetState(PlayerState.Failed, "Stream unavailable");
        await WaitForRendererAsync();

        Assert.That(cut.Markup, Does.Contain("data-testid=\"home-error\""));
        Assert.That(cut.Markup, Does.Contain("Stream unavailable"));
    }

    [Test]
    public async Task Failure_after_buffering_replaces_the_spinner_with_the_error_card()
    {
        Store.LastStation = Last;
        var cut = Context.Render<HomePage>();

        Player.SetState(PlayerState.Buffering);
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=home-buffering]"), Is.Not.Null, "The retry window keeps the card on the spinner.");
            Assert.That(cut.FindAll("[data-testid=home-error]"), Is.Empty);
        });

        Player.SetState(PlayerState.Failed, "Connection failure");
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid=home-buffering]"), Is.Empty, "Failed ends the retry window.");
            Assert.That(cut.Find("[data-testid=home-error-reason]").TextContent, Is.EqualTo("Connection failure"));
        });
    }

    [Test]
    public void Idle_ShowsTheEmptyState()
    {
        var cut = Context.Render<HomePage>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=home-idle-message]").TextContent, Is.EqualTo("No station selected"));
            Assert.That(cut.Find("[data-testid=home-idle-hint]").TextContent, Is.EqualTo("Use the Search button to find a station to start listening"));
            Assert.That(cut.FindAll("[data-testid=now-playing]"), Is.Empty);
        });
    }

    [Test]
    public async Task Play_Starting_KeepsTheStationSelectedAndSavesIt()
    {
        Store.LastStation = Last;
        var cut = Context.Render<HomePage>();

        cut.Find("[data-testid=play]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Player.State, Is.EqualTo(PlayerState.Playing));
            Assert.That(Store.Saved, Is.EqualTo(Last));
            Assert.That(cut.Find("[data-testid=station-name]").TextContent, Is.EqualTo(Last.Name));
            Assert.That(cut.FindAll("[data-testid=stop]"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("[data-testid=play]"), Is.Empty);
        });
    }

    [Test]
    public async Task Stop_KeepsTheStationTuned()
    {
        Store.LastStation = Last;
        var cut = Context.Render<HomePage>();

        cut.Find("[data-testid=play]").Click();
        await WaitForRendererAsync();
        cut.Find("[data-testid=stop]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Player.State, Is.EqualTo(PlayerState.Stopped));
            Assert.That(Player.Current, Is.EqualTo(Last));
            Assert.That(cut.Find("[data-testid=station-name]").TextContent, Is.EqualTo(Last.Name));
        });
    }

    [Test]
    public async Task Next_WrapsAtTheEndOfTheList()
    {
        Store.LastStation = SampleData.Stations[^1]; // LBC, the last station alphabetically.
        var cut = Context.Render<HomePage>();

        cut.Find("[data-testid=next]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Player.Current, Is.EqualTo(SampleData.Stations[0]), "Next from the last station wraps to the first.");
            Assert.That(Player.State, Is.EqualTo(PlayerState.Playing), "Next is an explicit tap, so the neighbour plays.");
            Assert.That(Store.Saved, Is.EqualTo(SampleData.Stations[0]));
        });
    }

    [Test]
    public async Task Previous_WrapsAtTheStartOfTheList()
    {
        Store.LastStation = SampleData.Stations[0]; // BBC Radio 4, the first station alphabetically.
        var cut = Context.Render<HomePage>();

        cut.Find("[data-testid=previous]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Player.Current, Is.EqualTo(SampleData.Stations[^1]), "Previous from the first station wraps to the last.");
            Assert.That(Player.State, Is.EqualTo(PlayerState.Playing), "Previous is an explicit tap, so the neighbour plays.");
        });
    }

    [Test]
    public async Task Next_and_previous_on_a_single_station_list_replay_the_station()
    {
        // The wraparound arithmetic lands a one-station list on the station itself: no crash, and it stays tuned.
        var only = SampleData.Stations[0];
        Cache.Stations = [only];
        Store.LastStation = only;
        var cut = Context.Render<HomePage>();

        cut.Find("[data-testid=next]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Player.Current, Is.EqualTo(only), "the only station is its own neighbour");
            Assert.That(Player.State, Is.EqualTo(PlayerState.Playing), "Next is an explicit tap, so the station replays");
        });

        cut.Find("[data-testid=previous]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Player.Current, Is.EqualTo(only));
            Assert.That(Player.State, Is.EqualTo(PlayerState.Playing));
        });
    }

    [Test]
    public async Task AddButton_NavigatesToStations()
    {
        var nav = Context.Services.GetRequiredService<NavigationManager>();
        var cut = Context.Render<HomePage>();

        cut.Find("[data-testid=add-button]").Click();
        await WaitForRendererAsync();

        Assert.That(nav.Uri, Does.EndWith("/stations"));
    }

    [Test]
    public async Task Nav_PodcastsTabNavigatesToPodcastsRoute()
    {
        var nav = Context.Services.GetRequiredService<NavigationManager>();
        var cut = Context.Render<HomePage>();

        cut.Find("[data-testid=nav-podcasts]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(nav.Uri, Does.EndWith("/podcasts"));
            Assert.That(Player.Current, Is.Null, "the tab switch tunes nothing");
        });
    }

    [Test]
    public void Restores_SkipsTheStationWhenAnEpisodeHoldsThePlayer()
    {
        Store.LastStation = Last;
        Player.Show(SampleData.PodcastEpisodes[0]);

        var cut = Context.Render<HomePage>();

        Assert.Multiple(() =>
        {
            Assert.That(Player.Current, Is.Null, "the restored station would take the player from the episode");
            Assert.That(cut.FindAll("[data-testid=home-idle-message]"), Is.Not.Empty);
        });
    }

    [Test]
    public async Task FavouritesRow_TapTunesStation()
    {
        var bbc6 = SampleData.Stations.First(s => s.StationUuid == "uuid-bbc-6");
        Store.LastStation = Last;
        await SavedStations.SaveAsync(bbc6);
        var nav = Context.Services.GetRequiredService<NavigationManager>();
        var cut = Context.Render<HomePage>();

        cut.Find("[data-testid=station-uuid-bbc-6]").Click();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Player.Current, Is.EqualTo(bbc6));
            Assert.That(Player.State, Is.EqualTo(PlayerState.Playing));
            Assert.That(Store.Saved, Is.EqualTo(bbc6), "the tune saves the station as the last one");
            Assert.That(nav.Uri, Does.EndWith("/"), "the tap stays on the Radio tab");
        });
    }

    [Test]
    public async Task Favourites_ShowsTheGroupWithoutATunedStation()
    {
        var bbc6 = SampleData.Stations.First(s => s.StationUuid == "uuid-bbc-6");
        await SavedStations.SaveAsync(bbc6);
        var cut = Context.Render<HomePage>();

        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Player.Current, Is.Null, "no station is tuned");
            Assert.That(cut.FindAll("[data-testid=home-idle-message]"), Is.Not.Empty);
            Assert.That(cut.Find("[data-testid=station-uuid-bbc-6]"), Is.Not.Null, "the saved station still shows in the Favourites group");
        });
    }

    [Test]
    public async Task Favourites_List_RendersAlphabetical()
    {
        // Saved out of order (capital first); the page sorts the list it passes to the view.
        var capital = SampleData.Stations.First(s => s.StationUuid == "uuid-capital");
        var bbc6 = SampleData.Stations.First(s => s.StationUuid == "uuid-bbc-6");
        await SavedStations.SaveAsync(capital);
        await SavedStations.SaveAsync(bbc6);
        var cut = Context.Render<HomePage>();

        await WaitForRendererAsync();

        Assert.That(cut.FindAll(".section span.text").Select(row => row.TextContent),
            Is.EqualTo(new[] { "BBC Radio 6 Music", "Capital FM" }), "the favourites render alphabetical, not in save order");
    }

    [Test]
    public async Task SettingsButton_OpensSettings()
    {
        var nav = Context.Services.GetRequiredService<NavigationManager>();
        var cut = Context.Render<HomePage>();

        cut.Find("[data-testid=settings]").Click();
        await WaitForRendererAsync();

        Assert.That(nav.Uri, Does.EndWith("/settings"));
    }

    [Test]
    public async Task Star_SavesTheTunedStationAndFillsTheStar()
    {
        Store.LastStation = Last;
        var cut = Context.Render<HomePage>();

        await cut.Find("[data-testid=favourite]").ClickAsync();
        await WaitForRendererAsync();

        var saved = await SavedStations.GetSavedAsync();
        Assert.Multiple(() =>
        {
            Assert.That(saved, Is.EqualTo(new[] { Last }));
            Assert.That(cut.Find("[data-testid=favourite]").GetAttribute("aria-label"), Is.EqualTo("Saved"));
        });
    }

    [Test]
    public async Task Star_Twice_UnsavesTheStation()
    {
        Store.LastStation = Last;
        await SavedStations.SaveAsync(Last);
        var cut = Context.Render<HomePage>();
        // Wait for initial load
        await WaitForRendererAsync();
        Assert.That(cut.Find("[data-testid=favourite]").GetAttribute("aria-label"), Is.EqualTo("Saved"));

        await cut.Find("[data-testid=favourite]").ClickAsync();
        await WaitForRendererAsync();

        var saved = await SavedStations.GetSavedAsync();
        Assert.Multiple(() =>
        {
            Assert.That(saved, Is.Empty);
            Assert.That(cut.Find("[data-testid=favourite]").GetAttribute("aria-label"), Is.EqualTo("Save station"));
        });
    }

    [Test]
    public async Task Shows_the_live_record_when_the_list_holds_the_uuid()
    {
        Store.LastStation = Last with { Name = "BBC Radio 4 (saved)" };
        Cache.Stations = [.. SampleData.Stations];
        var cut = Context.Render<HomePage>();

        await WaitForRendererAsync();

        Assert.That(cut.Find("[data-testid=station-name]").TextContent, Is.EqualTo(Last.Name), "the live record wins over the stale snapshot");
    }

    [Test]
    public async Task Shows_the_saved_snapshot_when_the_list_lacks_the_uuid()
    {
        Store.LastStation = Last with { StationUuid = "uuid-gone", Name = "Gone FM" };
        var cut = Context.Render<HomePage>();

        await WaitForRendererAsync();

        Assert.That(cut.Find("[data-testid=station-name]").TextContent, Is.EqualTo("Gone FM"));
    }

    [Test]
    public void Buffering_ShowsTheSpinnerWithoutTransport()
    {
        var cut = Context.Render<HomeView>(p => p
            .Add(x => x.Station, Last)
            .Add(x => x.State, PlayerState.Buffering));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=home-buffering]"), Is.Not.Null);
            Assert.That(cut.FindAll("[data-testid=play]"), Is.Empty);
            Assert.That(cut.FindAll("[data-testid=stop]"), Is.Empty);
        });
    }
}
