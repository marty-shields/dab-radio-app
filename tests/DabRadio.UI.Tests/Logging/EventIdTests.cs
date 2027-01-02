using System.Text.RegularExpressions;
using DabRadio.UI.Logging;

namespace DabRadio.UI.Tests.Logging;

/// <summary>
/// Event ids are named values: <c>UiEvent</c> 2000–4999 here, <c>AppEvent</c> 5000+ (the App can't be referenced, so its file is read),
/// <c>CoreEvent</c> in Core.Tests. Values are unique and fixed.
/// </summary>
public partial class EventIdTests
{
    [Test]
    public void UiEvent_ValuesAreUnique() =>
        Assert.That(Enum.GetValues<UiEvent>().Select(e => (int)e), Is.Unique);

    [Test]
    public void UiEvent_ValuesAreInTheUisRange() =>
        Assert.That(Enum.GetValues<UiEvent>().Select(e => (int)e), Is.All.InRange(2000, 4999));

    [Test]
    public void UiEvent_ValuesAreFixed() =>
        Assert.That(Enum.GetValues<UiEvent>().ToDictionary(e => e, e => (int)e), Is.EqualTo(new Dictionary<UiEvent, int>
        {
            [UiEvent.StationsLoadFailed] = 2101,
            [UiEvent.ThemeLoadFailed] = 2201,
            [UiEvent.ThemeNotSaved] = 2202,
            [UiEvent.ThemeSaveFailed] = 2203,
            [UiEvent.PodcastsSearchFailed] = 2301,
            [UiEvent.PodcastEpisodesLoadFailed] = 2302,
            [UiEvent.PodcastDownloadFailed] = 2304,
            [UiEvent.PodcastEpisodeTooLarge] = 2305,
            [UiEvent.PodcastDownloadEvicted] = 2306,
        }));

    [Test]
    public void AppEvent_ValuesAreUniqueAndInTheAppsRange()
    {
        var values = AppEvents().Values;

        Assert.Multiple(() =>
        {
            Assert.That(values, Is.Not.Empty);
            Assert.That(values, Is.Unique);
            Assert.That(values, Is.All.GreaterThanOrEqualTo(5000));
        });
    }

    [Test]
    public void AppEvent_ValuesAreFixed() =>
        Assert.That(AppEvents(), Is.EqualTo(new Dictionary<string, int>
        {
            ["ProcessStarted"] = 5001,
            ["PreviousExit"] = 5002,
            ["PreviousExitAbnormal"] = 5003,
            ["NoPreviousExit"] = 5004,
            ["ActivityCreated"] = 5011,
            ["ActivityStopped"] = 5012,
            ["ActivityDestroyed"] = 5013,
            ["ActivityStarted"] = 5014,
            ["TrimMemory"] = 5021,
            ["UnhandledException"] = 5031,
            ["UnobservedTaskException"] = 5033,
            ["UrlBlocked"] = 5041,
            ["PlayRequested"] = 5051,
            ["PlaybackStarted"] = 5052,
            ["PlaybackFailed"] = 5053,
            ["ServiceStarted"] = 5054,
            ["StreamResolveFallback"] = 5056,
            ["StateRepublished"] = 5057,
        }));

    /// <summary>Each <c>AppEvent</c> member's name and value, read from the enum body of its source file, so
    /// comments outside the enum can never pose as members.</summary>
    private static Dictionary<string, int> AppEvents() =>
        Member().Matches(EnumBody().Match(RepoFiles.Read("src", "DabRadio.App", "Logging", "AppEvent.cs")).Groups["body"].Value)
            .ToDictionary(m => m.Groups[1].Value, m => int.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture));

    [GeneratedRegex("""enum AppEvent\s*\{(?<body>[^}]*)\}""")]
    private static partial Regex EnumBody();

    [GeneratedRegex(@"(\w+)\s*=\s*(\d+)")]
    private static partial Regex Member();
}
