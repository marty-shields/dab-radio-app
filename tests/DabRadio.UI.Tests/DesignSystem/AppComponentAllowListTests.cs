namespace DabRadio.UI.Tests.DesignSystem;

/// <summary>
/// This repo holds no custom UI elements: general components come from the Shields.UI kit (app-ui-kit), and the app holds screens and the
/// few app-only components listed here, each with a reason. A new <c>*.razor</c> file, or a <c>ComponentBase</c> class, in DabRadio.UI or
/// DabRadio.App fails until it is on the list, and a listed component that is gone fails too, so the list stays exact.
/// A reason starting "kit gap" names what the kit lacks and what the app does meanwhile.
/// </summary>
public class AppComponentAllowListTests
{
    private const string Rule = "This repo holds no custom UI elements: use a kit component, or ask for one in https://github.com/marty-shields/app-ui-kit "
        + "(see AGENTS.md and docs/dev-setup-build.md, 'No custom UI elements'). Only a screen or a truly app-only component goes on the allow-list, with a one-line reason.";

    internal static readonly IReadOnlyDictionary<string, string> Allowed = new Dictionary<string, string>
    {
        // Screens (DabRadio.UI)
        ["HomePage"] = "screen page: the tuned station, or nothing yet",
        ["HomeView"] = "screen: the tuned station",
        ["StationsPage"] = "screen page: the station list",
        ["StationsView"] = "screen: the alphabetical station list",
        ["PodcastPage"] = "screen page: the Podcasts tab, the playing episode",
        ["PodcastView"] = "screen: the Podcasts tab, episode card and saved shows",
        ["PodcastSearchPage"] = "screen page: the podcast search",
        ["PodcastSearchView"] = "screen: the podcast search, saved shows and iTunes results",
        ["PodcastEpisodesPage"] = "screen page: a show's episode list",
        ["PodcastEpisodesView"] = "screen: a show's episode list",
        ["SettingsPage"] = "screen page: settings",
        ["SettingsView"] = "screen: settings",
        // Pages and host (DabRadio.App)
        ["Routes"] = "router: this app's routes and layout",
        ["SystemBarInsets"] = "Android-only host bridge: sets the status and navigation bar insets (a ComponentBase with no markup)",
    };

    [Test]
    public void EveryAppComponent_IsOnTheAllowList()
    {
        Assert.That(Names().Except(Allowed.Keys).Order(), Is.Empty, Rule);
    }

    [Test]
    public void EveryAllowListEntry_IsAComponentThatExists()
    {
        Assert.That(Allowed.Keys.Except(Names()).Order(), Is.Empty, "remove the entry: the component is gone");
    }

    [Test]
    public void EveryAllowListEntry_HasAOneLineReason()
    {
        Assert.That(Allowed.Where(entry => string.IsNullOrWhiteSpace(entry.Value) || entry.Value.Contains('\n')).Select(entry => entry.Key), Is.Empty);
    }

    [Test]
    public void NoTwoComponentsShareAName_SoTheListKeysAreUnambiguous()
    {
        var repeated = AppComponents.Found().GroupBy(component => component.Name).Where(group => group.Count() > 1)
            .Select(group => $"{group.Key}: {string.Join(", ", group.Select(component => component.Path))}");

        Assert.That(repeated, Is.Empty, "rename one: the allow-list is keyed by component name");
    }

    private static IEnumerable<string> Names() => AppComponents.Found().Select(component => component.Name);
}
