using System.Diagnostics;

namespace AmphetamineNet.Services;

internal enum SessionPhase
{
    Idle, Starting, Updating, Active, Paused, Stopping, Ended, Failed, Recovery
}

/// <summary>
/// Owned by the UI dispatcher. Blocking OS calls and condition checks run on workers.
/// The active operation keeps exclusive access until it either commits or releases its requests.
/// </summary>
internal sealed partial class AwakeSession : IDisposable
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(1);
    private readonly IKeepAwakeProvider _provider;
    private readonly TimeProvider _clock;
    private readonly Action<Action> _post;
    private readonly ConditionProbe<bool> _processProbe = new();
    private readonly ConditionProbe<bool?> _powerProbe = new();
    private CancellationTokenSource? _pending;
    private Task _operation = Task.CompletedTask;
    private Task _cancellation = Task.CompletedTask;
    private ITimer? _timer;
    private (long ArmedAt, TimeSpan Delay) _timerCadence;
    private long _timerRevision;
    private DateTimeOffset? _countdownBoundary;
    private long _generation;
    private long? _pollingTick;
    private ConditionChecks? _checks;
    private bool _disposed;
    private bool _closing;
    private bool _stopRequested;
    private bool _pauseRequested;
    private TimeSpan? _length;
    private TimeSpan? _durationRemaining;
    private DateTimeOffset? _durationEndsAt;
    private DateTimeOffset? _deadline;

    internal AwakeSession(IKeepAwakeProvider provider, TimeProvider clock, Action<Action> post)
    {
        _provider = provider;
        _clock = clock;
        _post = post;
        if (provider is ILiveAwakeOptions live)
        {
            live.AppliedChanged += OnAppliedChanged;
        }
        if (provider is IAwakeStatusSource source)
        {
            source.ProtectionLost += OnProtectionLost;
        }
        if (provider is IAwakeResumeSource resume)
        {
            resume.Resumed += OnResumed;
        }
    }

    public event Action? Changed;
    public event Action? TimeChanged;
    internal event Action? PowerObserved;
    public SessionPhase Phase { get; private set; }
    public bool SupportsClosedLid => _provider.SupportsClosedLid;
    public bool IsActive => Phase is SessionPhase.Active or SessionPhase.Updating;
    public bool Paused => Phase == SessionPhase.Paused;
    internal bool ProcessEnded { get; private set; }
    public bool AwaitingPowerStatus => Paused && _checks is { OnMains: null };
    internal bool ObservesPower => !IsClosing && _checks?.Power is not null;
    internal (long Timestamp, bool? OnMains)? PowerSample => ObservesPower ? _checks?.PowerSample : null;
    public bool CanExtend => !IsClosing && Phase == SessionPhase.Active &&
        _durationEndsAt.HasValue && Remaining > TimeSpan.Zero;
    public bool Busy => Phase is SessionPhase.Starting or SessionPhase.Updating or SessionPhase.Stopping;
    public bool Cancelling => _pending?.IsCancellationRequested == true;
    public bool IsClosing => _closing || _disposed;
    public bool Lost => _provider is IAwakeStatusSource { IsProtectionLost: true }
                        or IAwakeResumeSource { RequiresReapply: true };
    internal bool PendingLidRestore => _provider is IPendingLidRestore { HasPendingClosedLidRestore: true };
    public bool Partial => IsActive && (Lost || Options.AllowClosedLid != Applied.ClosedLid ||
                                       Options.PreventDisplaySleep != Applied.DisplayAwake);
    public AwakeOptions Options { get; private set; }
    public AppliedAwakeOptions Applied
    {
        get => Phase == SessionPhase.Active && _provider is ILiveAwakeOptions live ? live.CurrentApplied : field;
        private set;
    }
    public DateTimeOffset? EndsAt => _deadline ?? _durationEndsAt;
    public TimeSpan? Remaining
    {
        get
        {
            var left = EndsAt - _clock.GetUtcNow() ?? _durationRemaining;
            return left < TimeSpan.Zero ? TimeSpan.Zero : left;
        }
    }
    public double? Progress => _length is { } length && length > TimeSpan.Zero && Remaining is { } left
        ? Math.Clamp(left.TotalSeconds / length.TotalSeconds, 0, 1)
        : null;

    public Task StartAsync(AwakeOptions options, TimeSpan? duration) =>
        StartConditionalAsync(options, duration, null, null, null);

    internal Task StartConditionalAsync(AwakeOptions options, TimeSpan? duration,
        DateTimeOffset? deadline, Func<bool>? processAlive, Func<bool?>? onMains, bool replace = false)
    {
        if (IsClosing || Busy || (Paused && !replace) || Phase == SessionPhase.Recovery || duration <= TimeSpan.Zero ||
            (duration.HasValue && (deadline.HasValue || processAlive is not null)) ||
            (deadline.HasValue && processAlive is not null))
        {
            return Task.CompletedTask;
        }

        ResetSession();
        ProcessEnded = false;
        _deadline = deadline?.ToUniversalTime();
        _length = duration ?? (_deadline - _clock.GetUtcNow());
        _durationRemaining = duration;
        if (processAlive is not null || onMains is not null)
        {
            _checks = new ConditionChecks(processAlive, onMains);
        }

        RefreshTimerOwnership();
        return RunOperation(() => ApplyAsync(options, updating: false));
    }

    public Task UpdateAsync(AwakeOptions options)
    {
        if (IsClosing || Phase != SessionPhase.Active)
        {
            return Task.CompletedTask;
        }

        return RunOperation(() => ApplyAsync(options, updating: true));
    }

    /// <summary>Replace this job's power condition without resetting its clock or process identity.</summary>
    internal Task UpdateConditionsAsync(AwakeOptions options, Func<bool?>? onMains)
    {
        if (IsClosing || Phase is not (SessionPhase.Active or SessionPhase.Paused))
        {
            return Task.CompletedTask;
        }
        ReplacePowerCondition(onMains);
        return RunOperation(() => ApplyAsync(options, updating: IsActive));
    }

    private void ReplacePowerCondition(Func<bool?>? onMains)
    {
        var process = _checks?.ProcessAlive;
        if (_checks is not null)
        {
            _checks.Retired = true;
        }
        _checks = process is null && onMains is null ? null : new ConditionChecks(process, onMains);
        _pauseRequested = false;
        RefreshTimerOwnership();
    }

    private async Task ApplyAsync(AwakeOptions options, bool updating, bool allowReapply = false,
        bool retainApplied = false, bool editingPower = false)
    {
        var mayHoldRequests = Phase == SessionPhase.Active;
        var applied = retainApplied ? Applied : default;
        var frozenDuration = editingPower && _durationRemaining is { } remaining
            ? new FrozenDuration(remaining, _length) : (FrozenDuration?)null;
        using var request = new CancellationTokenSource();
        _pending = request;
        EditingPower = editingPower;
        Phase = updating ? SessionPhase.Updating : SessionPhase.Starting;
        Changed?.Invoke();
        var failed = false;

        if (!ShouldEnd())
        {
            await RefreshConditionsAsync(request.Token);
        }
        if (!retainApplied && !ShouldEnd() && !ShouldPause())
        {
            mayHoldRequests = true;
            try
            {
                var token = request.Token;
                applied = (await Task.Run(() => _provider is IAwakeResumeSource resume
                    ? resume.TryApply(options, token, allowReapply)
                    : _provider.Apply(options, token), token)) ?? Applied;
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested)
            {
                // Release also handles a late success racing with cancellation.
            }
            catch (Exception ex)
            {
                AppLog.Write($"Power request failed ({ex.GetType().Name}).");
                failed = true;
            }
            if (!failed && !ShouldEnd() && !ShouldPause())
            {
                await RefreshConditionsAsync(request.Token);
            }
        }

        if (request.IsCancellationRequested)
        {
            try
            {
                await _cancellation;
            }
            catch (Exception ex)
            {
                AppLog.Write($"Cancellation callback failed ({ex.GetType().Name}).");
            }
        }
        _pending = null;
        if (ShouldEnd() || ShouldPause() || failed)
        {
            var next = ShouldEnd() ? SessionPhase.Ended
                : failed && !request.IsCancellationRequested ? SessionPhase.Failed
                : SessionPhase.Paused;
            if (next == SessionPhase.Paused)
            {
                FreezeDuration();
                Options = options;
            }
            if (mayHoldRequests)
            {
                await ReleaseAsync(next, frozenDuration);
            }
            else
            {
                Complete(next, frozenDuration);
            }
            return;
        }

        Options = options;
        Applied = applied;
        if (_durationRemaining is { } left)
        {
            _durationEndsAt = _clock.GetUtcNow() + left;
            _durationRemaining = null;
            RefreshTimerOwnership();
        }

        EditingPower = false;
        Phase = SessionPhase.Active;
        Changed?.Invoke();
    }

    public void Cancel()
    {
        if (_pending is not null)
        {
            _stopRequested = true;
            CancelPending();
        }
    }

    private void CancelPending()
    {
        if (_pending is not { IsCancellationRequested: false } request)
        {
            return;
        }

        // Callbacks can dispose a D-Bus connection or terminate a pending process.
        // Cancellation is visible immediately, but the dispatcher must not wait for them.
        _cancellation = request.CancelAsync();
        Changed?.Invoke();
    }

    public void Extend()
    {
        if (!CanExtend)
        {
            return;
        }

        var extension = TimeSpan.FromMinutes(15);
        _durationEndsAt += extension;
        _length += extension;
        TimingRevision++;
        Changed?.Invoke();
    }

    public Task StopAsync()
    {
        if (Busy)
        {
            _stopRequested = true;
            CancelPending();
            return _operation;
        }

        if (Paused)
        {
            Complete(SessionPhase.Ended);
            return Task.CompletedTask;
        }

        if (_disposed || Phase is not (SessionPhase.Active or SessionPhase.Recovery))
        {
            return Task.CompletedTask;
        }

        return RunOperation(() => ReleaseAsync(SessionPhase.Ended));
    }

    private async Task ReleaseAsync(SessionPhase success, FrozenDuration? frozenDuration = null)
    {
        if (success != SessionPhase.Paused)
        {
            ResetSession();
        }
        Phase = SessionPhase.Stopping;
        Changed?.Invoke();
        try
        {
            await Task.Run(_provider.Release);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Power restoration failed ({ex.GetType().Name}).");
            Complete(SessionPhase.Recovery);
            return;
        }
        Applied = default;
        Complete(success == SessionPhase.Paused && ShouldEnd() ? SessionPhase.Ended : success, frozenDuration);
    }

    private void Complete(SessionPhase phase, FrozenDuration? frozenDuration = null)
    {
        if (phase != SessionPhase.Paused)
        {
            ResetSession();
        }
        _failedPowerEditDuration = phase == SessionPhase.Failed ? frozenDuration : null;
        _pauseRequested = false;
        EditingPower = false;
        Phase = phase;
        Changed?.Invoke();
    }

    private bool ShouldEnd() => IsClosing || _stopRequested || Remaining <= TimeSpan.Zero ||
        _checks is { Alive: false };

    private bool ShouldPause() => _pauseRequested || _checks is { OnMains: not true };

    private void FreezeDuration()
    {
        if (_durationEndsAt.HasValue)
        {
            _durationRemaining = Remaining;
            _durationEndsAt = null;
            TimingRevision++;
            RefreshTimerOwnership();
        }
    }

    // Publish the operation before Changed can call back into Stop or Close.
    private Task RunOperation(Func<Task> action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _operation = completion.Task;
        _ = CompleteOperationAsync();
        return completion.Task;

        async Task CompleteOperationAsync()
        {
            try
            {
                await action();
                completion.SetResult();
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        }
    }

    private void OnAppliedChanged(object? sender, EventArgs e)
    {
        _post(() =>
        {
            if (!IsClosing && Phase == SessionPhase.Active)
            {
                Changed?.Invoke();
            }
        });
    }

    private void OnProtectionLost(object? sender, EventArgs e)
    {
        _post(() =>
        {
            if (!IsClosing && Phase == SessionPhase.Active && Lost)
            {
                Changed?.Invoke();
            }
        });
    }

    /// <summary>A wake can race the last native call of an update. Let its owner commit first.</summary>
    private void OnResumed(object? sender, EventArgs e)
    {
        var generation = Volatile.Read(ref _generation);
        _post(() => ReapplyAfterResume(generation));
    }

    private void ReapplyAfterResume(long generation, bool invalidateSamples = true)
    {
        if (generation != _generation || IsClosing ||
            _provider is not IAwakeResumeSource { RequiresReapply: true })
        {
            return;
        }
        if (invalidateSamples)
        {
            _checks?.InvalidateSamples();
        }
        if (Phase is SessionPhase.Starting or SessionPhase.Updating)
        {
            _operation.ConfigureAwait(false).GetAwaiter().OnCompleted(() =>
                _post(() => ReapplyAfterResume(generation, invalidateSamples: false)));
        }
        else if (Phase == SessionPhase.Active)
        {
            // The reapply verifies expiry, power and process conditions before taking new requests.
            _ = RunOperation(() => ApplyAsync(Options, updating: true, allowReapply: true));
        }
    }

    private void RefreshTimerOwnership()
    {
        var end = EndsAt;
        if (end is null && _checks is null)
        {
            _timer?.Dispose();
            _timer = null;
            _countdownBoundary = null;
            return;
        }

        var now = _clock.GetUtcNow();
        _countdownBoundary = end is { } deadline ? NextCountdownBoundary(deadline, now) : null;
        var delay = _countdownBoundary is { } boundary ? CountdownDelay(boundary, now) : TickInterval;
        if (_timer is null)
        {
            StartTimer(delay);
        }
        else if (end.HasValue && (_checks is null || delay < TimeUntilNextTick()))
        {
            // A timing edit may bring a condition tick forward. Keep one that is already closer.
            RearmTimer(delay);
        }
    }

    private static DateTimeOffset NextCountdownBoundary(DateTimeOffset end, DateTimeOffset now)
    {
        var remaining = (end - now).Ticks;
        var wholeSecondsAfterBoundary = Math.Max(0, remaining - 1) / TimeSpan.TicksPerSecond;
        return end.AddTicks(-wholeSecondsAfterBoundary * TimeSpan.TicksPerSecond);
    }

    // System timers use whole milliseconds. Round up to reach the new displayed second.
    private static TimeSpan CountdownDelay(DateTimeOffset boundary, DateTimeOffset now) =>
        TimeSpan.FromMilliseconds(Math.Max(1, Math.Ceiling((boundary - now).TotalMilliseconds)));

    private TimeSpan TimeUntilNextTick()
    {
        var remaining = (_timerCadence.Delay - _clock.GetElapsedTime(_timerCadence.ArmedAt)).Ticks;
        return TimeSpan.FromTicks(remaining > 0 ? remaining
            : TimeSpan.TicksPerSecond + remaining % TimeSpan.TicksPerSecond);
    }

    private void RearmTimer(TimeSpan delay)
    {
        _timerCadence = (_clock.GetTimestamp(), delay);
        Interlocked.Increment(ref _timerRevision);
        _timer?.Change(delay, TickInterval);
    }

    /// <summary>A tick can outlive Dispose. Recheck ownership after dispatch and bound the queue to one tick.</summary>
    private void StartTimer(TimeSpan delay)
    {
        var generation = _generation;
        var queued = 0;
        ITimer? timer = null;
        _timer = timer = _clock.CreateTimer(_ =>
        {
            var revision = Volatile.Read(ref _timerRevision);
            if (Interlocked.Exchange(ref queued, 1) != 0)
            {
                return;
            }

            _post(() =>
            {
                Interlocked.Exchange(ref queued, 0);
                if (generation != _generation || timer != _timer || IsClosing)
                {
                    return;
                }
                if (ShouldEnd())
                {
                    _ = StopAsync();
                    return;
                }
                if (_checks is not null && _pollingTick != generation)
                {
                    _ = PollAsync(generation);
                }
                if (EndsAt is { } end)
                {
                    OnCountdownTick(end, revision);
                }
            });
        }, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        RearmTimer(delay);
    }

    private void OnCountdownTick(DateTimeOffset end, long revision)
    {
        var now = _clock.GetUtcNow();
        if (now >= end)
        {
            _ = StopAsync();
            return;
        }

        var next = NextCountdownBoundary(end, now);
        if (next == _countdownBoundary)
        {
            // This tick landed before the displayed second changed. A queued tick from
            // before a timing edit must leave the new schedule alone.
            if (revision == _timerRevision)
            {
                RearmTimer(CountdownDelay(next, now));
            }
            return;
        }

        _countdownBoundary = next;
        if (IsActive || Paused)
        {
            TimeChanged?.Invoke();
        }
    }

    private async Task PollAsync(long generation)
    {
        _pollingTick = generation;
        var checks = _checks;
        var previousPower = _checks?.OnMains;
        try
        {
            await RefreshConditionsAsync();
            if (generation != _generation || IsClosing || checks != _checks)
            {
                return;
            }
            if (ShouldEnd())
            {
                _ = StopAsync();
            }
            else if (ShouldPause() && (IsActive || Phase == SessionPhase.Starting))
            {
                if (Phase == SessionPhase.Active)
                {
                    _ = RunOperation(() => ReleaseAsync(SessionPhase.Paused));
                }
                else
                {
                    CancelPending();
                }
            }
            else if (Paused && !ShouldPause())
            {
                _ = RunOperation(() => ApplyAsync(Options, updating: false));
            }
            else if (Paused && previousPower != _checks?.OnMains)
            {
                Changed?.Invoke();
            }
        }
        finally
        {
            if (_pollingTick == generation)
            {
                _pollingTick = null;
            }
        }
    }

    private async Task RefreshConditionsAsync(CancellationToken token = default)
    {
        if (_checks is not { } checks)
        {
            return;
        }

        try
        {
            await Task.WhenAll(
                _processProbe.ReadAsync(checks, checks.ProcessAlive, false, alive =>
                {
                    checks.Alive &= alive;
                    ProcessEnded = !checks.Alive;
                }, token),
                _powerProbe.ReadAsync(checks, checks.Power, null, OnPowerRead, token));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // The sample may finish after the operation is cancelled.
        }

        void OnPowerRead(bool? onMains)
        {
            checks.OnMains = onMains;
            checks.PowerSample = (Stopwatch.GetTimestamp(), onMains);
            if (onMains != true && (IsActive || Phase == SessionPhase.Starting))
            {
                _pauseRequested = true;
                FreezeDuration();
            }
            PowerObserved?.Invoke();
        }
    }

    private void ResetSession()
    {
        TimingRevision++;
        _generation++;
        _timer?.Dispose();
        _timer = null;
        _countdownBoundary = null;
        if (_checks is not null)
        {
            _checks.Retired = true;
        }
        _checks = null;
        _deadline = null;
        _durationEndsAt = null;
        _durationRemaining = null;
        _length = null;
        _failedPowerEditDuration = null;
        _stopRequested = false;
        _pauseRequested = false;
    }

    private sealed class ConditionChecks(Func<bool>? processAlive, Func<bool?>? onMains)
    {
        public Func<bool>? ProcessAlive => processAlive;
        public Func<bool?>? Power => onMains;
        public bool Alive { get; set; } = true;
        public bool? OnMains { get; set; } = true;
        public (long Timestamp, bool? OnMains)? PowerSample { get; set; }
        public bool Retired { get; set; }
        public long SampleVersion { get; private set; }

        public void InvalidateSamples() => SampleVersion++;
    }

    // Keep an outstanding OS read single-flight even after timing out its wait.
    // Process and power are independent, so neither can block the other.
    private sealed class ConditionProbe<T>
    {
        private (ConditionChecks Owner, long Version, Task<T> Work, Task Published, long Started)? _sample;

        public async Task ReadAsync(ConditionChecks owner, Func<T>? read, T unavailable,
            Action<T> publish, CancellationToken token)
        {
            if (read is null)
            {
                return;
            }

            while (!owner.Retired)
            {
                token.ThrowIfCancellationRequested();
                if (_sample is not { } current)
                {
                    var version = owner.SampleVersion;
                    var started = Stopwatch.GetTimestamp();
                    var work = Task.Run(ReadWithinBudget);
                    var published = PublishAsync();
                    current = (owner, version, work, published, started);
                    if (!published.IsCompleted)
                    {
                        _sample = current;
                    }

                    T ReadWithinBudget()
                    {
                        try
                        {
                            var result = read();
                            return Stopwatch.GetElapsedTime(started) < ProbeTimeout ? result : unavailable;
                        }
                        catch (Exception)
                        {
                            // An unavailable source is a false process check or unknown power.
                            return unavailable;
                        }
                    }

                    async Task PublishAsync()
                    {
                        var result = await work;
                        if (!owner.Retired && owner.SampleVersion == version)
                        {
                            publish(result);
                        }
                        _sample = null;
                    }
                }

                var left = ProbeTimeout - Stopwatch.GetElapsedTime(current.Started);
                if (left > TimeSpan.Zero)
                {
                    try
                    {
                        await current.Work.WaitAsync(left, token);
                    }
                    catch (TimeoutException)
                    {
                        // The OS call retains its slot until it returns.
                    }
                }
                // A timely result can be waiting on the dispatcher. When a wake invalidates it,
                // wait for its slot to be freed and sample again instead of using the old answer.
                if (current.Work.IsCompleted)
                {
                    await current.Published.WaitAsync(token);
                    if (current.Owner != owner || current.Version != owner.SampleVersion)
                    {
                        continue;
                    }
                    return;
                }
                if (!owner.Retired && _sample?.Work == current.Work)
                {
                    publish(unavailable);
                }
                return;
            }
        }
    }

    /// <summary>Allow the user to retry restoration before exiting. Keep the dispatcher running for admin UI.</summary>
    public async Task<bool> CloseAsync()
    {
        if (_disposed)
        {
            return true;
        }

        _closing = true;
        await StopAsync();
        if (Phase == SessionPhase.Recovery)
        {
            _closing = false;
            Changed?.Invoke();
            return false;
        }

        try
        {
            await Task.Run(Dispose);
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Write($"Provider cleanup failed ({ex.GetType().Name}).");
            _closing = false;
            Phase = SessionPhase.Recovery;
            Changed?.Invoke();
            return false;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        if (Busy)
        {
            throw new InvalidOperationException("Await CloseAsync before disposing an in-flight session.");
        }
        ResetSession();
        _provider.Dispose();
        if (_provider is ILiveAwakeOptions live)
        {
            live.AppliedChanged -= OnAppliedChanged;
        }
        if (_provider is IAwakeResumeSource resume)
        {
            resume.Resumed -= OnResumed;
        }
        if (_provider is IAwakeStatusSource source)
        {
            source.ProtectionLost -= OnProtectionLost;
        }
        _disposed = true;
    }
}
