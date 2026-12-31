using System.Globalization;
using System.Text.RegularExpressions;
using DabRadio.E2E.Tests.Screens;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium.Android;

namespace DabRadio.E2E.Tests.Device;

/// <summary>
/// Android itself: launching the app and switching to its WebView, and the status bar. Appium runs these on the device
/// from either context.
/// </summary>
public sealed partial class Native(WebView web)
{
    internal const string NativeApp = "NATIVE_APP";
    internal static string WebView => AppiumSetup.App.WebViewContext;

    private static readonly TimeSpan LaunchTimeout = TimeSpan.FromSeconds(30);

    /// <summary>How many launches a scenario gets: a launch can fail because Android's remove-task machinery, which
    /// follows a force-stop or a clearApp, killed the process it just started, or because chromedriver could not attach
    /// to a WebView that is not reachable; either way the next launch starts clean.</summary>
    private const int LaunchAttempts = 3;

    /// <summary>Why the app's WebView isn't debuggable, once a launch in this run has found it.</summary>
    private static string? notDebuggable;

    private static AndroidDriver App => AppiumSetup.Driver;

    /// <summary>
    /// The screen rows the system bars cover, in device pixels, from the visible inset sources in <c>dumpsys window</c>:
    /// the row where the status bar and camera cutout end at the top, and the row where the navigation bar starts at the bottom.
    /// Null when the dump lacks either.
    /// </summary>
    public static (int TopEnd, int BottomStart)? SystemBars()
    {
        var sources = AppiumSetup.Adb.Shell("dumpsys", "window").Split('\n')
            .Select(line => InsetsSource().Match(line))
            .Where(match => match.Success)
            .Select(match => (Type: match.Groups["type"].Value, Top: int.Parse(match.Groups["top"].Value, CultureInfo.InvariantCulture),
                Bottom: int.Parse(match.Groups["bottom"].Value, CultureInfo.InvariantCulture)))
            .ToList();
        var top = sources.Where(s => s.Type != "navigationBars" && s.Top == 0).Select(s => s.Bottom).DefaultIfEmpty().Max();
        var bottom = sources.Where(s => s.Type == "navigationBars" && s.Top > 0).Select(s => s.Top).DefaultIfEmpty().Min();
        return top > 0 && bottom > 0 ? (top, bottom) : null;
    }

    [GeneratedRegex(@"InsetsSource id=\S+ type=(?<type>statusBars|displayCutout|navigationBars) frame=\[\d+,(?<top>\d+)\]\[\d+,(?<bottom>\d+)\] visible=true")]
    private static partial Regex InsetsSource();

    /// <summary>Whether <see cref="Launch"/> has run in this scenario.</summary>
    public bool Launched { get; private set; }

    /// <summary>
    /// Starts or brings back the app and switches to its WebView. Once a launch finds the WebView isn't debuggable, every
    /// later launch in the run fails at once with the reason.
    /// </summary>
    public void Launch()
    {
        if (notDebuggable is not null)
        {
            Assert.Fail(notDebuggable);
        }

        var attached = false;
        for (var attempt = 1; attempt <= LaunchAttempts && !attached; attempt++)
        {
            if (attempt > 1)
            {
                AppiumSetup.Adb.Shell("am", "force-stop", AppiumSetup.App.Package);
            }

            App.Context = NativeApp;
            App.ActivateApp(AppiumSetup.App.Package);
            if (!web.Holds(() => App.Contexts.Contains(WebView), LaunchTimeout))
            {
                // An app still running without a WebView is the not-debuggable case, diagnosed when the loop ends; a
                // gone process was killed by Android's remove-task machinery and the next launch starts clean.
                if (!ProcessGone())
                {
                    break;
                }

                continue;
            }

            try
            {
                App.Context = WebView;
                attached = true;
            }
            catch (WebDriverException)
            {
                // Chromedriver can fail to attach to a WebView that is listed but not reachable ("chrome not
                // reachable"); the session survives it, so the loop force-stops and relaunches to retry.
            }
        }

        if (!attached)
        {
            notDebuggable = NotDebuggable();
            Assert.Fail(notDebuggable ?? $"Timed out: {WebView} didn't appear.");
        }

        Launched = true;
    }

    /// <summary>Whether the package has no running process; <c>pidof</c> reports none with an error exit or empty output.</summary>
    private static bool ProcessGone() =>
        !AppiumSetup.Adb.TryRun(out var pids, "shell", "pidof", AppiumSetup.App.Package) || pids.Trim().Length == 0;

    /// <summary>Why the tests can't reach the app's WebView when the app shows one with no DevTools socket; otherwise null.</summary>
    private static string? NotDebuggable()
    {
        var package = AppiumSetup.App.Package;
        if (!AppiumSetup.Adb.TryRun(out var pids, "shell", "pidof", package) || App.FindElements(By.ClassName("android.webkit.WebView")).Count == 0)
        {
            return null;
        }

        var socket = $"webview_devtools_remote_{pids.Split(' ')[0]}";
        if (AppiumSetup.Adb.Shell("cat", "/proc/net/unix").Contains(socket, StringComparison.Ordinal))
        {
            return null;
        }

        return $"{WebView} didn't appear: {package} shows a WebView but has no DevTools socket ({socket}), so its WebView isn't debuggable. "
            + "The Release app keeps WebView debugging off and relies on a userdebug image making every WebView debuggable; "
            + "a new emulator image or WebView may have changed that (docs/e2e-tests.md).";
    }
}
