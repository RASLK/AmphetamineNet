using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace AmphetamineNet.Services;

/// <summary>Signals that the session must verify its conditions before reapplying requests after a wake.</summary>
internal interface IAwakeResumeSource
{
    bool RequiresReapply { get; }
    event EventHandler? Resumed;

    AppliedAwakeOptions? TryApply(AwakeOptions options, CancellationToken cancellationToken, bool allowReapply);
}

internal sealed class WindowsKeepAwakeProvider : IKeepAwakeProvider, IAwakeResumeSource
{
    private readonly IPowerRequests _powerRequests;
    private readonly IWindowsResumeNotifications _resumeNotifications;
    private SafeFileHandle? _systemRequest;
    private SafeFileHandle? _displayRequest;
    private volatile RequestLifetime? _requestLifetime;
    private bool _disposed;

    public WindowsKeepAwakeProvider() : this(new PowerRequests(), new WindowsResumeNotifications()) { }

    internal WindowsKeepAwakeProvider(IPowerRequests powerRequests, IWindowsResumeNotifications resumeNotifications)
    {
        _powerRequests = powerRequests;
        _resumeNotifications = resumeNotifications;
    }

    public bool SupportsClosedLid => false;
    public bool RequiresReapply => _requestLifetime?.RequiresReapply == true;
    public event EventHandler? Resumed;

    public AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken cancellationToken) =>
        TryApply(options, cancellationToken, allowReapply: true)
        ?? throw new InvalidOperationException("The approved Windows power request was skipped.");

    public AppliedAwakeOptions? TryApply(AwakeOptions options, CancellationToken cancellationToken, bool allowReapply)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        var lifetime = _requestLifetime ??= new RequestLifetime(_resumeNotifications,
            () => Resumed?.Invoke(this, EventArgs.Empty));
        cancellationToken.ThrowIfCancellationRequested();

        if (!lifetime.TryBeginApply(allowReapply, out var retired))
        {
            return null;
        }
        if (retired)
        {
            CloseRetiredRequests();
        }

        _systemRequest ??= Acquire(RequestType.SystemRequired, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            if (options.PreventDisplaySleep)
            {
                _displayRequest ??= Acquire(RequestType.DisplayRequired, cancellationToken);
            }
            else if (_displayRequest is not null)
            {
                // While reconfiguring, retain the handle for a retry if Windows rejects the change.
                _powerRequests.Clear(_displayRequest, RequestType.DisplayRequired);
                _displayRequest.Dispose();
                _displayRequest = null;
            }
        }
        catch (Win32Exception)
        {
            // Return the last confirmed display state while the system request is current.
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new AppliedAwakeOptions(ClosedLid: false, DisplayAwake: !RequiresReapply && _displayRequest is not null);
    }

    public void Release()
    {
        try
        {
            if (_requestLifetime?.End() == true)
            {
                CloseRetiredRequests();
                return;
            }

            try
            {
                Clear(ref _displayRequest, RequestType.DisplayRequired);
            }
            finally
            {
                Clear(ref _systemRequest, RequestType.SystemRequired);
            }
        }
        finally
        {
            _requestLifetime?.Dispose();
            _requestLifetime = null;
        }
    }

    public void Dispose()
    {
        _disposed = true;
        Release();
    }

    private void CloseRetiredRequests()
    {
        // Windows may have ended the requests while leaving their handles open. Closing
        // frees any remaining counts and avoids clearing a count that no longer exists.
        _displayRequest?.Dispose();
        _displayRequest = null;
        _systemRequest?.Dispose();
        _systemRequest = null;
    }

    private SafeFileHandle Acquire(RequestType type, CancellationToken cancellationToken)
    {
        var request = _powerRequests.Create();
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            _powerRequests.Set(request, type);
            return request;
        }
        catch
        {
            request.Dispose();
            throw;
        }
    }

    private void Clear(ref SafeFileHandle? activeRequest, RequestType type)
    {
        using var request = activeRequest;
        activeRequest = null;
        if (request is not null)
        {
            // Closing the handle also frees the request if Windows has already retired it.
            _powerRequests.Clear(request, type);
        }
    }

    internal enum RequestType
    {
        DisplayRequired = 0,
        SystemRequired = 1,
    }

    internal interface IPowerRequests
    {
        SafeFileHandle Create();
        void Set(SafeFileHandle request, RequestType type);
        void Clear(SafeFileHandle request, RequestType type);
    }

    private sealed class RequestLifetime : IDisposable
    {
        private const int Idle = 0;
        private const int ApplyingOrCurrent = 1;
        private const int Retired = 2;

        private readonly IDisposable _registration;
        private int _state;

        public RequestLifetime(IWindowsResumeNotifications notifications, Action resumed)
        {
            _registration = notifications.Subscribe(() =>
            {
                if (Interlocked.CompareExchange(ref _state, Retired, ApplyingOrCurrent) == ApplyingOrCurrent)
                {
                    resumed();
                }
            });
        }

        public bool RequiresReapply => Volatile.Read(ref _state) == Retired;

        public bool TryBeginApply(bool allowReapply, out bool retired)
        {
            if (allowReapply)
            {
                retired = Interlocked.Exchange(ref _state, ApplyingOrCurrent) == Retired;
                return true;
            }

            retired = false;
            // A queued update may have checked its conditions before the wake. Only a
            // verified reapply may replace the retired state and take new requests.
            return Interlocked.CompareExchange(ref _state, ApplyingOrCurrent, Idle) != Retired;
        }

        public bool End() => Interlocked.Exchange(ref _state, Idle) == Retired;

        public void Dispose() => _registration.Dispose();
    }

    private sealed class PowerRequests : IPowerRequests
    {
        public SafeFileHandle Create()
        {
            const uint contextVersion = 0;
            const uint simpleString = 1;
            var context = new ReasonContext
            {
                Version = contextVersion,
                Flags = simpleString,
                Reason = "AmphetamineNet keep-awake session",
            };
            var request = PowerCreateRequest(in context);
            if (request.IsInvalid)
            {
                var error = Marshal.GetLastPInvokeError();
                request.Dispose();
                throw new Win32Exception(error, $"{nameof(PowerCreateRequest)} failed (Win32 error {error}).");
            }

            return request;
        }

        public void Set(SafeFileHandle request, RequestType type)
        {
            if (!PowerSetRequest(request, type))
            {
                var error = Marshal.GetLastPInvokeError();
                throw new Win32Exception(error, $"{nameof(PowerSetRequest)} failed for {type} (Win32 error {error}).");
            }
        }

        public void Clear(SafeFileHandle request, RequestType type)
        {
            if (!PowerClearRequest(request, type))
            {
                var error = Marshal.GetLastPInvokeError();
                throw new Win32Exception(error, $"{nameof(PowerClearRequest)} failed for {type} (Win32 error {error}).");
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ReasonContext
        {
            public uint Version;
            public uint Flags;

            [MarshalAs(UnmanagedType.LPWStr)]
            public string Reason;

            // Pad the simple string pointer to the full size of the native union.
            private uint _unusedReasonId;
            private uint _unusedReasonCount;
            private IntPtr _unusedReasonStrings;
        }

        [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern SafeFileHandle PowerCreateRequest(in ReasonContext context);

        [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PowerSetRequest(SafeFileHandle request, RequestType type);

        [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PowerClearRequest(SafeFileHandle request, RequestType type);
    }
}
