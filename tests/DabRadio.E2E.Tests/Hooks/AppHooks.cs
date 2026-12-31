using DabRadio.E2E.Tests.Device;
using Reqnroll;

namespace DabRadio.E2E.Tests.Hooks;

/// <summary>
/// Before each scenario: fails if the device is locked and clears the app's data, so each scenario starts as a fresh
/// install. Before the first step, launches the app and switches to its WebView.
/// A failed scenario saves its files to <c>&lt;run&gt;/&lt;nn&gt;-&lt;scenario&gt;/</c> and attaches them.
/// </summary>
[Binding]
public sealed class AppHooks(ScenarioContext scenario, Native native)
{
    private static int scenarioCount;

    private string folder = "";
    private long serverLogStart;

    [BeforeScenario(Order = 0)]
    public void StartApp()
    {
        var number = $"{++scenarioCount:00}";
        var name = FileName(scenario.ScenarioInfo.Title);
        folder = Path.Combine(AppiumSetup.RunFolder, $"{number}-{name}");
        serverLogStart = new FileInfo(AppiumSetup.ServerLog).Length;
        TestContext.Progress.WriteLine($"E2E {Path.GetFileName(AppiumSetup.RunFolder)}/{number} {scenario.ScenarioInfo.Title}");

        var app = AppiumSetup.Driver;
        app.Context = Native.NativeApp;
        if (app.IsLocked())
        {
            throw new InvalidOperationException("The device is locked: unlock it and run again.");
        }

        app.ExecuteScript("mobile: clearApp", new Dictionary<string, object> { ["appId"] = AppiumSetup.App.Package });

        // pm clear takes runtime permissions back with the app's data, so the grant follows it: without
        // POST_NOTIFICATIONS the app's first playback raises its permission dialog, which no scenario exercises
        // and which lingers over the screen when the restart scenarios kill the app.
        if (!AppiumSetup.Adb.TryRun(out var grant, "shell", "pm", "grant", AppiumSetup.App.Package, "android.permission.POST_NOTIFICATIONS"))
        {
            TestContext.Progress.WriteLine($"Couldn't grant POST_NOTIFICATIONS: {grant}");
        }
    }

    [BeforeStep]
    public void LaunchApp()
    {
        if (!native.Launched)
        {
            native.Launch();
        }
    }

    [AfterScenario]
    public void SaveFailure()
    {
        if (scenario.TestError is null)
        {
            return;
        }

        var app = AppiumSetup.Driver;
        Directory.CreateDirectory(folder);
        Save("appium.log", path => File.WriteAllText(path, ServerLogSinceStart()));
        Save("page source", () => app.Context == Native.WebView ? "webview.html" : "native.xml", path => File.WriteAllText(path, app.PageSource));
        Save("screen.png", path =>
        {
            app.Context = Native.NativeApp;
            app.GetScreenshot().SaveAsFile(path);
        });
        Save("dabradio.log", path => File.WriteAllBytes(path, app.PullFile(AppiumSetup.App.LogPath)));
    }

    /// <summary>Characters replaced in a failed scenario's folder name, with control characters and spaces: those Windows or Actions artifacts don't allow.</summary>
    private static readonly char[] InvalidFileNameChars = ['"', '<', '>', ':', '|', '?', '*', '\\', '/'];

    private static string FileName(string title)
    {
        var name = new string(title.Select(c => InvalidFileNameChars.Contains(c) || char.IsControl(c) || c == ' ' ? '-' : c).ToArray());
        return name.Length > 60 ? name[..60] : name;
    }

    private void Save(string fileName, Action<string> write) => Save(fileName, () => fileName, write);

    /// <summary>Writes one file and attaches it; a failure is written to the test output instead.</summary>
    private void Save(string description, Func<string> fileName, Action<string> write)
    {
        try
        {
            var path = Path.Combine(folder, fileName());
            write(path);
            TestContext.AddTestAttachment(path);
        }
        catch (Exception e)
        {
            TestContext.Progress.WriteLine($"Couldn't save {description}: {e.Message}");
        }
    }

    private string ServerLogSinceStart()
    {
        using var stream = new FileStream(AppiumSetup.ServerLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        stream.Seek(serverLogStart, SeekOrigin.Begin);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
