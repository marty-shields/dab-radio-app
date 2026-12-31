namespace DabRadio.Core.Services;

/// <summary>The service has logged why the read failed.</summary>
public sealed record ReadFailed(string? Reason = null);

public union ReadResult<T>(T, ReadFailed);
