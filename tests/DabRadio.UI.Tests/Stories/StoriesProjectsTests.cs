using System.Xml.Linq;
using DabRadio.Core.Services;
using DabRadio.UI.Playback;
using DabRadio.UI.Stories.Samples;
using Microsoft.Extensions.DependencyInjection;

namespace DabRadio.UI.Tests.Stories;

/// <summary>
/// DabRadio.UI.Stories is a Razor class library of stories and sample data; DabRadio.UI.Stories.Host is the thin
/// WebAssembly site that serves it.
/// </summary>
public class StoriesProjectsTests
{
    private const string Library = "DabRadio.UI.Stories";
    private const string Host = "DabRadio.UI.Stories.Host";

    [Test]
    public void Library_IsARazorClassLibrary()
    {
        Assert.That(Sdk(Library), Is.EqualTo("Microsoft.NET.Sdk.Razor"));
    }

    private static readonly string[] HostFiles =
    [
        "Program.cs",
        "App.razor",
        "wwwroot/index.html",
        "wwwroot/iframe.html",
        "Properties/launchSettings.json",
    ];

    [TestCaseSource(nameof(HostFiles))]
    public void Library_HoldsNoHostFile(string file)
    {
        Assert.That(File.Exists(RepoFiles.PathOf("src", Library, file)), Is.False);
    }

    [Test]
    public void Host_IsTheWebAssemblySiteOverTheLibrary()
    {
        var project = Project(Host);

        Assert.That(Sdk(Host), Is.EqualTo("Microsoft.NET.Sdk.BlazorWebAssembly"));
        Assert.That(
            project.Descendants("ProjectReference").Select(r => (string?)r.Attribute("Include")),
            Is.EqualTo(new[] { @"..\DabRadio.UI.Stories\DabRadio.UI.Stories.csproj" }));
        foreach (var file in HostFiles)
        {
            Assert.That(File.Exists(RepoFiles.PathOf("src", Host, file)), Is.True, file);
        }
    }

    [Test]
    public void Host_ServesOnPort5056()
    {
        Assert.That(RepoFiles.Read("src", Host, "Properties", "launchSettings.json"), Does.Contain("http://localhost:5056"));
    }

    [Test]
    public void Host_RegistersTheSamplesAndGivesBlazingStoryTheLibrary()
    {
        Assert.That(RepoFiles.Read("src", Host, "Program.cs"), Does.Contain("builder.Services.AddDabRadioStorySamples();"));
        Assert.That(
            RepoFiles.Read("src", Host, "App.razor"),
            Does.Contain("Assemblies=\"[typeof(StorySampleServices).Assembly]\""));
    }

    [Test]
    public void Host_HasNoDirectKitPackageReference()
    {
        var hostPackages = Project(Host).Descendants("PackageReference").Select(r => (string?)r.Attribute("Include"));

        Assert.That(hostPackages, Has.None.StartsWith("Shields."));
    }

    [Test]
    public void AddDabRadioStorySamples_RegistersTheSampleServices()
    {
        var services = new ServiceCollection();

        using var provider = services.AddDabRadioStorySamples().BuildServiceProvider();

        Assert.Multiple(() =>
        {
            Assert.That(services.Select(d => d.Lifetime), Has.All.EqualTo(ServiceLifetime.Singleton));
            Assert.That(provider.GetRequiredService<IStationCache>(), Is.TypeOf<SampleStationCache>());
            Assert.That(provider.GetRequiredService<IStationPlayer>(), Is.TypeOf<FakeStationPlayer>());
            Assert.That(provider.GetRequiredService<ILastStationStore>(), Is.TypeOf<SampleLastStationStore>());
            Assert.That(provider.GetRequiredService<IAppVersion>(), Is.TypeOf<SampleAppVersion>());
        });
    }

    private static XElement Project(string name) =>
        XDocument.Parse(RepoFiles.Read("src", name, $"{name}.csproj")).Root!;

    private static string? Sdk(string name) => (string?)Project(name).Attribute("Sdk");
}
