using AngleSharp.Dom;
using Microsoft.AspNetCore.Components;

namespace DabRadio.UI.Tests;

/// <summary>Finds the kit's swipe chips, which carry no data-testid of their own and sit next to the row they act on.</summary>
public static class SwipeChips
{
    /// <summary>The row's one swipe chip, the button the row's actions render as.</summary>
    public static IElement Chip<TComponent>(IRenderedComponent<TComponent> cut, string testId)
        where TComponent : IComponent =>
        Host(cut, testId).QuerySelector(".act")!;

    /// <summary>The row's swipe chips, in render order.</summary>
    public static IReadOnlyList<IElement> Chips<TComponent>(IRenderedComponent<TComponent> cut, string testId)
        where TComponent : IComponent =>
        Host(cut, testId).QuerySelectorAll(".act").ToArray();

    /// <summary>The row's chip with the given label.</summary>
    public static IElement Chip<TComponent>(IRenderedComponent<TComponent> cut, string testId, string label)
        where TComponent : IComponent =>
        Chips(cut, testId).Single(chip => chip.QuerySelector(".label")!.TextContent == label);

    /// <summary>The row's swipe host, the element that carries the chip strip next to the row.</summary>
    private static IElement Host<TComponent>(IRenderedComponent<TComponent> cut, string testId)
        where TComponent : IComponent =>
        cut.FindAll("[data-listrow]").Single(h => h.QuerySelector($"[data-testid={testId}]") is not null);
}
