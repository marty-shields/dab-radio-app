using DabRadio.Core.Services;
using DabRadio.UI.Logging;
using DabRadio.UI.Screens;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.JSInterop;

namespace DabRadio.UI.Tests.Screens;

/// <summary>Settings shows the saved theme, saves a new choice through the kit's theme script, and shows the app's version.</summary>
public class SettingsPageTests : ComponentTestBase
{
    private FakeLogger<SettingsPage> logger = null!;

    [SetUp]
    public void SetUp()
    {
        logger = new FakeLogger<SettingsPage>();
        Context.Services.AddSingleton<ILogger<SettingsPage>>(logger);
    }

    [Test]
    public async Task ShowsTheSavedTheme()
    {
        Context.JSInterop.Setup<string>("shieldsTheme.get", _ => true).SetResult("dark");

        var cut = Context.Render<SettingsPage>();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=theme-dark]").HasAttribute("checked"), Is.True);
            Assert.That(cut.Find("[data-testid=theme-phone]").HasAttribute("checked"), Is.False);
        });
    }

    [Test]
    public async Task NoSavedTheme_DefaultsToSystem()
    {
        Context.JSInterop.Setup<string>("shieldsTheme.get", _ => true).SetResult("system");

        var cut = Context.Render<SettingsPage>();
        await WaitForRendererAsync();

        Assert.That(cut.Find("[data-testid=theme-phone]").HasAttribute("checked"), Is.True);
    }

    [Test]
    public async Task TappingDark_SavesTheChoiceAndSelectsIt()
    {
        Context.JSInterop.Setup<string>("shieldsTheme.get", _ => true).SetResult("system");
        Context.JSInterop.Setup<bool>("shieldsTheme.set", _ => true).SetResult(true);
        var cut = Context.Render<SettingsPage>();
        await WaitForRendererAsync();

        cut.Find("[data-testid=theme-dark]").Change(true);
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Context.JSInterop.Invocations["shieldsTheme.set"].Single().Arguments, Is.EqualTo(new object[] { "dark" }));
            Assert.That(cut.Find("[data-testid=theme-dark]").HasAttribute("checked"), Is.True);
        });
    }

    [Test]
    public async Task SaveRefused_KeepsTheChoiceSelectedAndLogsIt()
    {
        Context.JSInterop.Setup<string>("shieldsTheme.get", _ => true).SetResult("system");
        Context.JSInterop.Setup<bool>("shieldsTheme.set", _ => true).SetResult(false);

        var cut = Context.Render<SettingsPage>();
        await WaitForRendererAsync();

        cut.Find("[data-testid=theme-light]").Change(true);
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=theme-light]").HasAttribute("checked"), Is.True, "The choice applies until the app closes.");
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Does.Contain(UiEvent.ThemeNotSaved));
        });
    }

    [Test]
    public async Task ReadFails_ShowsSystemAndLogsTheWarning()
    {
        var exception = new JSException("no storage");
        Context.JSInterop.Setup<string>("shieldsTheme.get", _ => true).SetException(exception);

        var cut = Context.Render<SettingsPage>();
        await WaitForRendererAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-testid=theme-phone]").HasAttribute("checked"), Is.True);
            Assert.That(LoggedEvents.Of(logger).Select(e => e.Id), Does.Contain(UiEvent.ThemeLoadFailed));
            Assert.That(logger.LatestRecord.Exception, Is.SameAs(exception));
        });
    }

    [Test]
    public void ShowsTheAppVersion()
    {
        Context.Services.AddSingleton<IAppVersion>(new FixedAppVersion("9.8.7"));
        var cut = Context.Render<SettingsPage>();

        Assert.That(cut.Find("[data-testid=version]").TextContent, Is.EqualTo("Version 9.8.7"),
            "the page shows the injected version, not a hardcoded one");
    }

    /// <summary>A version distinct from the sample's "1.0.0", so a hardcoded value cannot pass the assertion.</summary>
    private sealed class FixedAppVersion(string version) : IAppVersion
    {
        public string Version { get; } = version;
    }

    [Test]
    public void ShowsTheStationDataAttribution()
    {
        var cut = Context.Render<SettingsPage>();

        Assert.That(cut.Find("[data-testid=attribution]").TextContent, Does.Contain("Station data © radio-browser.info contributors"));
    }

    [Test]
    public async Task Back_GoesHome()
    {
        Context.JSInterop.Setup<string>("shieldsTheme.get", _ => true).SetResult("system");
        var nav = Context.Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("/settings");

        var cut = Context.Render<SettingsPage>();
        await WaitForRendererAsync();

        cut.Find("[data-testid=back]").Click();
        await WaitForRendererAsync();

        Assert.That(nav.Uri, Does.EndWith("/"));
    }
}
