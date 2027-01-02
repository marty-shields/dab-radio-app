namespace DabRadio.Core.Services;

/// <summary>Why the read failed, when the service knows why; null says nothing more is known.</summary>
public sealed record ReadFailed(string? Reason = null)
{
    /// <summary>The line a consumer logs or shows when the failure knew no reason.</summary>
    public const string FallbackReason = "Unknown error";

    /// <summary>The service's reason, or <see cref="FallbackReason"/> when it gave none.</summary>
    public string ReasonOrDefault => Reason ?? FallbackReason;
}

public union ReadResult<T>(T, ReadFailed);
