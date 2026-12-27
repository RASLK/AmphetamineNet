using static AmphetamineNet.Native.IoKitNative;

namespace AmphetamineNet.Services;

/// <summary>
/// Maintains macOS power assertions and closed-lid protection for one session at a time.
/// </summary>
public sealed class MacKeepAwakeService : IKeepAwakeProvider, IAwakeStatusSource, IPendingLidRestore
{
    private static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(30);
    private readonly object _gate = new();
    private readonly IMacPowerBackend _power;
    private readonly Lazy<bool> _supportsClosedLid;
    private readonly TimeProvider _clock;
    private readonly IMacSleepRecoveryJournal _journal;
    private uint? _idleAssertion;
    private uint? _systemAssertion;
    private uint? _displayAssertion;
    private bool _restoreSleepSetting;
    private bool _restoreClamshell;
    private Heartbeat? _heartbeat;
    private volatile bool _protectionLost;
    private volatile bool _pendingClosedLidRestore;
    private bool _disposed;

    public MacKeepAwakeService() : this(new MacPowerBackend(), TimeProvider.System, new MacSleepRecoveryJournal())
    {
    }

    internal MacKeepAwakeService(IMacPowerBackend power, TimeProvider clock, IMacSleepRecoveryJournal journal)
    {
        _power = power;
        _supportsClosedLid = new(() => power.IsSupported && power.ReadLidClosed().HasValue);
        _clock = clock;
        _journal = journal;
    }

    public bool SupportsClosedLid => _supportsClosedLid.Value;
    public bool IsProtectionLost => _protectionLost || _pendingClosedLidRestore;
    public bool HasPendingClosedLidRestore => _pendingClosedLidRestore;
    public event EventHandler? ProtectionLost;
    public Action? PrepareForAdminPrompt { get; set; }
    public Action? FinishAdminPrompt { get; set; }

    public AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken cancellationToken) =>
        Apply(options, cancellationToken, allowAuthorization: true, retryClosedLid: true);

    internal AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken cancellationToken,
        bool allowAuthorization, bool retryClosedLid)
    {
        if (!_power.IsSupported)
        {
            throw new PlatformNotSupportedException("macOS power assertions are unavailable.");
        }

        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            cancellationToken.ThrowIfCancellationRequested();
            _idleAssertion ??= CreateRequiredAssertion(PreventUserIdleSystemSleep);
            cancellationToken.ThrowIfCancellationRequested();
            _systemAssertion ??= CreateRequiredAssertion(PreventSystemSleep);
            cancellationToken.ThrowIfCancellationRequested();

            if (options.PreventDisplaySleep)
            {
                _displayAssertion ??= _power.TryCreateAssertion(PreventUserIdleDisplaySleep);
            }
            else
            {
                ReleaseAssertion(ref _displayAssertion);
            }

            cancellationToken.ThrowIfCancellationRequested();
            var closedLid = false;
            if (options.AllowClosedLid && SupportsClosedLid)
            {
                // The heartbeat owns the live lid request. A display-only update must not
                // turn a transient sleep-state read into a teardown of that request.
                closedLid = !retryClosedLid && _heartbeat is not null
                    ? !IsProtectionLost
                    : TryApplyClosedLid(allowAuthorization, cancellationToken);
            }
            else
            {
                try
                {
                    ReleaseClosedLid(retrySleepRestore: true);
                }
                catch (AggregateException)
                {
                    // This is an optional settings update. The coordinator releases the entire
                    // session if Apply throws, so retain the main assertions and expose a retry.
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            return new AppliedAwakeOptions(closedLid, _displayAssertion.HasValue);
        }
    }

    public bool? IsLidClosed() => SupportsClosedLid ? _power.ReadLidClosed() : null;

    internal MacSleepRecoveryStatus CheckSleepRecovery(CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return CheckSleepRecoveryCore(cancellationToken);
        }
    }

    internal MacSleepRecoveryStatus ResolveSleepRecovery(bool restoreSleep, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!_power.IsSupported || _disposed || _restoreSleepSetting)
            {
                return MacSleepRecoveryStatus.None;
            }

            try
            {
                // An unreadable record can still be atomically replaced in a writable directory.
                if (!restoreSleep)
                {
                    _journal.Save(MacSleepRecoveryEntry.LeftUnchanged);
                    return MacSleepRecoveryStatus.None;
                }
                var entry = _journal.Read();
                if (entry is MacSleepRecoveryEntry.None or MacSleepRecoveryEntry.LeftUnchanged)
                {
                    return MacSleepRecoveryStatus.None;
                }

                if (entry == MacSleepRecoveryEntry.Invalid ||
                    !TryRestoreSleepSetting(cancellationToken, interruptedEnable: entry == MacSleepRecoveryEntry.Prepared))
                {
                    return MacSleepRecoveryStatus.Unavailable;
                }

                _journal.Remove();
                return MacSleepRecoveryStatus.None;
            }
            catch (Exception ex) when (IsRecoveryFailure(ex))
            {
                return MacSleepRecoveryStatus.Unavailable;
            }
        }
    }

    private MacSleepRecoveryStatus CheckSleepRecoveryCore(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_power.IsSupported || _disposed || _restoreSleepSetting)
        {
            return MacSleepRecoveryStatus.None;
        }

        try
        {
            var entry = _journal.Read();
            if (entry is MacSleepRecoveryEntry.None or MacSleepRecoveryEntry.LeftUnchanged)
            {
                return MacSleepRecoveryStatus.None;
            }
            if (entry == MacSleepRecoveryEntry.Invalid)
            {
                return MacSleepRecoveryStatus.Unavailable;
            }

            var state = _power.ReadSleepState();
            if (state.SleepEnabled && entry == MacSleepRecoveryEntry.Settled)
            {
                _journal.Remove();
                return MacSleepRecoveryStatus.None;
            }

            // A previous process may have stopped before its command completed. Even a
            // currently enabled state does not settle the outcome of that command.
            if (entry == MacSleepRecoveryEntry.Prepared && state.IsKnown && state.Configured != true)
            {
                return MacSleepRecoveryStatus.Interrupted;
            }
            return state.IsKnown ? MacSleepRecoveryStatus.DecisionRequired : MacSleepRecoveryStatus.Unavailable;
        }
        catch (Exception ex) when (IsRecoveryFailure(ex))
        {
            return MacSleepRecoveryStatus.Unavailable;
        }
    }

    public void Release()
    {
        // Interrupt a running heartbeat before waiting for its lock.
        Volatile.Read(ref _heartbeat)?.Cancel();
        lock (_gate)
        {
            if (!_disposed)
            {
                ReleaseCore();
            }
        }
    }

    public void Dispose()
    {
        Volatile.Read(ref _heartbeat)?.Cancel();
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            ReleaseCore();
            _disposed = true;
        }
    }

    private uint CreateRequiredAssertion(string type) =>
        _power.TryCreateAssertion(type) ?? throw new InvalidOperationException("Could not prevent macOS system sleep.");

    private void ReleaseAssertion(ref uint? assertion)
    {
        if (assertion is { } id)
        {
            _power.ReleaseAssertion(id);
            assertion = null;
        }
    }

    private void ReleaseCore()
    {
        List<Exception> failures = [];
        TryRelease(() => ReleaseClosedLid(), failures);
        TryRelease(() => ReleaseAssertion(ref _displayAssertion), failures);
        TryRelease(() => ReleaseAssertion(ref _systemAssertion), failures);
        TryRelease(() => ReleaseAssertion(ref _idleAssertion), failures);
        ThrowReleaseFailures(failures);
    }

    private bool TryApplyClosedLid(bool allowAuthorization, CancellationToken cancellationToken)
    {
        if (_restoreSleepSetting)
        {
            _power.EnsureSleepCommandFinished();
        }

        if (!_restoreSleepSetting && CheckSleepRecoveryCore(cancellationToken) != MacSleepRecoveryStatus.None)
        {
            return false;
        }

        cancellationToken.ThrowIfCancellationRequested();
        var state = _power.ReadSleepState();
        if (!_restoreSleepSetting)
        {
            if (state.Effective == true)
            {
                StartHeartbeat(cancellationToken);
                return true;
            }

            if (!state.SleepEnabled || !_power.EnsurePowerProtect(
                    allowAuthorization, PrepareForAdminPrompt, FinishAdminPrompt, cancellationToken))
            {
                ReleaseClosedLid();
                return false;
            }

            // Authorization can keep the app waiting while another tool changes SleepDisabled.
            cancellationToken.ThrowIfCancellationRequested();
            state = _power.ReadSleepState();
            if (state.Effective == true)
            {
                StartHeartbeat(cancellationToken);
                return true;
            }

            if (!state.SleepEnabled)
            {
                ReleaseClosedLid();
                return false;
            }
        }

        if (!state.SleepDisabled && (!state.SleepEnabled || !TryDisableSleep(cancellationToken)))
        {
            ReleaseClosedLid();
            return false;
        }

        if ((!_restoreClamshell || _protectionLost) && !TryApplyClamshell(cancellationToken))
        {
            ReleaseClosedLid();
            return false;
        }

        StartHeartbeat(cancellationToken);
        return true;
    }

    private bool TryDisableSleep(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            _journal.Save(MacSleepRecoveryEntry.Prepared);
        }
        catch (Exception ex) when (IsRecoveryFailure(ex))
        {
            return false;
        }

        var finished = false;
        try
        {
            if (!_power.ReadSleepState().SleepEnabled)
            {
                return false;
            }

            // Even a failed command may have set SleepDisabled before it exited.
            var succeeded = _power.TrySetSleepDisabled(true, cancellationToken, () => _restoreSleepSetting = true);
            finished = true;
            return succeeded && _power.ReadSleepState(true, cancellationToken).SleepDisabled;
        }
        finally
        {
            try
            {
                if (finished && _restoreSleepSetting)
                {
                    _journal.Save(MacSleepRecoveryEntry.Settled);
                }
                else if (!_restoreSleepSetting)
                {
                    // No command started. Any concurrent change is outside this session's ownership.
                    _journal.Save(MacSleepRecoveryEntry.LeftUnchanged);
                }
            }
            catch (Exception ex) when (IsRecoveryFailure(ex))
            {
                // Prepared still protects recovery if the journal cannot be advanced.
            }
        }
    }

    private bool TryApplyClamshell(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_power.TrySetClamshellProtection(true, cancellationToken))
        {
            return false;
        }

        _restoreClamshell = true;
        return true;
    }

    private void ReleaseClosedLid(bool retrySleepRestore = false)
    {
        StopHeartbeat();
        List<Exception> failures = [];
        if (_restoreClamshell)
        {
            TryRelease(() =>
            {
                if (!_power.TrySetClamshellProtection(false, CancellationToken.None))
                {
                    throw new InvalidOperationException("Could not restore macOS clamshell sleep.");
                }

                _restoreClamshell = false;
            }, failures);
        }

        if (!_restoreClamshell)
        {
            TryRelease(_power.CloseClamshellConnection, failures);
        }

        TryRelease(() => RestoreSleepSetting(retrySleepRestore), failures);
        _pendingClosedLidRestore = failures.Count != 0;
        ThrowReleaseFailures(failures);
    }

    private void RestoreSleepSetting(bool retry)
    {
        if (!_restoreSleepSetting)
        {
            return;
        }

        bool restored;
        try
        {
            restored = TryRestoreSleepSetting(CancellationToken.None);
        }
        catch (Exception ex) when (retry && IsRecoveryFailure(ex))
        {
            restored = false;
        }
        if (!restored && (!retry || !TryRestoreSleepSetting(CancellationToken.None)))
        {
            throw new InvalidOperationException("Could not confirm that macOS sleep was restored.");
        }

        _journal.Remove();
        _restoreSleepSetting = false;
    }

    private bool TryRestoreSleepSetting(CancellationToken cancellationToken, bool interruptedEnable = false)
    {
        _power.EnsureSleepCommandFinished();
        cancellationToken.ThrowIfCancellationRequested();
        var state = _power.ReadSleepState();
        if (interruptedEnable && state.Configured != true)
        {
            // A previous process may have died before its command wrote the preference.
            // Seeing an enabled setting now does not confirm that the command has stopped.
            return false;
        }
        if (state.SleepEnabled)
        {
            return true;
        }

        // An unknown state cannot justify a global write. If the preference is already enabled,
        // wait for powerd's published value without writing the preference again.
        if (!state.IsKnown)
        {
            return false;
        }
        if (state.Configured == true)
        {
            _power.TrySetSleepDisabled(false, cancellationToken);
        }

        return _power.ReadSleepState(false, cancellationToken).SleepEnabled;
    }

    private static bool IsRecoveryFailure(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or InvalidOperationException;

    private void StartHeartbeat(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_heartbeat is null || _protectionLost)
        {
            StopHeartbeat();
            var heartbeat = new Heartbeat();
            heartbeat.Timer = _clock.CreateTimer(_ => RefreshProtection(heartbeat), null, HeartbeatInterval, HeartbeatInterval);
            Volatile.Write(ref _heartbeat, heartbeat);
        }

        _pendingClosedLidRestore = false;
        _protectionLost = false;
    }

    private void StopHeartbeat()
    {
        var heartbeat = _heartbeat;
        Volatile.Write(ref _heartbeat, null);
        heartbeat?.Cancel();
        heartbeat?.Dispose();
        _protectionLost = false;
    }

    private void RefreshProtection(Heartbeat heartbeat)
    {
        lock (_gate)
        {
            if (_heartbeat != heartbeat || _protectionLost || heartbeat.Token.IsCancellationRequested)
            {
                return;
            }

            try
            {
                var state = _power.ReadSleepState();
                var sleepDisabled = _restoreSleepSetting
                    ? state.SleepDisabled || (state.SleepEnabled && TryDisableSleep(heartbeat.Token))
                    : state.Effective == true;
                heartbeat.Token.ThrowIfCancellationRequested();
                if (sleepDisabled && (!_restoreClamshell || _power.TrySetClamshellProtection(true, heartbeat.Token)))
                {
                    return;
                }
            }
            catch (Exception)
            {
                // A failed refresh is handled by the coordinator. Keep ownership for Release or retry.
            }

            if (heartbeat.Token.IsCancellationRequested)
            {
                return;
            }

            _protectionLost = true;
            heartbeat.Timer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }

        ProtectionLost?.Invoke(this, EventArgs.Empty);
    }

    private static void TryRelease(Action release, List<Exception> failures)
    {
        try
        {
            release();
        }
        catch (Exception ex)
        {
            failures.Add(ex);
        }
    }

    private static void ThrowReleaseFailures(List<Exception> failures)
    {
        if (failures.Count != 0)
        {
            throw new AggregateException("Some macOS sleep protection could not be released.", failures);
        }
    }

    private sealed class Heartbeat : IDisposable
    {
        private readonly CancellationTokenSource _cancellation = new();

        public Heartbeat()
        {
            Token = _cancellation.Token;
        }

        public CancellationToken Token { get; }
        public ITimer? Timer { get; set; }

        public void Cancel()
        {
            try
            {
                _cancellation.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Release may race with replacement of the heartbeat.
            }
        }

        public void Dispose()
        {
            Timer?.Dispose();
            _cancellation.Dispose();
        }
    }
}
