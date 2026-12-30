using System.Text.RegularExpressions;
using DabRadio.UI.Screens;
using Microsoft.AspNetCore.Components;

namespace DabRadio.UI.Tests.Stories;

public partial class StoryCoverageTests
{
    private static readonly Type[] UiTypes = typeof(HomeView).Assembly.GetExportedTypes();

    private static IEnumerable<TestCaseData> Views() =>
        UiTypes
            .Where(t => typeof(IComponent).IsAssignableFrom(t) && t.Namespace == "DabRadio.UI.Screens" && t.Name.EndsWith("View"))
            .Select(t => new TestCaseData(t.Name).SetArgDisplayNames(t.Name));

    [TestCaseSource(nameof(Views))]
    public void View_IsShownByAScreenStory(string name)
    {
        Assert.That(StoriesFiles("Screens").SelectMany(f => f.Shown), Has.Member(name));
    }

    [Test]
    public void ScreenStories_ShowOnlyViews()
    {
        var views = Views().Select(v => (string)v.Arguments[0]!).ToHashSet();

        Assert.That(StoriesFiles("Screens").SelectMany(f => f.Shown).Where(s => !views.Contains(s)), Is.Empty);
    }

    [Test]
    public void Stories_AreInFoundationsComponentsOrScreens()
    {
        var titles = StoriesFiles("").Select(f => f.Title.Split('/')[1]).Distinct();

        Assert.That(titles, Is.SubsetOf(new[] { "Foundations", "Components", "Screens" }));
    }

    /// <summary>
    /// The stories files in a folder under Stories: title, TComponent, and the component each story's template starts with and
    /// any view in its overlay.
    /// </summary>
    private static IEnumerable<(string Title, string Component, IReadOnlyList<string> Shown)> StoriesFiles(string folder) =>
        RepoFiles.Find("*.stories.razor", "src", "DabRadio.UI.Stories", "Stories", folder)
            .Select(file => (file, source: File.ReadAllText(file)))
            .Select(f => (
                StoryFiles.Title(f.file),
                TComponent().Match(f.source).Groups[1].Value,
                (IReadOnlyList<string>)Shown().Matches(f.source).Concat(ShownOver().Matches(f.source)).Select(m => m.Groups[1].Value).ToList()));

    [GeneratedRegex(@"<Stories TComponent=""([A-Za-z]+)(?:<[^""]*>)?""")]
    private static partial Regex TComponent();

    [GeneratedRegex(@"<Template>\s*(?:@\{[^\n]*\}\s*)?<([A-Za-z]+)")]
    private static partial Regex Shown();

    /// <summary>A view shown in a screen's overlay, e.g. a detail view above the stations list.</summary>
    [GeneratedRegex(@"<Overlay>\s*<([A-Za-z]+View)\b")]
    private static partial Regex ShownOver();
}
