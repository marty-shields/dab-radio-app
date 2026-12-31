using DabRadio.Core.Domain;
using DabRadio.Core.Services;
using DabRadio.UI.Screens;
using DabRadio.UI.Stories.Samples;
using Microsoft.AspNetCore.Components;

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
}
