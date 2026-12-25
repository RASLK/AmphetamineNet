namespace AmphetamineNet.Services;

/// <summary>Requested options for one system sleep inhibitor.</summary>
public readonly record struct AwakeOptions(bool AllowClosedLid, bool PreventDisplaySleep);

/// <summary>The optional requests that the OS accepted in addition to the system request.</summary>
public readonly record struct AppliedAwakeOptions(bool ClosedLid, bool DisplayAwake);

/// <summary>
/// Owns the requests of a single session. Calls are serialized off the UI thread.
/// A failed release must be retryable. A failed apply is followed by release.
/// </summary>
public interface IKeepAwakeProvider : IDisposable
{
    bool SupportsClosedLid { get; }
    AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken cancellationToken);
    void Release();
}

/// <summary>An optional request was lost while the system request is still held.</summary>
public interface IAwakeStatusSource
{
    bool IsProtectionLost { get; }
    event EventHandler? ProtectionLost;
}
