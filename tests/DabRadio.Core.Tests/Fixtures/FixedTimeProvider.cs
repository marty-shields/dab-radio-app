namespace DabRadio.Core.Tests.Fixtures;

/// <summary>A clock that never moves, so a test's timestamps do not depend on when the test runs.</summary>
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
