using DabRadio.Core.Services;

namespace DabRadio.App.Services;

/// <summary>The installed app's version, as Android reports it, for the Settings screen.</summary>
public sealed class AppVersion : IAppVersion
{
    public string Version => AppInfo.Current.VersionString;
}
