using System.Xml.Linq;

namespace DabRadio.UI.Tests;

/// <summary>
/// The Android manifest declares only what the scaffold needs. Playback's permissions (and any media or foreground-service
/// permissions) arrive with the playback task, not the scaffold.
/// </summary>
public class AndroidManifestTests
{
    private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";

    [Test]
    public void No_media_permissions_before_playback()
    {
        var manifest = XDocument.Parse(RepoFiles.Read("src", "DabRadio.App", "Platforms", "Android", "AndroidManifest.xml"));

        Assert.That(manifest.Descendants("uses-permission").Select(e => (string?)e.Attribute("name")), Is.Empty,
            "The scaffold declares no permissions: they arrive with the playback task (plan 01-scaffold-dab-radio-app, requirement 9).");
    }

    [Test]
    public void Application_WiresTheIconAndTheBackupPlaceholders()
    {
        var manifest = XDocument.Parse(RepoFiles.Read("src", "DabRadio.App", "Platforms", "Android", "AndroidManifest.xml"));
        var application = manifest.Root!.Element("application")!;

        Assert.Multiple(() =>
        {
            Assert.That((string?)application.Attribute(Android + "icon"), Is.EqualTo("@mipmap/appicon"));
            Assert.That((string?)application.Attribute(Android + "allowBackup"), Is.EqualTo("${allowBackup}"));
            Assert.That((string?)application.Attribute(Android + "dataExtractionRules"), Is.EqualTo("@xml/${dataExtractionRules}"));
        });
    }
}
