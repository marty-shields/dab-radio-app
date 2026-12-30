using DabRadio.Core.Services;

namespace DabRadio.UI.Stories.Samples;

/// <summary>The version the stories show, so they never follow the build's.</summary>
public sealed class SampleAppVersion : IAppVersion
{
    public string Version => "1.0.0";
}
