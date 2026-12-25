using AmphetamineNet.Services;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class SessionConditionsTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Fact]
    public Task AbsoluteDeadlineRunsDuringApplyAndOnBattery() => PanelTestSession.RunAsync(async () =>
    {
        var clock = new ManualClock();
        using var provider = new FakeProvider();
        using var session = new AwakeSession(provider, clock, UiDispatch.Post);
        using var allowApply = new ManualResetEventSlim();
        var applying = NewSignal();
        provider.OnApply = _ =>
        {
            applying.SetResult();
            allowApply.Wait(Timeout);
        };
        var mains = true;
        var deadline = clock.GetUtcNow().AddMinutes(1).ToOffset(TimeSpan.FromHours(3));
        var start = session.StartConditionalAsync(default, null, deadline, null, () => mains);
        await applying.Task.WaitAsync(Timeout);
        clock.Advance(15);
        allowApply.Set();
        await start.WaitAsync(Timeout);
        Assert.Equal(deadline.ToUniversalTime(), session.EndsAt);
        Assert.Equal(TimeSpan.Zero, session.EndsAt!.Value.Offset);
        Assert.Equal(TimeSpan.FromSeconds(45), session.Remaining);
        Assert.False(session.CanExtend);
        mains = false;
        clock.Advance(5);
        await WaitForPhaseAsync(session, SessionPhase.Paused);
        Assert.Equal(TimeSpan.FromSeconds(40), session.Remaining);
        Assert.False(provider.Held);
        mains = true;
        clock.Advance(41);
        await WaitForPhaseAsync(session, SessionPhase.Ended);
        Assert.Equal(1, provider.Applies);
        Assert.Equal(1, provider.Releases);
        Assert.False(clock.Active);
    });

    [Fact]
    public Task DurationAndOptionsSurviveUnknownPowerAndBatteryUntilExplicitStop() => PanelTestSession.RunAsync(async () =>
    {
        var clock = new ManualClock();
        using var provider = new FakeProvider();
        using var session = new AwakeSession(provider, clock, UiDispatch.Post);
        bool? mains = null;
        var options = new AwakeOptions(true, true);
        await session.StartConditionalAsync(options, TimeSpan.FromMinutes(2), null, null, () => mains);
        Assert.True(session.Paused);
        Assert.True(session.AwaitingPowerStatus);
        Assert.False(session.IsActive);
        Assert.Equal(0, provider.Applies);
        Assert.Equal(TimeSpan.FromMinutes(2), session.Remaining);
        Assert.Null(session.EndsAt);

        mains = true;
        clock.Advance(120);
        await WaitForPhaseAsync(session, SessionPhase.Active);
        Assert.Equal(TimeSpan.FromMinutes(2), session.Remaining);
        Assert.True(session.CanExtend);
        Assert.Equal(options, provider.LastOptions);
        mains = false;
        clock.Advance(15);
        await WaitForPhaseAsync(session, SessionPhase.Paused);
        Assert.False(session.AwaitingPowerStatus);
        Assert.Equal(TimeSpan.FromSeconds(105), session.Remaining);
        await session.UpdateAsync(default);
        await session.StartAsync(default, null);
        Assert.Equal(1, provider.Applies);

        mains = true;
        clock.Advance(3600);
        await WaitForPhaseAsync(session, SessionPhase.Active);
        Assert.Equal(TimeSpan.FromSeconds(105), session.Remaining);
        Assert.Equal(options, provider.LastOptions);
        mains = false;
        clock.Advance(1);
        await WaitForPhaseAsync(session, SessionPhase.Paused);
        await session.StopAsync();
        mains = true;
        clock.Advance(120);
        Assert.Equal(SessionPhase.Ended, session.Phase);
        Assert.Equal(2, provider.Applies);
        Assert.Equal(2, provider.Releases);
        Assert.False(clock.Active);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task TerminalConditionDuringApplyCancelsAndReleasesLateSuccess(bool byProcess) =>
        PanelTestSession.RunAsync(async () =>
    {
        var clock = new ManualClock();
        using var provider = new FakeProvider();
        using var session = new AwakeSession(provider, clock, UiDispatch.Post);
        using var allowApply = new ManualResetEventSlim();
        var applying = NewSignal();
        var cancelled = NewSignal();
        provider.OnApply = token =>
        {
            using var registration = token.Register(() => cancelled.TrySetResult());
            applying.SetResult();
            allowApply.Wait(Timeout);
        };
        var alive = true;
        var start = session.StartConditionalAsync(default, null,
            byProcess ? null : clock.GetUtcNow().AddSeconds(30), byProcess ? () => alive : null, null);
        await applying.Task.WaitAsync(Timeout);
        alive = false;
        clock.Advance(30);
        try
        {
            await cancelled.Task.WaitAsync(Timeout);
            Assert.False(session.IsActive);
        }
        finally
        {
            allowApply.Set();
            await start.WaitAsync(Timeout);
        }
        Assert.Equal(SessionPhase.Ended, session.Phase);
        Assert.False(provider.Held);
        Assert.Equal(1, provider.Releases);
        Assert.False(clock.Active);
    });

    [Fact]
    public Task CloseWhilePausedDoesNotApplyOrReleaseAgain() => PanelTestSession.RunAsync(async () =>
    {
        var clock = new ManualClock();
        using var provider = new FakeProvider();
        using var session = new AwakeSession(provider, clock, UiDispatch.Post);
        var mains = false;
        await session.StartConditionalAsync(default, null, null, null, () => mains);
        Assert.True(session.Paused);
        Assert.True(await session.CloseAsync());
        Assert.Equal(SessionPhase.Ended, session.Phase);
        Assert.False(clock.Active);
        mains = true;
        clock.Advance(1);
        Assert.Equal(0, provider.Applies);
        Assert.Equal(0, provider.Releases);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task PowerLossDuringUpdateReleasesAndResumesWithTheRequestedOptions(bool failApply) =>
        PanelTestSession.RunAsync(async () =>
    {
        var clock = new ManualClock();
        using var provider = new FakeProvider();
        using var session = new AwakeSession(provider, clock, UiDispatch.Post);
        using var allowApply = new ManualResetEventSlim();
        var applying = NewSignal();
        var cancelled = NewSignal();
        var mains = true;
        var original = new AwakeOptions(true, false);
        var requested = new AwakeOptions(false, true);
        await session.StartConditionalAsync(original, TimeSpan.FromMinutes(1), null, null, () => mains);
        provider.OnApply = token =>
        {
            using var registration = token.Register(() => cancelled.TrySetResult());
            applying.SetResult();
            allowApply.Wait(Timeout);
            if (failApply)
            {
                throw new IOException();
            }
        };
        var update = session.UpdateAsync(requested);
        await applying.Task.WaitAsync(Timeout);
        mains = false;
        clock.Advance(10);
        try
        {
            await cancelled.Task.WaitAsync(Timeout);
            // Even if power returns before Apply unwinds, the observed loss must release first.
            mains = true;
        }
        finally
        {
            allowApply.Set();
            await update.WaitAsync(Timeout);
        }
        Assert.True(session.Paused);
        Assert.Equal(requested, session.Options);
        Assert.Equal(TimeSpan.FromSeconds(50), session.Remaining);
        Assert.Equal(1, provider.Releases);
        Assert.False(provider.Held);
        provider.OnApply = null;
        clock.Advance(20);
        await WaitForPhaseAsync(session, SessionPhase.Active);
        Assert.Equal(requested, provider.LastOptions);
        Assert.Equal(TimeSpan.FromSeconds(50), session.Remaining);
        await session.StopAsync();
    });

    [Fact]
    public Task UnresponsivePowerCheckPausesAndDoesNotBlockProcessExit() => PanelTestSession.RunAsync(async () =>
    {
        var clock = new ManualClock();
        using var provider = new FakeProvider();
        using var session = new AwakeSession(provider, clock, UiDispatch.Post);
        using var allowPower = new ManualResetEventSlim();
        var powerPending = NewSignal();
        var blockPower = false;
        var alive = true;
        var blockedSamples = 0;
        await session.StartConditionalAsync(default, null, null, () => alive, () =>
        {
            if (blockPower)
            {
                Interlocked.Increment(ref blockedSamples);
                powerPending.TrySetResult();
                allowPower.Wait(Timeout);
            }
            return true;
        });
        blockPower = true;
        clock.Advance(1);
        try
        {
            await powerPending.Task.WaitAsync(Timeout);
            await WaitForPhaseAsync(session, SessionPhase.Paused);
            Assert.True(session.AwaitingPowerStatus);
            Assert.False(provider.Held);
            alive = false;
            clock.Advance(1);
            await WaitForPhaseAsync(session, SessionPhase.Ended);
            Assert.Equal(1, Volatile.Read(ref blockedSamples));
            Assert.Equal(1, provider.Applies);
            Assert.Equal(1, provider.Releases);
        }
        finally
        {
            allowPower.Set();
        }
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task PromptProbeResultSurvivesADelayedUiContinuation(bool byProcess) =>
        PanelTestSession.RunAsync(async () =>
    {
        var clock = new ManualClock();
        using var provider = new FakeProvider();
        using var session = new AwakeSession(provider, clock, UiDispatch.Post);
        using var probed = new ManualResetEventSlim();
        bool Check()
        {
            probed.Set();
            return true;
        }

        var start = session.StartConditionalAsync(default, null, null,
            byProcess ? Check : null, byProcess ? null : () => Check());
        Assert.True(probed.Wait(Timeout));
        // Hold the dispatcher beyond the probe deadline after the worker has answered.
        Thread.Sleep(TimeSpan.FromMilliseconds(1200));
        await start.WaitAsync(Timeout);
        Assert.Equal(SessionPhase.Active, session.Phase);
        Assert.Equal(1, provider.Applies);
        await session.StopAsync();
    });

    [Fact]
    public Task ReturningPowerCannotRestartAPausedSessionAfterProcessExit() => PanelTestSession.RunAsync(async () =>
    {
        var clock = new ManualClock();
        using var provider = new FakeProvider();
        using var session = new AwakeSession(provider, clock, UiDispatch.Post);
        var alive = true;
        var mains = false;
        var timeUpdates = 0;
        session.TimeChanged += () => timeUpdates++;
        await session.StartConditionalAsync(default, null, null, () => alive, () => mains);
        Assert.True(session.Paused);
        alive = false;
        mains = true;
        clock.Advance(1);
        await WaitForPhaseAsync(session, SessionPhase.Ended);
        Assert.Equal(0, provider.Applies);
        Assert.Equal(0, timeUpdates);
        Assert.False(clock.Active);
    });

    [Fact]
    public Task PausingReleaseFailureRequiresRecoveryAndPreventsAutomaticResume() => PanelTestSession.RunAsync(async () =>
    {
        var clock = new ManualClock();
        using var provider = new FakeProvider();
        using var session = new AwakeSession(provider, clock, UiDispatch.Post);
        var mains = true;
        await session.StartConditionalAsync(default, null, null, null, () => mains);
        provider.FailRelease = true;
        mains = false;
        clock.Advance(1);
        await WaitForPhaseAsync(session, SessionPhase.Recovery);
        Assert.True(provider.Held);
        Assert.False(clock.Active);
        mains = true;
        clock.Advance(1);
        Assert.Equal(1, provider.Applies);
        provider.FailRelease = false;
        await session.StopAsync();
        Assert.Equal(SessionPhase.Ended, session.Phase);
        Assert.Equal(2, provider.Releases);
        Assert.False(provider.Held);
    });

    [Fact]
    public Task StoppingDuringAnOffDispatcherProbeDiscardsItsResultAndKeepsChecksSingleFlight() =>
        PanelTestSession.RunAsync(async () =>
    {
        var clock = new ManualClock();
        using var provider = new FakeProvider();
        using var session = new AwakeSession(provider, clock, UiDispatch.Post);
        using var allowProbe = new ManualResetEventSlim();
        var probing = NewSignal();
        var uiThread = Environment.CurrentManagedThreadId;
        var probeThread = 0;
        var nextProbes = 0;
        var first = session.StartConditionalAsync(default, null, null, null, () =>
        {
            probeThread = Environment.CurrentManagedThreadId;
            probing.SetResult();
            allowProbe.Wait(Timeout);
            return false;
        });
        await probing.Task.WaitAsync(Timeout);
        Assert.NotEqual(uiThread, probeThread);
        Assert.Equal(SessionPhase.Starting, session.Phase);
        await session.StopAsync().WaitAsync(Timeout);
        await first.WaitAsync(Timeout);
        Assert.Equal(SessionPhase.Ended, session.Phase);
        Assert.Equal(0, provider.Applies);

        var second = session.StartConditionalAsync(default, null, null, null, () =>
        {
            Interlocked.Increment(ref nextProbes);
            return true;
        });
        Assert.Equal(0, Volatile.Read(ref nextProbes));
        allowProbe.Set();
        await second.WaitAsync(Timeout);
        Assert.Equal(SessionPhase.Active, session.Phase);
        Assert.Equal(1, provider.Applies);
        Assert.True(await session.CloseAsync());
    });

    private static TaskCompletionSource NewSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static async Task WaitForPhaseAsync(AwakeSession session, SessionPhase phase)
    {
        var reached = NewSignal();
        void Check()
        {
            if (session.Phase == phase)
            {
                reached.TrySetResult();
            }
        }
        session.Changed += Check;
        try
        {
            Check();
            await reached.Task.WaitAsync(Timeout);
        }
        finally
        {
            session.Changed -= Check;
        }
    }

    private sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UnixEpoch;
        private ManualTimer? _timer;
        internal bool Active => _timer is { Active: true };
        public override DateTimeOffset GetUtcNow() => _now;
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            _timer = new ManualTimer(() => callback(state));

        internal void Advance(int seconds)
        {
            _now = _now.AddSeconds(seconds);
            if (Active)
            {
                _timer!.Tick();
            }
        }

        private sealed class ManualTimer(Action tick) : ITimer
        {
            internal bool Active { get; private set; } = true;
            internal void Tick() => tick();
            public bool Change(TimeSpan dueTime, TimeSpan period) => Active;
            public void Dispose() => Active = false;
            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed class FakeProvider : IKeepAwakeProvider
    {
        public bool SupportsClosedLid => true;
        internal int Applies { get; private set; }
        internal int Releases { get; private set; }
        internal bool Held { get; private set; }
        internal bool FailRelease { get; set; }
        internal AwakeOptions LastOptions { get; private set; }
        internal Action<CancellationToken>? OnApply { get; set; }

        public AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken token)
        {
            Applies++;
            LastOptions = options;
            OnApply?.Invoke(token);
            Held = true;
            return new AppliedAwakeOptions(options.AllowClosedLid, options.PreventDisplaySleep);
        }

        public void Release()
        {
            Releases++;
            if (FailRelease)
            {
                throw new IOException();
            }
            Held = false;
        }

        public void Dispose() => Held = false;
    }
}
