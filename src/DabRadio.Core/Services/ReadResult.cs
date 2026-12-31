namespace DabRadio.Core.Services;

/// <summary>Why the read failed, when the service knows why; null says nothing more is known.</summary>
public sealed record ReadFailed(string? Reason = null);

public union ReadResult<T>(T, ReadFailed);
