namespace AmphetamineNet.Services;

internal interface ILiveAwakeOptions
{
    AppliedAwakeOptions CurrentApplied { get; }
    event EventHandler? AppliedChanged;
}

/// <summary>Combines independently owned sessions into one set of native power requests.</summary>
internal sealed class SharedPowerRequests : IDisposable
{
    private readonly IKeepAwakeProvider _provider;
    private readonly IAwakeStatusSource? _status;
    private readonly IAwakeResumeSource? _resume;
    private readonly IPendingLidRestore? _pending;
    private readonly bool _supportsClosedLid;
    private readonly SemaphoreSlim _gate = new(1);
    private readonly HashSet<Client> _active = [];
    private volatile Client[] _observers = [];
    private volatile Configuration? _current;
    private Configuration? _lastConfirmed;
    private long _wakeVersion;
    private bool _needsRelease;
    private volatile bool _closing;
    private bool _disposed;

    public SharedPowerRequests(IKeepAwakeProvider provider)
    {
        _provider = provider;
        _status = provider as IAwakeStatusSource;
        _resume = provider as IAwakeResumeSource;
        _pending = provider as IPendingLidRestore;
        _supportsClosedLid = provider.SupportsClosedLid;
        if (_status is not null)
        {
            _status.ProtectionLost += OnProtectionLost;
        }
        if (_resume is not null)
        {
            _resume.Resumed += OnResumed;
        }
    }

    public IKeepAwakeProvider CreateClient(bool allowAuthorization = true)
    {
        ObjectDisposedException.ThrowIf(_closing, this);
        return new Client(this, allowAuthorization);
    }

    // Global physical state, including optional requests that a failed downgrade left held.
    // A failed full release or a Windows wake can leave no confirmed configuration.
    internal AppliedAwakeOptions? LastConfirmed => _current is { } current &&
        current.WakeVersion == Volatile.Read(ref _wakeVersion) && _resume?.RequiresReapply != true
        ? WithNativeLoss(current.Applied)
        : null;

    private AppliedAwakeOptions? Apply(Client client, AwakeOptions options, CancellationToken token, bool allowReapply)
    {
        var beforeWait = Volatile.Read(ref _wakeVersion);
        _gate.Wait(token);
        try
        {
            ObjectDisposedException.ThrowIf(_closing || client.Disposed, client);
            token.ThrowIfCancellationRequested();
            var version = Volatile.Read(ref _wakeVersion);
            if (_resume is not null && (beforeWait != version || (!allowReapply && client.NeedsReapply)))
            {
                AwaitVerification(client, options);
                return null;
            }

            var other = Aggregate(version, except: client) ?? default;
            var wanted = Combine(other, options);
            var before = _current;
            try
            {
                if (!Configure(wanted, options, version, token, allowReapply,
                        allowAuthorization: client.AllowAuthorization && options.AllowClosedLid))
                {
                    AwaitVerification(client, options);
                    return null;
                }
                token.ThrowIfCancellationRequested();
            }
            catch
            {
                RestoreExistingRequests(client, version);
                throw;
            }

            Register(client, new Demand(options, version));
            client.CleanupPending = false;
            if (client.NeedsReapply)
            {
                client.Post(static target => target.NotifyResumed());
            }

            if (!ReferenceEquals(before, _current))
            {
                NotifyAppliedChanged(except: client);
            }
            return client.CurrentApplied;
        }
        finally
        {
            _gate.Release();
        }
    }

    private void AwaitVerification(Client client, AwakeOptions options)
    {
        Register(client, new Demand(options, WakeVersion: -1));
        client.Post(static target => target.NotifyResumed());
    }

    private void Register(Client client, Demand demand)
    {
        client.Request = demand;
        if (_active.Add(client))
        {
            _observers = [.. _active];
        }
    }

    private void RestoreExistingRequests(Client client, long version)
    {
        // Apply can change native state before throwing. Repair the previous aggregate in
        // place, so an unsuccessful attempt never releases another session's system request.
        if (version == Volatile.Read(ref _wakeVersion) && Aggregate(version) is { } previous)
        {
            try
            {
                if (Configure(previous, retry: default, version, CancellationToken.None, allowReapply: false, force: true))
                {
                    client.CleanupPending = NeedsOptionalCleanup();
                    NotifyAppliedChanged();
                    return;
                }
            }
            catch (Exception ex)
            {
                AppLog.Write($"Shared power request rollback failed ({ex.GetType().Name}).");
            }
        }

        _current = null;
        client.CleanupPending = _needsRelease;
        NotifyAppliedChanged();
    }

    private bool Configure(AwakeOptions wanted, AwakeOptions retry, long version, CancellationToken token,
        bool allowReapply, bool force = false, bool allowAuthorization = false)
    {
        var current = _current;
        if (!force && current is not null && current.WakeVersion == version && current.Wanted == wanted &&
            _resume?.RequiresReapply != true && !NeedsOptionalRetry(current, retry) &&
            !NeedsOptionalCleanup())
        {
            return true;
        }

        var nativeOptions = wanted;
        // The macOS provider can honor the lid demand without opening an authorization
        // prompt. Keep passing its demand even when the last lid status was unconfirmed.
        if (_provider is not MacKeepAwakeService && !retry.AllowClosedLid &&
            _lastConfirmed is { } last && last.WakeVersion == version &&
            last.Wanted.AllowClosedLid && !last.Applied.ClosedLid)
        {
            nativeOptions = nativeOptions with { AllowClosedLid = false };
        }

        var neededRelease = _needsRelease;
        _needsRelease = true;
        AppliedAwakeOptions? result = _provider switch
        {
            MacKeepAwakeService mac => mac.Apply(nativeOptions, token, allowAuthorization,
                retryClosedLid: retry.AllowClosedLid && (current?.Applied.ClosedLid != true || mac.IsProtectionLost)),
            IAwakeResumeSource resume => resume.TryApply(nativeOptions, token, allowReapply),
            _ => _provider.Apply(nativeOptions, token),
        };
        if (result is not { } applied)
        {
            _needsRelease = neededRelease;
            return false;
        }

        _lastConfirmed = _current = new Configuration(wanted, applied, version);
        return true;
    }

    private bool NeedsOptionalRetry(Configuration current, AwakeOptions retry)
    {
        var applied = WithNativeLoss(current.Applied);
        return (retry.AllowClosedLid && !applied.ClosedLid) || (retry.PreventDisplaySleep && !applied.DisplayAwake);
    }

    private bool NeedsOptionalCleanup() => _pending?.HasPendingClosedLidRestore == true ||
        (_current is { } current && ((!current.Wanted.AllowClosedLid && current.Applied.ClosedLid) ||
                                    (!current.Wanted.PreventDisplaySleep && current.Applied.DisplayAwake)));

    private AppliedAwakeOptions WithNativeLoss(AppliedAwakeOptions applied)
    {
        if (_status?.IsProtectionLost != true)
        {
            return applied;
        }

        // macOS reports loss of the clamshell request, Linux of the display inhibitor.
        return _supportsClosedLid ? applied with { ClosedLid = false } : applied with { DisplayAwake = false };
    }

    private AppliedAwakeOptions GetApplied(Demand demand)
    {
        if (NeedsReapply(demand) || _current is not { } current || current.WakeVersion != demand.WakeVersion)
        {
            return default;
        }

        var applied = WithNativeLoss(current.Applied);
        // An option requested by another session does not count towards this one.
        // An option still held after a rejected downgrade is visible until cleanup succeeds.
        return new AppliedAwakeOptions(applied.ClosedLid && (demand.Options.AllowClosedLid || !current.Wanted.AllowClosedLid),
            applied.DisplayAwake && (demand.Options.PreventDisplaySleep || !current.Wanted.PreventDisplaySleep));
    }

    private bool NeedsReapply(Demand demand) => _resume is not null &&
        (demand.WakeVersion != Volatile.Read(ref _wakeVersion) || _resume.RequiresReapply);

    private bool IsProtectionLost(Demand demand) => _status?.IsProtectionLost == true &&
        (_pending?.HasPendingClosedLidRestore == true ||
         (_supportsClosedLid ? demand.Options.AllowClosedLid : demand.Options.PreventDisplaySleep));

    private AwakeOptions? Aggregate(long version, Client? except = null)
    {
        AwakeOptions? aggregate = null;
        foreach (var client in _active)
        {
            if (client != except && client.Request is { } demand && demand.WakeVersion == version)
            {
                aggregate = Combine(aggregate ?? default, demand.Options);
            }
        }
        return aggregate;
    }

    private static AwakeOptions Combine(AwakeOptions a, AwakeOptions b) =>
        new(a.AllowClosedLid || b.AllowClosedLid, a.PreventDisplaySleep || b.PreventDisplaySleep);

    private void Release(Client client, bool dispose)
    {
        _gate.Wait();
        try
        {
            if (client.Disposed)
            {
                return;
            }

            client.Request = null;
            if (_active.Remove(client))
            {
                _observers = [.. _active];
                client.CleanupPending = true;
            }

            if (!_disposed && client.CleanupPending)
            {
                try
                {
                    ReleaseOrUpdate();
                }
                finally
                {
                    NotifyAppliedChanged();
                }
                client.CleanupPending = false;
            }

            if (dispose)
            {
                client.Disposed = true;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private void ReleaseOrUpdate()
    {
        if (_active.Count == 0)
        {
            if (_needsRelease)
            {
                _current = null;
                _provider.Release();
                _needsRelease = false;
            }
            _lastConfirmed = _current = null;
            return;
        }

        var version = Volatile.Read(ref _wakeVersion);
        var wanted = Aggregate(version);
        // A request already reacquired after wake may need its optional flags removed.
        // If nothing has been reacquired, leave retired requests for the waiting sessions.
        if (wanted is null && _current?.WakeVersion == version)
        {
            wanted = default(AwakeOptions);
        }
        if (wanted is not { } remaining)
        {
            return;
        }

        bool configured;
        try
        {
            configured = Configure(remaining, retry: default, version, CancellationToken.None, allowReapply: false);
        }
        catch
        {
            _current = null;
            throw;
        }

        if (configured && NeedsOptionalCleanup())
        {
            throw new InvalidOperationException("Could not release all optional shared power requests.");
        }
    }

    private void OnResumed(object? sender, EventArgs e)
    {
        Interlocked.Increment(ref _wakeVersion);
        foreach (var client in _observers)
        {
            client.Post(static target => target.NotifyResumed());
        }
    }

    private void OnProtectionLost(object? sender, EventArgs e)
    {
        foreach (var client in _observers)
        {
            client.Post(static target => target.NotifyProtectionLost());
        }
    }

    private void NotifyAppliedChanged(Client? except = null)
    {
        foreach (var client in _observers)
        {
            if (client != except)
            {
                client.Post(static target => target.NotifyAppliedChanged());
            }
        }
    }

    public void Dispose()
    {
        _gate.Wait();
        try
        {
            if (_disposed)
            {
                return;
            }
            _closing = true;
            _current = null;
            _provider.Dispose();
            if (_status is not null)
            {
                _status.ProtectionLost -= OnProtectionLost;
            }
            if (_resume is not null)
            {
                _resume.Resumed -= OnResumed;
            }
            foreach (var client in _active)
            {
                client.Request = null;
            }
            _active.Clear();
            _observers = [];
            _lastConfirmed = _current = null;
            _needsRelease = false;
            _disposed = true;
        }
        finally
        {
            _gate.Release();
        }
    }

    private sealed record Demand(AwakeOptions Options, long WakeVersion);
    private sealed record Configuration(AwakeOptions Wanted, AppliedAwakeOptions Applied, long WakeVersion);

    private sealed class Client(SharedPowerRequests owner, bool allowAuthorization) : IKeepAwakeProvider, IAwakeStatusSource,
        IAwakeResumeSource, IPendingLidRestore, ILiveAwakeOptions
    {
        private readonly SemaphoreSlim _operations = new(1);
        public volatile Demand? Request;
        public volatile bool Disposed;
        public bool CleanupPending { get; set; }
        public bool AllowAuthorization => allowAuthorization;
        public bool SupportsClosedLid => owner._supportsClosedLid;
        public bool RequiresReapply => Request is { } demand && owner.NeedsReapply(demand);
        public bool NeedsReapply => owner._resume?.RequiresReapply == true || RequiresReapply;
        public bool IsProtectionLost => Request is { } demand && owner.IsProtectionLost(demand);
        public bool HasPendingClosedLidRestore => !Disposed && owner._pending?.HasPendingClosedLidRestore == true;
        public AppliedAwakeOptions CurrentApplied => Request is { } demand ? owner.GetApplied(demand) : default;
        public event EventHandler? ProtectionLost;
        public event EventHandler? Resumed;
        public event EventHandler? AppliedChanged;

        public AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken cancellationToken) =>
            TryApply(options, cancellationToken, allowReapply: true)
            ?? throw new InvalidOperationException("The shared power request needs condition checks after wake.");

        public AppliedAwakeOptions? TryApply(AwakeOptions options, CancellationToken cancellationToken, bool allowReapply)
        {
            _operations.Wait(cancellationToken);
            try
            {
                return owner.Apply(this, options, cancellationToken, allowReapply);
            }
            finally
            {
                _operations.Release();
            }
        }

        public void Release() => Release(dispose: false);

        public void Dispose() => Release(dispose: true);

        private void Release(bool dispose)
        {
            _operations.Wait();
            try
            {
                if (!Disposed && (Request is not null || CleanupPending))
                {
                    owner.Release(this, dispose);
                }
                else if (dispose)
                {
                    Disposed = true;
                }
            }
            finally
            {
                _operations.Release();
            }
        }

        // Native callbacks cannot take the operation gate: unregistering them may wait
        // for the callback, and macOS can synchronously ask the UI to show an admin prompt.
        public void Post(Action<Client> notify) => ThreadPool.UnsafeQueueUserWorkItem(static work =>
        {
            try
            {
                if (!work.Client.Disposed)
                {
                    work.Notify(work.Client);
                }
            }
            catch (Exception ex)
            {
                AppLog.Write($"Shared power state notification failed ({ex.GetType().Name}).");
            }
        }, (Client: this, Notify: notify), preferLocal: false);

        public void NotifyResumed()
        {
            if (RequiresReapply)
            {
                Resumed?.Invoke(this, EventArgs.Empty);
            }
        }

        public void NotifyProtectionLost()
        {
            if (IsProtectionLost)
            {
                ProtectionLost?.Invoke(this, EventArgs.Empty);
            }
        }

        public void NotifyAppliedChanged()
        {
            if (Request is not null)
            {
                AppliedChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
