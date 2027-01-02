using DabRadio.Core.Domain;
using DabRadio.UI.Screens;
using DabRadio.UI.Stories.Samples;

namespace DabRadio.UI.Tests.Screens;

/// <summary>Stations groups the saved favourites first under "Favourites", then the rest under their first letter; search narrows each group and hides the empty ones.</summary>
public class StationsViewTests : ComponentTestBase
{
    private static readonly Station Capital = SampleData.Stations.First(s => s.StationUuid == "uuid-capital");
    private static readonly Station Bbc6 = SampleData.Stations.First(s => s.StationUuid == "uuid-bbc-6");
    private static readonly Station Bbc4 = SampleData.Stations.First(s => s.StationUuid == "uuid-bbc-4");

    [Test]
    public void Favourites_group_comes_first_with_the_saved_stations_alphabetical()
    {
        var cut = Render(Saved: [Capital, Bbc6]);

        Assert.Multiple(() =>
        {
            Assert.That(Titles(cut), Is.EqualTo(new[] { "Favourites", "B", "K", "L" }), "Favourites leads; the saved stations leave the letter groups, so C is gone.");
            Assert.That(RowNames(cut, "Favourites"), Is.EqualTo(new[] { "BBC Radio 6 Music", "Capital FM" }), "The saved rows sort by name, not by save order.");
        });
    }

    [Test]
    public void Saved_stations_are_absent_from_the_letter_groups()
    {
        var cut = Render(Saved: [Capital]);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid=station-uuid-capital]"), Has.Count.EqualTo(1), "The saved station appears once, under Favourites.");
            Assert.That(Titles(cut), Does.Not.Contain("C"));
        });
    }

    [Test]
    public void Search_filters_inside_the_groups_and_hides_the_empty_ones()
    {
        var cut = Render(Saved: [Capital], Search: "radio");

        Assert.Multiple(() =>
        {
            Assert.That(Titles(cut), Is.EqualTo(new[] { "B" }), "No saved station matches, and only the B stations do, so the other groups hide.");
            Assert.That(RowNames(cut, "B"), Is.EqualTo(new[] { "BBC Radio 4", "BBC Radio 6 Music" }));
        });
    }

    [Test]
    public void Favourites_matches_first_under_a_query()
    {
        var cut = Render(Saved: [Bbc4], Search: "bbc");

        Assert.Multiple(() =>
        {
            Assert.That(Titles(cut), Is.EqualTo(new[] { "Favourites", "B" }), "The saved match keeps Favourites first; only the B stations still match, so C, K and L hide.");
            Assert.That(RowNames(cut, "Favourites"), Is.EqualTo(new[] { "BBC Radio 4" }));
            Assert.That(RowNames(cut, "B"), Is.EqualTo(new[] { "BBC Radio 6 Music" }), "The saved station is excluded from its letter group.");
        });
    }

    [Test]
    public void Zero_match_shows_the_empty_state_without_a_hint()
    {
        var cut = Render(Saved: [Capital], Search: "zzz");

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=stations-empty-message]").TextContent, Is.EqualTo("No stations match"));
            Assert.That(cut.Markup, Does.Not.Contain("Pull down to refresh"), "The owner decided the zero-match state shows the title only, no hint.");
        });
    }

    [Test]
    public void Nothing_saved_shows_the_letter_groups_only()
    {
        var cut = Render();

        Assert.Multiple(() =>
        {
            Assert.That(Titles(cut), Is.EqualTo(new[] { "B", "C", "K", "L" }));
            Assert.That(cut.FindAll("[data-testid^=station-]"), Has.Count.EqualTo(SampleData.Stations.Count));
        });
    }

    [Test]
    public void Saved_station_shows_its_live_record_when_the_list_holds_the_uuid()
    {
        var cut = Render(Stations: [.. SampleData.Stations], Saved: [Capital with { Name = "Capital FM (saved)" }]);

        Assert.That(RowNames(cut, "Favourites"), Is.EqualTo(new[] { "Capital FM" }), "The live record wins over the stale snapshot.");
    }

    [Test]
    public void Saved_station_shows_its_snapshot_when_the_list_lacks_the_uuid()
    {
        var cut = Render(Saved: [Capital with { StationUuid = "uuid-gone", Name = "Gone FM" }]);

        Assert.That(RowNames(cut, "Favourites"), Is.EqualTo(new[] { "Gone FM" }));
    }

    [Test]
    public void more_than_fifty_stations_render_fifty_with_show_more()
    {
        var cut = Render(Stations: Stations(55));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid^=station-]"), Has.Count.EqualTo(50), "the first fifty render, not all fifty-five");
            Assert.That(cut.Find("[data-testid=stations-show-more]").TextContent, Does.Contain("Show more (5 left)"));
        });
    }

    [Test]
    public void show_more_appends_the_rest_and_then_hides()
    {
        var cut = Render(Stations: Stations(55));

        cut.Find("[data-testid=stations-show-more]").Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid^=station-]"), Has.Count.EqualTo(55), "the tap appends the remaining five");
            Assert.That(cut.FindAll("[data-testid=stations-show-more]"), Is.Empty, "and the button goes when nothing is left");
        });
    }

    [Test]
    public void show_more_survives_a_re_render_with_untouched_parameters()
    {
        // The same list, saved and search instances on both renders: the memoized sections and the expanded
        // row count must survive, not reset to the first chunk.
        var stations = Stations(55);
        var saved = Array.Empty<Station>();
        var cut = Render(Stations: stations, Saved: saved);

        cut.Find("[data-testid=stations-show-more]").Click();
        Assert.That(cut.FindAll("[data-testid=stations-show-more]"), Is.Empty, "all fifty-five shown after the tap");

        cut.Render(p => p
            .Add(x => x.Stations, stations)
            .Add(x => x.Saved, saved)
            .Add(x => x.Search, ""));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid^=station-]"), Has.Count.EqualTo(55), "the shown rows survive an untouched re-render");
            Assert.That(cut.FindAll("[data-testid=stations-show-more]"), Is.Empty, "the expanded state is not reset");
        });
    }

    /// <summary>A generated station list of <paramref name="count"/> stations, all under the letter "S", for the
    /// chunking tests; its uuids stay clear of the sample list's.</summary>
    private static IReadOnlyList<Station> Stations(int count) =>
    [
        ..Enumerable.Range(0, count).Select(i => new Station(
            $"uuid-scale-{i:000}",
            $"Station {i:000}",
            $"https://stream.example/scale-{i:000}.mp3",
            null, "MP3", 128, false)),
    ];

    private IRenderedComponent<StationsView> Render(
        IReadOnlyList<Station>? Stations = null,
        IReadOnlyList<Station>? Saved = null,
        string Search = "") =>
        Context.Render<StationsView>(p => p
            .Add(x => x.Stations, Stations ?? [.. SampleData.Stations])
            .Add(x => x.Saved, Saved ?? [])
            .Add(x => x.Search, Search));

    private static IReadOnlyList<string> Titles(IRenderedComponent<StationsView> cut) =>
        cut.FindAll(".section .header span.title").Select(header => header.TextContent).ToList();

    private static IReadOnlyList<string> RowNames(IRenderedComponent<StationsView> cut, string title)
    {
        var section = cut.FindAll(".section").Single(s => s.QuerySelector(".header span.title")!.TextContent == title);
        return section.QuerySelectorAll("span.text").Select(row => row.TextContent).ToList();
    }
}
