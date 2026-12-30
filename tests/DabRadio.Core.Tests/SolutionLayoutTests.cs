using System.Text.RegularExpressions;

namespace DabRadio.Core.Tests;

/// <summary>The solution's projects all target the framework the repo pins, so no project can drift onto another one.</summary>
public class SolutionLayoutTests
{
    [Test]
    public void Projects_target_pinned_frameworks()
    {
        var projects = Directory.EnumerateFiles(RepoFiles.Root, "*.csproj", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(RepoFiles.Read("Directory.Build.props"), Does.Contain("<NetVersion>net11.0</NetVersion>"));
            foreach (var project in projects)
            {
                // A project with no TargetFramework element inherits $(NetVersion) from Directory.Build.props.
                var match = Regex.Match(File.ReadAllText(project), "<TargetFramework>([^<]+)</TargetFramework>");
                Assert.That(match.Success ? match.Groups[1].Value : "$(NetVersion)",
                    Is.EqualTo("$(NetVersion)").Or.EqualTo("$(NetVersion)-android"), project);
            }
        });
    }
}
