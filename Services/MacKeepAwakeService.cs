using static AmphetamineNet.Native.IoKitNative;

namespace AmphetamineNet.Services;

/// <summary>
/// Maintains macOS power assertions and closed-lid protection for one session at a time.
/// </summary>
public sealed class MacKeepAwakeService : IKeepAwakeProvider, IAwakeStatusSource
{
    private static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(30);
    private readonly object _gate = new();
    private readonly IMacPowerBackend _power;
    private readonly TimeProvider _clock;
    private uint? _idleAssertion;
    private uint? _systemAssertion;
    private uint? _displayAssertion;
    private bool _restoreSleepSetting;
    private bool _restoreClamshell;
    private Heartbeat? _heartbeat;
    private volatile bool _protectionLost;
    private bool _disposed;

    public MacKeepAwakeService() : this(new MacPowerBackend(), TimeProvider.System)
    {
    }

    internal MacKeepAwakeService(IMacPowerBackend power, TimeProvider clock)
    {
        _power = power;
        _clock = clock;
    }

    public bool SupportsClosedLid => _power.IsSupported;
    public bool IsProtectionLost => _protectionLost;
    public event EventHandler? ProtectionLost;
    public Action? PrepareForAdminPrompt { get; set; }
    public Action? FinishAdminPrompt { get; set; }

    public AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken cancellationToken)
    {
        if (!SupportsClosedLid)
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
            if (options.AllowClosedLid)
            {
                closedLid = TryApplyClosedLid(cancellationToken);
            }
            else
            {
                ReleaseClosedLid();
            }

            cancellationToken.ThrowIfCancellationRequested();
            return new AppliedAwakeOptions(closedLid, _displayAssertion.HasValue);
        }
    }

    public bool? IsLidClosed() => SupportsClosedLid ? _power.ReadLidClosed() : null;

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
        TryRelease(ReleaseClosedLid, failures);
        TryRelease(() => ReleaseAssertion(ref _displayAssertion), failures);
        TryRelease(() => ReleaseAssertion(ref _systemAssertion), failures);
        TryRelease(() => ReleaseAssertion(ref _idleAssertion), failures);
        ThrowReleaseFailures(failures);
    }

    private bool TryApplyClosedLid(CancellationToken cancellationToken)
    {
        if (_restoreSleepSetting)
        {
            _power.EnsureSleepCommandFinished();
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
                    PrepareForAdminPrompt, FinishAdminPrompt, cancellationToken))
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

        if (!state.SleepDisabled && !TryDisableSleep(cancellationToken))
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
        // Once started, even a failed, cancelled or timed-out command may have written the setting.
        return _power.TrySetSleepDisabled(true, cancellationToken, () => _restoreSleepSetting = true) &&
               _power.ReadSleepState(true, cancellationToken).SleepDisabled;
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

    private void ReleaseClosedLid()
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

        TryRelease(RestoreSleepSetting, failures);
        ThrowReleaseFailures(failures);
    }

    private void RestoreSleepSetting()
    {
        if (!_restoreSleepSetting)
        {
            return;
        }

        _power.EnsureSleepCommandFinished();
        if (!_power.ReadSleepState().SleepEnabled)
        {
            _power.TrySetSleepDisabled(false, CancellationToken.None);
            if (!_power.ReadSleepState(false, CancellationToken.None).SleepEnabled)
            {
                throw new InvalidOperationException("Could not confirm that macOS sleep was restored.");
            }
        }

        _restoreSleepSetting = false;
    }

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
                    ? state.SleepDisabled || (state.IsKnown && TryDisableSleep(heartbeat.Token))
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
