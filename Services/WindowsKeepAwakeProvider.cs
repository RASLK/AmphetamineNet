using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace AmphetamineNet.Services;

internal sealed class WindowsKeepAwakeProvider : IKeepAwakeProvider
{
    private readonly IPowerRequests _powerRequests;
    private SafeFileHandle? _systemRequest;
    private SafeFileHandle? _displayRequest;
    private bool _disposed;

    public WindowsKeepAwakeProvider() : this(new PowerRequests()) { }

    internal WindowsKeepAwakeProvider(IPowerRequests powerRequests)
    {
        _powerRequests = powerRequests;
    }

    public bool SupportsClosedLid => false;

    public AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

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
            // The separate system request is still valid. Return the last confirmed display state.
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new AppliedAwakeOptions(ClosedLid: false, DisplayAwake: _displayRequest is not null);
    }

    public void Release()
    {
        try
        {
            Clear(ref _displayRequest, RequestType.DisplayRequired);
        }
        finally
        {
            Clear(ref _systemRequest, RequestType.SystemRequired);
        }
    }

    public void Dispose()
    {
        _disposed = true;
        Release();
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
