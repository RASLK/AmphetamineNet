using AmphetamineNet.Services;

namespace AmphetamineNet.Tests;

public sealed class CountdownCadenceTests
{
    [Fact]
    public async Task EarlyTickDoesNotSkipTheNextDisplayedSecond()
    {
        var clock = new ScheduledClock();
        using var session = new AwakeSession(new FakeProvider(), clock, action => action());
        var duration = TimeSpan.FromSeconds(4);
        var deadline = clock.GetUtcNow() + duration;
        await session.StartAsync(default, duration);
        var displayed = new List<string> { DisplayTime(session) };
        session.TimeChanged += () =>
        {
            var next = DisplayTime(session);
            if (next != displayed[^1])
            {
                displayed.Add(next);
            }
        };

        clock.FireNext(TimeSpan.FromTicks(-2_500));
        Assert.Equal(new[] { "0:04" }, displayed);

        // The second wake is late by 0.25 ms. A fixed period would arrive at 0:02.
        clock.FireNext(TimeSpan.FromTicks(2_500));
        Assert.Equal(new[] { "0:04", "0:03" }, displayed);
        Assert.Equal(deadline, session.EndsAt);
        Assert.Equal(deadline - clock.GetUtcNow(), session.Remaining);

        clock.FireNext(TimeSpan.Zero);
        clock.FireNext(TimeSpan.Zero);
        Assert.Equal(new[] { "0:04", "0:03", "0:02", "0:01" }, displayed);

        clock.FireNext(TimeSpan.FromMilliseconds(-1));
        Assert.True(session.IsActive);
        clock.FireNext(TimeSpan.Zero);
        Assert.InRange(clock.GetUtcNow(), deadline, deadline + TimeSpan.FromMilliseconds(1));
        Assert.True(session.Phase is SessionPhase.Stopping or SessionPhase.Ended);
        await session.StopAsync();
        Assert.Equal(SessionPhase.Ended, session.Phase);
    }

    [Fact]
    public async Task TimingEditKeepsAnEarlierConditionTick()
    {
        var clock = new ScheduledClock();
        using var session = new AwakeSession(new FakeProvider(), clock, action => action());
        await session.StartConditionalAsync(default, null, null, null, () => true);
        var nextConditionTick = clock.GetUtcNow().AddSeconds(1);
        clock.Advance(TimeSpan.FromMilliseconds(250));
        var deadline = clock.GetUtcNow().AddSeconds(3);
        Assert.True(session.TryEditTiming(session.TimingRevision, null, deadline));

        var observed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        session.PowerObserved += () => observed.TrySetResult();
        clock.FireNext(TimeSpan.Zero);
        Assert.Equal(nextConditionTick, clock.GetUtcNow());
        await observed.Task.WaitAsync(TimeSpan.FromSeconds(5));

        clock.FireNext(TimeSpan.Zero);
        Assert.Equal(deadline.AddSeconds(-2), clock.GetUtcNow());
        Assert.Equal("0:02", DisplayTime(session));
    }

    private static string DisplayTime(AwakeSession session) => Localization.FormatRemaining(session.Remaining!.Value);

    private sealed class ScheduledClock : TimeProvider
    {
        private ScheduledTimer? _timer;
        private long _ticks;

        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddTicks(_ticks);
        public override long GetTimestamp() => _ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public void Advance(TimeSpan duration) => _ticks += duration.Ticks;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _timer = new ScheduledTimer(this, () => callback(state));
            _timer.Change(dueTime, period);
            return _timer;
        }

        public void FireNext(TimeSpan jitter) => _timer!.Fire(jitter);

        private sealed class ScheduledTimer(ScheduledClock clock, Action callback) : ITimer
        {
            private long? _next;
            private TimeSpan _period;
            private bool _disposed;

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                if (_disposed)
                {
                    return false;
                }

                _next = dueTime == Timeout.InfiniteTimeSpan ? null : clock._ticks + dueTime.Ticks;
                _period = period;
                return true;
            }

            public void Fire(TimeSpan jitter)
            {
                var due = Assert.IsType<long>(_next);
                clock._ticks = due + jitter.Ticks;
                _next = _period == Timeout.InfiniteTimeSpan ? null : due + _period.Ticks;
                callback();
            }

            public void Dispose()
            {
                _disposed = true;
                _next = null;
            }

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed class FakeProvider : IKeepAwakeProvider
    {
        public bool SupportsClosedLid => false;
        public AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken token) => default;
        public void Release() { }
        public void Dispose() { }
    }
}
