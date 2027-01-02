using DabRadio.E2E.Tests.Screens;
using Reqnroll;

namespace DabRadio.E2E.Tests.Steps;

/// <summary>The theme choice: Settings' segmented control, and the choice sticking across a restart.</summary>
[Binding]
public sealed class SettingsSteps(WebView web)
{
    /// <summary>Whether the Dark radio is the checked one; the property, not the attribute, reads the current state.</summary>
    private const string DarkChecked = """
        return document.querySelector('[data-testid="theme-dark"]').checked;
        """;

    [When(@"I open Settings")]
    public void WhenIOpenSettings()
    {
        web.Tap("settings");
        web.WaitUntil(() => web.Exists("theme"), "Settings did not open");
    }

    /// <summary>Taps the radio and waits for the choice to apply and save, so a restart cannot race the write.</summary>
    [When(@"I choose the Dark theme")]
    public void WhenIChooseTheDarkTheme()
    {
        web.Tap("theme-dark");
        web.Eventually(() => web.Run(DarkChecked), Is.True, "the dark theme did not take");
    }

    [Then(@"the Dark theme is selected")]
    public void ThenTheDarkThemeIsSelected()
    {
        web.Eventually(() => web.Run(DarkChecked), Is.True, "the dark theme was not selected after the restart");
    }
}
