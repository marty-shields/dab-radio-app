using System.Xml.Linq;

namespace DabRadio.UI.Tests;

/// <summary>
/// The Android manifest declares what the app needs beyond the MAUI defaults: playback's permissions and the
/// MediaButtonReceiver the media session's resumption path receives hardware media buttons through.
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
    public void MediaButtonReceiver_Is_Declared()
    {
        var manifest = XDocument.Parse(RepoFiles.Read("src", "DabRadio.App", "Platforms", "Android", "AndroidManifest.xml"));
        var receiver = manifest.Root!.Element("application")!.Elements("receiver")
            .Single(e => (string?)e.Attribute(Android + "name") == "androidx.media3.session.MediaButtonReceiver");

        Assert.Multiple(() =>
        {
            Assert.That((string?)receiver.Attribute(Android + "exported"), Is.EqualTo("true"));
            Assert.That(receiver.Elements("intent-filter").Elements("action")
                    .Select(action => (string?)action.Attribute(Android + "name")),
                Has.Member("android.intent.action.MEDIA_BUTTON"));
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
