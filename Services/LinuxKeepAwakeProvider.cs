using Microsoft.Win32.SafeHandles;
using Tmds.DBus.Protocol;

namespace AmphetamineNet.Services;

internal sealed class LinuxKeepAwakeProvider : IKeepAwakeProvider, IAwakeStatusSource
{
    private readonly ILinuxInhibitors _inhibitors;
    private IDisposable? _system;
    private DisplayInhibitor? _display;
    private CancellationTokenRegistration _displayLossRegistration;
    private bool _disposed;

    public LinuxKeepAwakeProvider() : this(new LinuxInhibitors()) { }

    internal LinuxKeepAwakeProvider(ILinuxInhibitors inhibitors)
    {
        _inhibitors = inhibitors;
    }

    public bool SupportsClosedLid => false;

    public bool IsProtectionLost => Volatile.Read(ref _display)?.ProtectionLost.IsCancellationRequested is true;

    public event EventHandler? ProtectionLost;

    public AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        _system ??= _inhibitors.InhibitSleep(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        if (!options.PreventDisplaySleep || IsProtectionLost)
        {
            ReleaseDisplay();
        }

        if (options.PreventDisplaySleep && _display is null)
        {
            var display = _inhibitors.TryInhibitDisplay(cancellationToken);
            Volatile.Write(ref _display, display);
            if (display is not null)
            {
                _displayLossRegistration = display.ProtectionLost.UnsafeRegister(static (state, _) =>
                {
                    var owner = ((LinuxKeepAwakeProvider Provider, DisplayInhibitor Lease))state!;
                    ThreadPool.UnsafeQueueUserWorkItem(static owner => owner.Provider.ReportLoss(owner.Lease), owner, preferLocal: false);
                }, (this, display));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new AppliedAwakeOptions(ClosedLid: false, DisplayAwake: _display is not null && !IsProtectionLost);
    }

    public void Release()
    {
        try
        {
            ReleaseDisplay();
        }
        finally
        {
            _system?.Dispose();
            _system = null;
        }
    }

    public void Dispose()
    {
        _disposed = true;
        Release();
    }

    private void ReleaseDisplay()
    {
        _displayLossRegistration.Dispose();
        _displayLossRegistration = default;
        _display?.Dispose();
        Volatile.Write(ref _display, null);
    }

    private void ReportLoss(DisplayInhibitor display)
    {
        if (ReferenceEquals(Volatile.Read(ref _display), display))
        {
            ProtectionLost?.Invoke(this, EventArgs.Empty);
        }
    }

    internal sealed class DisplayInhibitor(IDisposable connection, CancellationToken protectionLost) : IDisposable
    {
        public CancellationToken ProtectionLost { get; } = protectionLost;

        public void Dispose() => connection.Dispose();
    }

    internal interface ILinuxInhibitors
    {
        IDisposable InhibitSleep(CancellationToken cancellationToken);
        DisplayInhibitor? TryInhibitDisplay(CancellationToken cancellationToken);
    }

    private sealed class LinuxInhibitors : ILinuxInhibitors
    {
        private const string AppName = "AmphetamineNet";
        private const string Reason = "Keep-awake session";
        private const string Login = "org.freedesktop.login1";
        private const string ScreenSaver = "org.freedesktop.ScreenSaver";

        public IDisposable InhibitSleep(CancellationToken cancellationToken) =>
            InhibitSleepAsync(cancellationToken).GetAwaiter().GetResult();

        public DisplayInhibitor? TryInhibitDisplay(CancellationToken cancellationToken) =>
            TryInhibitDisplayAsync(cancellationToken).GetAwaiter().GetResult();

        private static async Task<SafeFileHandle> InhibitSleepAsync(CancellationToken cancellationToken)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(4));

            try
            {
                using var connection = new DBusConnection(DBusAddress.System ?? throw new InvalidOperationException("The system D-Bus address is unavailable."));
                // Disposing aborts the pending D-Bus call, including a stalled authentication handshake.
                using var abort = timeout.Token.UnsafeRegister(static state => ((DBusConnection)state!).Dispose(), connection);
                await connection.ConnectAsync().ConfigureAwait(false);
                var handle = await connection.CallMethodAsync(CreateSleepRequest(connection), static (message, _) =>
                {
                    if (message.SignatureAsString != "h" || message.UnixFdCount != 1)
                    {
                        throw new DBusReadException("Invalid logind inhibitor reply.");
                    }

                    return message.GetBodyReader().ReadHandle<SafeFileHandle>();
                }).ConfigureAwait(false);

                // The descriptor owns the inhibitor after the system bus connection is closed.
                abort.Dispose();
                if (!handle.IsInvalid && !timeout.IsCancellationRequested)
                {
                    return handle;
                }

                handle.Dispose();
                throw new DBusReadException("The logind inhibitor descriptor is unavailable.");
            }
            catch (Exception) when (timeout.IsCancellationRequested)
            {
                cancellationToken.ThrowIfCancellationRequested();
                throw new TimeoutException("Timed out waiting for the system sleep inhibitor.");
            }
            catch (DBusExceptionBase)
            {
                throw new InvalidOperationException("Could not acquire the system sleep inhibitor from systemd-logind.");
            }
        }

        private static async Task<DisplayInhibitor?> TryInhibitDisplayAsync(CancellationToken cancellationToken)
        {
            // Read the current session address directly. The library's X11 fallback is synchronous.
            var address = Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS");
            if (string.IsNullOrEmpty(address))
            {
                return null;
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            var connection = new DBusConnection(address);
            var transferred = false;
            try
            {
                using var abort = timeout.Token.UnsafeRegister(static state => ((DBusConnection)state!).Dispose(), connection);
                await connection.ConnectAsync().ConfigureAwait(false);
                if (connection.UniqueName is null)
                {
                    return null;
                }

                var sender = await connection.CallMethodAsync(CreateDisplayRequest(connection), static (message, _) =>
                {
                    if (message.SignatureAsString != "u")
                    {
                        throw new DBusReadException("Invalid ScreenSaver inhibitor reply.");
                    }

                    message.GetBodyReader().ReadUInt32();
                    return message.SenderAsString;
                }).ConfigureAwait(false);

                // The watcher belongs to the dedicated connection and is removed when it is closed.
                var watcher = await connection.WatchNameOwnerAsync(ScreenSaver).ConfigureAwait(false);
                var owner = watcher.GetCurrentOwner();
                if (owner is null || NameOwnerWatcher.GetOwnerBusName(owner) != sender)
                {
                    return null;
                }

                var protectionLost = watcher.GetOwnerChangedCancellationToken(owner);
                abort.Dispose();
                if (timeout.IsCancellationRequested || protectionLost.IsCancellationRequested)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    return null;
                }

                var inhibitor = new DisplayInhibitor(connection, protectionLost);
                transferred = true;
                return inhibitor;
            }
            catch (Exception) when (timeout.IsCancellationRequested)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return null;
            }
            catch (DBusExceptionBase)
            {
                return null;
            }
            finally
            {
                if (!transferred)
                {
                    // This also releases a cookie created by a reply that arrived too late.
                    connection.Dispose();
                }
            }
        }

        private static MessageBuffer CreateSleepRequest(DBusConnection connection)
        {
            using var writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(destination: Login, path: "/org/freedesktop/login1", @interface: Login + ".Manager", member: "Inhibit", signature: "ssss");
            writer.WriteString("sleep");
            writer.WriteString(AppName);
            writer.WriteString(Reason);
            writer.WriteString("block");
            return writer.CreateMessage();
        }

        private static MessageBuffer CreateDisplayRequest(DBusConnection connection)
        {
            using var writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(destination: ScreenSaver, path: "/org/freedesktop/ScreenSaver", @interface: ScreenSaver, member: "Inhibit", signature: "ss");
            writer.WriteString(AppName);
            writer.WriteString(Reason);
            return writer.CreateMessage();
        }
    }
}
