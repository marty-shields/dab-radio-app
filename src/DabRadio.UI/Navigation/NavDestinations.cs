using Shields.UI.Components.Actions;
using Shields.UI.Components.Layout;

namespace DabRadio.UI.Navigation;

/// <summary>The two bottom-nav tabs, shared by both tab screens so the bar renders the same on each.</summary>
public static class NavDestinations
{
    public static readonly BottomNavItem Radio = new("Radio", IconName.Radio, "nav-radio");

    public static readonly BottomNavItem Podcasts = new("Podcasts", IconName.Podcast, "nav-podcasts");

    public static readonly IReadOnlyList<BottomNavItem> Items = [Radio, Podcasts];

    /// <summary>The route a tab shows: Radio is the app's root, Podcasts its own screen.</summary>
    public static string RouteFor(BottomNavItem item) => item == Radio ? "/" : "/podcasts";
}
