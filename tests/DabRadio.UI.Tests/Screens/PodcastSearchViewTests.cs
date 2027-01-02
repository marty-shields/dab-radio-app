using DabRadio.UI.Screens;
using DabRadio.UI.Stories.Samples;

namespace DabRadio.UI.Tests.Screens;

public class PodcastSearchViewTests : ComponentTestBase
{
    [Test]
    public void Results_render_as_rows_with_name_and_author()
    {
        var cut = Context.Render<PodcastSearchView>(p => p
            .Add(x => x.Results, SampleData.PodcastShows)
            .Add(x => x.Search, "software"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-testid^=podcast-show-]"), Has.Count.EqualTo(3));
            Assert.That(cut.Find("[data-testid=podcast-show-daily-build]").TextContent, Does.Contain("The Daily Build"));
            Assert.That(cut.Find("[data-testid=podcast-show-daily-build]").TextContent, Does.Contain("Software"), "The author shows under the name.");
        });
    }

    [Test]
    public void Favourites_lead_and_are_excluded_from_the_results()
    {
        var cut = Context.Render<PodcastSearchView>(p => p
            .Add(x => x.Favourites, [SampleData.PodcastShows[2]]) // Software Unscripted, also in the results.
            .Add(x => x.Results, SampleData.PodcastShows)
            .Add(x => x.Search, "software"));

        var rows = cut.FindAll("[data-testid^=podcast-show-]").ToList();

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => row.GetAttribute("data-testid")),
                Is.EqualTo(new[] { "podcast-show-unscripted", "podcast-show-daily-build", "podcast-show-hacking" }),
                "The saved show leads its own group and appears once; the rest follow in result order.");
            Assert.That(cut.FindAll(".section .header").Select(h => h.TextContent.Trim()), Is.EqualTo(new[] { "Favourites" }));
        });
    }

    [Test]
    public void Zero_matches_ShowsTheEmptyStateWithoutAHint()
    {
        var cut = Context.Render<PodcastSearchView>(p => p
            .Add(x => x.Results, [])
            .Add(x => x.Search, "zzz"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=podcasts-empty-message]").TextContent, Is.EqualTo("No podcasts match"));
            Assert.That(cut.FindAll("[data-testid=podcasts-empty-hint]"), Is.Empty, "The zero-match state is title-only.");
        });
    }

    [Test]
    public void Loading_ShowsTheSpinner()
    {
        var cut = Context.Render<PodcastSearchView>(p => p
            .Add(x => x.Results, SampleData.PodcastShows)
            .Add(x => x.Loading, true));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=podcasts-loading]"), Is.Not.Null);
            Assert.That(cut.FindAll("[data-testid^=podcast-show-]"), Is.Empty, "Loading replaces the list with the spinner.");
        });
    }

    [Test]
    public async Task Failed_ShowsLoadFailed_and_retry_raises_OnRetry()
    {
        var retried = 0;
        var cut = Context.Render<PodcastSearchView>(p => p
            .Add(x => x.Failed, true)
            .Add(x => x.OnRetry, () => retried++));

        cut.Find("[data-testid=podcasts-failed-retry]").Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=podcasts-failed-error]").TextContent, Is.EqualTo("Couldn't load the podcasts"));
            Assert.That(retried, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task SearchField_raises_OnSearchChanged()
    {
        var searched = new List<string>();
        var cut = Context.Render<PodcastSearchView>(p => p
            .Add(x => x.OnSearchChanged, (string s) => searched.Add(s)));

        cut.Find("[data-testid=podcast-search]").Input("ra");
        await WaitForRendererAsync();

        Assert.That(searched, Is.EqualTo(new[] { "ra" }));
    }

    [Test]
    public async Task SearchField_raises_OnSearchSubmitted_on_the_search_key()
    {
        var submitted = 0;
        var cut = Context.Render<PodcastSearchView>(p => p
            .Add(x => x.OnSearchSubmitted, () => submitted++));

        cut.Find("[data-testid=podcast-search]").Input("software");
        cut.Find("[data-testid=podcast-search]").KeyDown(Key.Enter);
        await WaitForRendererAsync();

        Assert.That(submitted, Is.EqualTo(1), "The search key raises the submit, the keystrokes do not.");
    }

    [Test]
    public async Task Favourites_only_with_an_empty_search_still_show()
    {
        var cut = Context.Render<PodcastSearchView>(p => p
            .Add(x => x.Favourites, SampleData.PodcastShows)
            .Add(x => x.Results, [])
            .Add(x => x.Search, ""));

        Assert.That(cut.FindAll("[data-testid^=podcast-show-]"), Has.Count.EqualTo(3),
            "The Favourites group shows even with no results and an empty field.");
    }
}
