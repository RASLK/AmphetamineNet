using System.Collections.Concurrent;
using System.Threading.Channels;
using AmphetamineNet.Services;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class ResumeSessionTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Duration = TimeSpan.FromMinutes(5);
    private static readonly AwakeOptions DisplayOn = new(false, true);

    [Fact]
    public async Task RepeatedWakeReappliesTheOptionsOnceAndKeepsTheDeadline()
    {
        var provider = new ResumeProvider();
        var clock = new TestClock();
        var dispatch = new PostedCallbacks();
        using var session = new AwakeSession(provider, clock, dispatch.Post);
        await session.StartAsync(DisplayOn, Duration);
        var originalDeadline = session.EndsAt;
        clock.Advance(TimeSpan.FromMinutes(3));

        provider.Resume();
        provider.Resume();
        Assert.True(session.Partial);
        var reapplied = NextPhase(session, SessionPhase.Active);
        await dispatch.RunNextAsync();
        await reapplied.WaitAsync(Timeout);
        dispatch.Drain();

        Assert.Equal(new[] { DisplayOn, DisplayOn }, provider.Applies.ToArray());
        Assert.Equal(originalDeadline, session.EndsAt);
        Assert.Equal(TimeSpan.FromMinutes(2), session.Remaining);
        Assert.False(session.Partial);
        Assert.True(session.Applied.DisplayAwake);
        Assert.Equal(0, provider.Releases);
    }

    [Fact]
    public async Task WakePastDeadlineReleasesWithoutCreatingAnotherRequest()
    {
        var provider = new ResumeProvider();
        var clock = new TestClock();
        var dispatch = new PostedCallbacks();
        using var session = new AwakeSession(provider, clock, dispatch.Post);
        await session.StartAsync(DisplayOn, Duration);
        clock.Advance(Duration);

        provider.Resume();
        var ended = NextPhase(session, SessionPhase.Ended);
        await dispatch.RunNextAsync();
        await ended.WaitAsync(Timeout);

        Assert.Equal(DisplayOn, Assert.Single(provider.Applies));
        Assert.Equal(1, provider.Releases);
        Assert.Null(session.EndsAt);
    }

    [Fact]
    public async Task QueuedManualUpdateCannotRestoreRequestsAfterWakeWithoutMains()
    {
        var provider = new ResumeProvider();
        var dispatch = new PostedCallbacks();
        var mains = true;
        using var session = new AwakeSession(provider, new TestClock(), dispatch.Post);
        await session.StartConditionalAsync(default, null, null, null, () => Volatile.Read(ref mains));
        using var allowApply = new ManualResetEventSlim();
        var readyToApply = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        provider.BeforeApply = () =>
        {
            readyToApply.SetResult();
            if (!allowApply.Wait(Timeout))
            {
                throw new TimeoutException();
            }
        };
        var update = session.UpdateAsync(DisplayOn);
        try
        {
            await readyToApply.Task.WaitAsync(Timeout);
            Volatile.Write(ref mains, false);
            provider.Resume();
            allowApply.Set();
            // The previously queued apply runs before the dispatcher receives the wake.
            await update.WaitAsync(Timeout);
            await dispatch.RunNextAsync();

            Assert.Equal(default, Assert.Single(provider.Applies));
            Assert.Equal(SessionPhase.Paused, session.Phase);
            Assert.Equal(DisplayOn, session.Options);
            Assert.Equal(1, provider.Releases);
            Assert.False(session.AwaitingPowerStatus);
        }
        finally
        {
            allowApply.Set();
            await update.WaitAsync(Timeout);
            await session.CloseAsync().WaitAsync(Timeout);
        }
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public Task WakeDoesNotReapplyWithAnUnpublishedPreWakeCondition(bool byProcess, bool completeBeforeWake) => PanelTestSession.RunAsync(async () =>
    {
        var provider = new ResumeProvider();
        var clock = new TestClock();
        var dispatch = new PostedCallbacks();
        using var session = new AwakeSession(provider, clock, dispatch.Post);
        using var finishOldRead = new ManualResetEventSlim();
        using var oldReadReturning = new ManualResetEventSlim();
        var oldReadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var condition = true;
        var reads = 0;

        bool Check()
        {
            var observed = Volatile.Read(ref condition);
            if (Interlocked.Increment(ref reads) == 3)
            {
                oldReadStarted.SetResult();
                if (!finishOldRead.Wait(Timeout))
                {
                    throw new TimeoutException();
                }
                oldReadReturning.Set();
            }
            return observed;
        }

        await session.StartConditionalAsync(DisplayOn, null, null,
            byProcess ? Check : null, byProcess ? null : () => Check());
        clock.Tick();
        await dispatch.RunNextAsync();
        await oldReadStarted.Task.WaitAsync(Timeout);
        Volatile.Write(ref condition, false);

        try
        {
            if (completeBeforeWake)
            {
                finishOldRead.Set();
                Assert.True(oldReadReturning.Wait(Timeout));
                // The worker has the old answer. Delay its publication beyond the probe deadline.
                Thread.Sleep(TimeSpan.FromMilliseconds(1200));
            }

            provider.Resume();
            var completed = NextPhase(session, byProcess ? SessionPhase.Ended : SessionPhase.Paused);
            await dispatch.RunNextAsync();
            Assert.Equal(3, Volatile.Read(ref reads));
            Assert.Equal(SessionPhase.Updating, session.Phase);

            finishOldRead.Set();
            await completed.WaitAsync(Timeout);

            Assert.Equal(4, Volatile.Read(ref reads));
            Assert.Equal(DisplayOn, Assert.Single(provider.Applies));
            Assert.Equal(1, provider.Releases);
            if (!byProcess)
            {
                Assert.False(session.AwaitingPowerStatus);
            }
        }
        finally
        {
            finishOldRead.Set();
            await session.CloseAsync().WaitAsync(Timeout);
        }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WakeDuringApplyWaitsForCommittedOptions(bool updating)
    {
        var provider = new ResumeProvider();
        var clock = new TestClock();
        var dispatch = new PostedCallbacks();
        using var session = new AwakeSession(provider, clock, dispatch.Post);
        if (updating)
        {
            await session.StartAsync(default, Duration);
        }

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var allowFinish = new ManualResetEventSlim();
        var blockedCall = updating ? 2 : 1;
        provider.AfterApply = count =>
        {
            if (count == blockedCall)
            {
                entered.SetResult();
                if (!allowFinish.Wait(Timeout))
                {
                    throw new TimeoutException();
                }
            }
        };
        var inFlight = updating ? session.UpdateAsync(DisplayOn) : session.StartAsync(DisplayOn, Duration);
        try
        {
            await entered.Task.WaitAsync(Timeout);
            Assert.Equal(updating ? SessionPhase.Updating : SessionPhase.Starting, session.Phase);
            provider.Resume();
            await dispatch.RunNextAsync();
            Assert.Equal(blockedCall, provider.Applies.Count);
            Assert.False(inFlight.IsCompleted);

            allowFinish.Set();
            await inFlight.WaitAsync(Timeout);
            var originalDeadline = session.EndsAt;
            Assert.True(session.Lost);

            var reapplied = NextPhase(session, SessionPhase.Active);
            await dispatch.RunNextAsync();
            await reapplied.WaitAsync(Timeout);
            Assert.Equal(blockedCall + 1, provider.Applies.Count);
            Assert.Equal(DisplayOn, provider.Applies.Last());
            Assert.Equal(originalDeadline, session.EndsAt);
            Assert.False(session.Lost);
        }
        finally
        {
            allowFinish.Set();
            await inFlight.WaitAsync(Timeout);
            await session.CloseAsync().WaitAsync(Timeout);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task QueuedWakeCannotReapplyAfterStopOrClose(bool closing)
    {
        var provider = new ResumeProvider();
        var dispatch = new PostedCallbacks();
        using var session = new AwakeSession(provider, new TestClock(), dispatch.Post);
        await session.StartAsync(DisplayOn, null);
        provider.Resume();

        if (closing)
        {
            Assert.True(await session.CloseAsync());
            Assert.False(provider.HasResumeSubscriber);
        }
        else
        {
            await session.StopAsync();
            await session.StartAsync(default, null);
        }

        // A later wake can mark the current requests while delivery of its event is pending.
        // The already queued notification belongs to the old session.
        provider.MarkLost();
        await dispatch.RunNextAsync();
        Assert.Equal(closing ? SessionPhase.Ended : SessionPhase.Active, session.Phase);
        Assert.Equal(closing ? new[] { DisplayOn } : new[] { DisplayOn, default }, provider.Applies.ToArray());
        Assert.Equal(1, provider.Releases);
    }

    [Fact]
    public async Task FailedDisposeKeepsTheWakeSubscriptionUntilRetrySucceeds()
    {
        var provider = new ResumeProvider { RejectDispose = true };
        var dispatch = new PostedCallbacks();
        using var session = new AwakeSession(provider, new TestClock(), dispatch.Post);
        await session.StartAsync(DisplayOn, null);

        try
        {
            Assert.False(await session.CloseAsync());
            Assert.True(provider.HasResumeSubscriber);
        }
        finally
        {
            provider.RejectDispose = false;
        }

        Assert.True(await session.CloseAsync());
        Assert.False(provider.HasResumeSubscriber);
    }

    private static Task NextPhase(AwakeSession session, SessionPhase phase)
    {
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        session.Changed += OnChanged;
        return reached.Task;

        void OnChanged()
        {
            if (session.Phase == phase)
            {
                session.Changed -= OnChanged;
                reached.SetResult();
            }
        }
    }

    private sealed class ResumeProvider : IKeepAwakeProvider, IAwakeResumeSource
    {
        private volatile bool _lost;

        public bool SupportsClosedLid => false;
        public bool RequiresReapply => _lost;
        public event EventHandler? Resumed;
        public bool HasResumeSubscriber => Resumed is not null;
        public ConcurrentQueue<AwakeOptions> Applies { get; } = new();
        public int Releases { get; private set; }
        public bool RejectDispose { get; set; }
        public Action? BeforeApply { get; set; }
        public Action<int>? AfterApply { get; set; }

        public AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken cancellationToken) =>
            TryApply(options, cancellationToken, allowReapply: true) ?? throw new InvalidOperationException();

        public AppliedAwakeOptions? TryApply(AwakeOptions options, CancellationToken cancellationToken, bool allowReapply)
        {
            BeforeApply?.Invoke();
            cancellationToken.ThrowIfCancellationRequested();
            if (_lost && !allowReapply)
            {
                return null;
            }
            Applies.Enqueue(options);
            _lost = false;
            AfterApply?.Invoke(Applies.Count);
            return new AppliedAwakeOptions(false, options.PreventDisplaySleep && !_lost);
        }

        public void MarkLost() => _lost = true;

        public void Resume()
        {
            MarkLost();
            Resumed?.Invoke(this, EventArgs.Empty);
        }

        public void Release()
        {
            Releases++;
            _lost = false;
        }

        public void Dispose()
        {
            if (RejectDispose)
            {
                throw new InvalidOperationException();
            }
            _lost = false;
        }
    }

    private sealed class PostedCallbacks
    {
        private readonly Channel<Action> _callbacks = Channel.CreateUnbounded<Action>();

        public void Post(Action callback) => Assert.True(_callbacks.Writer.TryWrite(callback));

        public async Task RunNextAsync()
        {
            var callback = await _callbacks.Reader.ReadAsync().AsTask().WaitAsync(Timeout);
            callback();
        }

        public void Drain()
        {
            while (_callbacks.Reader.TryRead(out var callback))
            {
                callback();
            }
        }
    }

    private sealed class TestClock : TimeProvider
    {
        private static readonly DateTimeOffset Epoch = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        private long _elapsedTicks;
        private Action? _tick;

        public override DateTimeOffset GetUtcNow() => Epoch.AddTicks(Volatile.Read(ref _elapsedTicks));

        public void Advance(TimeSpan amount) => Interlocked.Add(ref _elapsedTicks, amount.Ticks);

        public void Tick() => _tick?.Invoke();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _tick = () => callback(state);
            return new ManualTimer(() => _tick = null);
        }

        private sealed class ManualTimer(Action dispose) : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;
            public void Dispose() => dispose();

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }
}
