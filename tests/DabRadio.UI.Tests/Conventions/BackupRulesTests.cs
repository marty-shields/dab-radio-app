using System.Xml.Linq;

namespace DabRadio.UI.Tests.Conventions;

/// <summary>
/// The backup and extraction rules exclude everything: DAB Radio keeps nothing worth restoring — the station list is public and
/// re-fetched, and the last station is a convenience. The manifest's placeholders pick the rules per build.
/// </summary>
public class BackupRulesTests
{
    private static readonly string[] Domains = ["root", "file", "database", "sharedpref", "external"];

    [TestCase("backup_rules")]
    [TestCase("no_backup")]
    public void Rules_ExcludeEverything(string file)
    {
        var rules = XDocument.Parse(RepoFiles.Read("src", "DabRadio.App", "Platforms", "Android", "Resources", "xml", $"{file}.xml"));

        foreach (var section in new[] { "cloud-backup", "device-transfer" })
        {
            var children = rules.Root!.Element(section)!.Elements().ToList();

            Assert.Multiple(() =>
            {
                Assert.That(children.Select(e => e.Name.LocalName), Is.All.EqualTo("exclude"), $"{file}.xml {section}");
                Assert.That(children.Select(e => (string?)e.Attribute("domain")), Is.EqualTo(Domains), $"{file}.xml {section}");
            });
        }
    }

    [Test]
    public void Manifest_WiresThePlaceholdersTheBuildsFill()
    {
        var manifest = RepoFiles.Read("src", "DabRadio.App", "Platforms", "Android", "AndroidManifest.xml");
        var project = RepoFiles.Read("src", "DabRadio.App", "DabRadio.App.csproj");

        Assert.Multiple(() =>
        {
            Assert.That(manifest, Does.Contain("android:allowBackup=\"${allowBackup}\""));
            Assert.That(manifest, Does.Contain("android:dataExtractionRules=\"@xml/${dataExtractionRules}\""));
            Assert.That(project, Does.Contain("allowBackup=true;dataExtractionRules=backup_rules"));
            Assert.That(project, Does.Contain("allowBackup=false;dataExtractionRules=no_backup"));
        });
    }
}
