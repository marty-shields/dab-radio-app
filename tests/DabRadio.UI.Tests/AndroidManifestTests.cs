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
    public void Media_permissions_are_declared_for_playback()
    {
        var manifest = XDocument.Parse(RepoFiles.Read("src", "DabRadio.App", "Platforms", "Android", "AndroidManifest.xml"));
        var android = "http://schemas.android.com/apk/res/android";

        var perms = manifest.Descendants("uses-permission")
            .Select(e => (string?)e.Attribute(XName.Get("name", android)))
            .ToList();
        Assert.Multiple(() =>
        {
            Assert.That(perms, Has.Member("android.permission.INTERNET"));
            Assert.That(perms, Has.Member("android.permission.FOREGROUND_SERVICE_MEDIA_PLAYBACK"));
            Assert.That(perms, Has.Member("android.permission.POST_NOTIFICATIONS"));
        });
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
