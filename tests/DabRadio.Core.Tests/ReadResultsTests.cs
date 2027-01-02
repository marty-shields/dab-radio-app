using DabRadio.Core.Services;

namespace DabRadio.Core.Tests;

/// <summary>The reason a consumer logs or shows for a failed read: the service's own when it knew one, the shared
/// fallback line when it did not — the line the repeated "Unknown error" ternaries used to re-derive.</summary>
public class ReadResultsTests
{
    [Test]
    public void ReasonOrDefault_takes_the_service_reason()
    {
        Assert.That(new ReadFailed("the stream host refused").ReasonOrDefault, Is.EqualTo("the stream host refused"));
    }

    [Test]
    public void ReasonOrDefault_falls_back_to_the_shared_line_when_the_reason_is_null()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new ReadFailed().ReasonOrDefault, Is.EqualTo(ReadFailed.FallbackReason));
            Assert.That(ReadFailed.FallbackReason, Is.EqualTo("Unknown error"), "the log and display line stays the one consumers used before");
        });
    }
}
