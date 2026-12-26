namespace AmphetamineNet.Services;

internal sealed class LinuxShortcuts : IDisposable
{
    internal const string ToggleId = "toggle-session";
    internal const string ExtendId = "extend-session";

    private readonly object _gate = new();
    private readonly ILinuxShortcutsPortal _portal;
    private readonly Action<Action> _post;
    private readonly Action _toggle;
    private readonly Action _extend;
    private readonly bool _supportsConfiguration;
    private readonly HashSet<string> _requested;
    private IReadOnlyDictionary<string, string?>? _bindings;
    private volatile bool _committed;
    private int _lost;
    private bool _disposed;

    private LinuxShortcuts(
        ILinuxShortcutsPortal portal,
        Action<Action> post,
        Action toggle,
        Action extend,
        bool supportsConfiguration,
        LinuxShortcutRequest[] requests)
    {
        _portal = portal;
        _post = post;
        _toggle = toggle;
        _extend = extend;
        _supportsConfiguration = supportsConfiguration;
        _requested = requests.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
    }

    internal bool IsActive
    {
        get => _committed && Volatile.Read(ref _lost) == 0;
    }

    internal bool CanConfigure => _supportsConfiguration && IsActive;
    internal string? ToggleTrigger => GetTrigger(ToggleId);
    internal string? ExtendTrigger => GetTrigger(ExtendId);
    internal event EventHandler? Changed;

    internal static Task<LinuxShortcuts?> TryRegisterAsync(
        Action toggle,
        Action extend,
        CancellationToken token,
        bool onlyExisting = false,
        string toggleDescription = "Start or stop a session",
        string extendDescription = "Extend the session")
    {
        // Avoid the library's synchronous X11 session-address fallback.
        var address = OperatingSystem.IsLinux()
            ? Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS")
            : null;
        if (string.IsNullOrEmpty(address) || token.IsCancellationRequested)
        {
            return Task.FromResult<LinuxShortcuts?>(null);
        }

        return TryRegisterAsync(
            new LinuxShortcutsPortal(address), UiDispatch.Post, toggle, extend, token,
            onlyExisting, onlyExisting ? TimeSpan.FromSeconds(5) : TimeSpan.FromMinutes(2),
            toggleDescription, extendDescription);
    }

    internal static async Task<LinuxShortcuts?> TryRegisterAsync(
        ILinuxShortcutsPortal portal,
        Action<Action> post,
        Action toggle,
        Action extend,
        CancellationToken token,
        bool onlyExisting,
        TimeSpan timeout,
        string toggleDescription = "Start or stop a session",
        string extendDescription = "Extend the session")
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(timeout);
        var cancellation = deadline.Token;
        var transferred = false;
        LinuxShortcuts? shortcuts = null;
        try
        {
            cancellation.ThrowIfCancellationRequested();
            var version = await portal.ConnectAsync(cancellation).ConfigureAwait(false);
            if (version == 0 || !await portal.CreateSessionAsync(cancellation).ConfigureAwait(false))
            {
                return null;
            }

            LinuxShortcutRequest[] requests =
            [
                new(ToggleId, toggleDescription, "CTRL+ALT+SHIFT+a"),
                new(ExtendId, extendDescription, "CTRL+ALT+SHIFT+e")
            ];
            if (onlyExisting)
            {
                var existing = await portal.ListAsync(cancellation).ConfigureAwait(false);
                if (existing is null)
                {
                    return null;
                }

                // In this mode, the portal only receives IDs it already knows. It owns their triggers.
                requests = requests.Where(item => existing.ContainsKey(item.Id))
                    .Select(item => item with { PreferredTrigger = null }).ToArray();
                if (requests.Length == 0)
                {
                    return null;
                }
            }

            shortcuts = new LinuxShortcuts(portal, post, toggle, extend, version >= 2, requests);
            await portal.WatchAsync(shortcuts.OnActivated, shortcuts.OnChanged, shortcuts.OnClosed, cancellation)
                .ConfigureAwait(false);
            var bindings = await portal.BindAsync(requests, cancellation).ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
            if (bindings is null || !requests.Any(item => bindings.ContainsKey(item.Id)))
            {
                return null;
            }

            lock (shortcuts._gate)
            {
                // A notification arriving while Bind completed can carry a newer trigger description.
                shortcuts._bindings ??= bindings;
                transferred = Volatile.Read(ref shortcuts._lost) == 0 && !cancellation.IsCancellationRequested;
                shortcuts._committed = transferred;
                return transferred ? shortcuts : null;
            }
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception exception) when (LinuxShortcutsPortal.IsUnavailable(exception))
        {
            return null;
        }
        finally
        {
            if (!transferred)
            {
                if (shortcuts is not null)
                {
                    shortcuts.Dispose();
                }
                else
                {
                    portal.Dispose();
                }
            }
        }
    }

    internal async Task<bool> TryConfigureAsync(CancellationToken token)
    {
        if (!CanConfigure || token.IsCancellationRequested)
        {
            return false;
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            return await _portal.ConfigureAsync(deadline.Token).ConfigureAwait(false) && IsActive;
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception exception) when (LinuxShortcutsPortal.IsUnavailable(exception))
        {
            return false;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _committed = false;
            _bindings = null;
        }

        _portal.Dispose();
    }

    private string? GetTrigger(string id)
    {
        lock (_gate)
        {
            return IsActive && _requested.Contains(id) ? _bindings?.GetValueOrDefault(id) : null;
        }
    }

    private void OnActivated(string id)
    {
        if (!IsActive || !_requested.Contains(id))
        {
            return;
        }

        _post(() =>
        {
            lock (_gate)
            {
                if (!IsActive || _bindings?.ContainsKey(id) != true)
                {
                    return;
                }

                switch (id)
                {
                    case ToggleId:
                        _toggle();
                        break;
                    case ExtendId:
                        _extend();
                        break;
                }
            }
        });
    }

    private void OnChanged(IReadOnlyDictionary<string, string?> bindings) => _post(() =>
    {
        lock (_gate)
        {
            if (_disposed || Volatile.Read(ref _lost) != 0)
            {
                return;
            }

            _bindings = bindings;
            if (_committed)
            {
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }
    });

    private void OnClosed()
    {
        // Invalidate queued activations immediately, even when the UI is busy.
        if (Interlocked.Exchange(ref _lost, 1) != 0)
        {
            return;
        }

        _post(() =>
        {
            lock (_gate)
            {
                if (_committed)
                {
                    Changed?.Invoke(this, EventArgs.Empty);
                }
            }
        });
    }
}

internal sealed record LinuxShortcutRequest(string Id, string Description, string? PreferredTrigger);

internal interface ILinuxShortcutsPortal : IDisposable
{
    Task<uint> ConnectAsync(CancellationToken cancellation);
    Task<bool> CreateSessionAsync(CancellationToken cancellation);
    Task<IReadOnlyDictionary<string, string?>?> ListAsync(CancellationToken cancellation);
    Task<IReadOnlyDictionary<string, string?>?> BindAsync(LinuxShortcutRequest[] requests, CancellationToken cancellation);
    Task WatchAsync(Action<string> activated, Action<IReadOnlyDictionary<string, string?>> changed, Action closed, CancellationToken cancellation);
    Task<bool> ConfigureAsync(CancellationToken cancellation);
}
