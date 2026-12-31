using System.Security.Cryptography;
using DabRadio.E2E.Tests.Device;
using DabRadio.E2E.Tests.Screens;
using Reqnroll;

namespace DabRadio.E2E.Tests.Steps;

/// <summary>The upgrade check's second half: this build installed over the previous one the run settings name.</summary>
[Binding]
public sealed class UpgradeSteps(WebView web, Native native)
{
    private const string StationRows = "[data-testid^=\"station-\"]";

    [Given(@"the installed app is the previous build")]
    public void InstalledIsThePreviousBuild()
    {
        var adb = AppiumSetup.Adb;
        var previous = AppiumSetup.App.PreviousApk ?? throw new InvalidOperationException("The run settings name no PreviousApk.");
        var path = adb.Shell("pm", "path", AppiumSetup.App.Package)
            .Split('\n')
            .Select(line => line.Trim())
            .FirstOrDefault(line => line.StartsWith("package:"))?["package:".Length..]
            ?? throw new InvalidOperationException($"{AppiumSetup.App.Package} is not installed.");
        var installed = adb.Shell("sha256sum", path).Split(' ')[0];
        var expected = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))).ToLowerInvariant();
        Assert.That(installed, Is.EqualTo(expected), "The installed app is not the build the run named as previous.");
    }

    [When(@"I install this build over it")]
    public void InstallThisBuildOverIt()
    {
        AppiumSetup.Adb.Run("install", "-r", AppiumSetup.App.Apk);
        native.Launch();
    }

    [Then(@"the stations list shows rows")]
    public void StationsListShowsRows()
    {
        web.Tap("add-button");
        web.WaitUntil(() => web.FindAll(StationRows).Count > 0, "no station rows");
    }
}
