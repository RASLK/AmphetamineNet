namespace AmphetamineNet.Services;

internal sealed partial class AwakeSession
{
    internal readonly record struct TimingSnapshot(DateTimeOffset? Deadline, DateTimeOffset? DurationEnd,
        TimeSpan? Length);

    private readonly record struct FrozenDuration(TimeSpan Remaining, TimeSpan? Length);

    private FrozenDuration? _failedPowerEditDuration;

    internal long TimingRevision { get; private set; }
    internal DateTimeOffset? Deadline => _deadline;
    internal bool EditingPower { get; private set; }
    internal bool CanRetryPowerEdit => !IsClosing && Phase == SessionPhase.Failed && _failedPowerEditDuration.HasValue;

    internal TimingSnapshot CaptureTiming() => new(_deadline, _durationEndsAt, _length);

    internal bool ChangeDuration(int minutes) => minutes is >= 0 and <= 1440 &&
        TryEditTiming(TimingRevision, minutes == 0 ? null : TimeSpan.FromMinutes(minutes), null);

    internal bool TryEditTiming(long expectedRevision, TimeSpan? duration, DateTimeOffset? deadline)
    {
        var now = _clock.GetUtcNow();
        if (!CanChangeTiming(expectedRevision, now) || deadline <= now || duration <= TimeSpan.Zero ||
            duration > DateTimeOffset.MaxValue - now || (duration.HasValue && deadline.HasValue))
        {
            return false;
        }

        if (deadline == _deadline && duration is null && _durationEndsAt is null)
        {
            return true;
        }

        var newDeadline = deadline?.ToUniversalTime();
        SetTiming(new(newDeadline, now + duration, duration ?? (newDeadline - now)));
        return true;
    }

    internal bool TryRestoreTiming(long expectedRevision, TimingSnapshot timing)
    {
        var now = _clock.GetUtcNow();
        if (!CanChangeTiming(expectedRevision, now) || (timing.Deadline ?? timing.DurationEnd) <= now)
        {
            return false;
        }

        SetTiming(timing);
        return true;
    }

    internal Task EditPowerConditionAsync(Func<bool?>? onMains)
    {
        if (ShouldEnd() || Phase is not (SessionPhase.Active or SessionPhase.Paused) ||
            _checks?.ProcessAlive is not null)
        {
            return Task.CompletedTask;
        }

        ReplacePowerCondition(onMains);
        var active = Phase == SessionPhase.Active;
        return RunOperation(() => ApplyAsync(Options, updating: active, retainApplied: active, editingPower: true));
    }

    internal Task RetryPowerEditAsync(AwakeOptions options)
    {
        if (!CanRetryPowerEdit || _failedPowerEditDuration is not { } frozenDuration)
        {
            return Task.CompletedTask;
        }

        ResetSession();
        _durationRemaining = frozenDuration.Remaining;
        _length = frozenDuration.Length;
        return RunOperation(() => ApplyAsync(options, updating: false, editingPower: true));
    }

    private bool CanChangeTiming(long expectedRevision, DateTimeOffset now) =>
        expectedRevision == TimingRevision && !IsClosing && !_stopRequested && Phase == SessionPhase.Active &&
        _checks?.ProcessAlive is null && !(EndsAt <= now);

    private void SetTiming(TimingSnapshot timing)
    {
        _deadline = timing.Deadline;
        _durationEndsAt = timing.DurationEnd;
        _durationRemaining = null;
        _length = timing.Length;
        TimingRevision++;
        RefreshTimerOwnership();
        Changed?.Invoke();
    }
}
