using AmphetamineNet.Services;

namespace AmphetamineNet.Tests;

public sealed class SharedPowerRequestsTests
{
    private static readonly AwakeOptions Lid = new(AllowClosedLid: true, PreventDisplaySleep: false);
    private static readonly AwakeOptions Display = new(AllowClosedLid: false, PreventDisplaySleep: true);
    private static readonly AwakeOptions Both = new(AllowClosedLid: true, PreventDisplaySleep: true);
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(5);

    [Fact]
    public void RequestsAreCombinedAndOnlyLastClientReleasesNativeProtection()
    {
        var native = new NativeRequests();
        using var shared = new SharedPowerRequests(native);
        using var manual = shared.CreateClient();
        using var agent = shared.CreateClient();

        Assert.Equal(new AppliedAwakeOptions(true, false), manual.Apply(Lid, default));
        Assert.Equal(new AppliedAwakeOptions(false, true), agent.Apply(Display, default));
        Assert.Equal([Lid, Both], native.Applications);
        Assert.Equal(new AppliedAwakeOptions(true, false), Live(manual).CurrentApplied);

        manual.Dispose();
        Assert.Equal([Lid, Both, Display], native.Applications);
        Assert.True(native.SystemAwake);
        Assert.Equal(0, native.ReleaseCount);
        Assert.Equal(new AppliedAwakeOptions(false, true), Live(agent).CurrentApplied);

        agent.Release();
        agent.Release();
        Assert.False(native.SystemAwake);
        Assert.Equal(1, native.ReleaseCount);
        Assert.Equal(0, native.DisposeCount);
    }

    [Fact]
    public async Task DeniedLidIsRetriedOnlyByAnInterestedClientAndTheResultPropagates()
    {
        var native = new NativeRequests { RejectLid = true };
        using var shared = new SharedPowerRequests(native);
        using var manual = shared.CreateClient();
        using var agent = shared.CreateClient();
        using var lidAgent = shared.CreateClient();

        Assert.Equal(default, manual.Apply(Lid, default));
        Assert.Equal(new AppliedAwakeOptions(false, true), agent.Apply(Display, default));
        Assert.Equal([Lid, Display], native.Applications);
        Assert.Equal(default, Live(manual).CurrentApplied);

        var actualChanged = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Live(manual).AppliedChanged += (_, _) =>
        {
            if (Live(manual).CurrentApplied.ClosedLid)
            {
                actualChanged.TrySetResult();
            }
        };
        native.RejectLid = false;
        Assert.Equal(new AppliedAwakeOptions(true, false), lidAgent.Apply(Lid, default));
        await actualChanged.Task.WaitAsync(TestTimeout);
        lidAgent.Release();

        Assert.Equal([Lid, Display, Both], native.Applications);
        Assert.Equal(new AppliedAwakeOptions(true, false), Live(manual).CurrentApplied);
        Assert.Equal(new AppliedAwakeOptions(false, true), Live(agent).CurrentApplied);
    }

    [Fact]
    public void FailedApplyRollsBackWithoutReleasingAnotherClientsSystemRequest()
    {
        var native = new NativeRequests();
        using var shared = new SharedPowerRequests(native);
        using var manual = shared.CreateClient();
        using var agent = shared.CreateClient();
        manual.Apply(Display, default);
        native.ApplyFailures = 1;

        Assert.Throws<InvalidOperationException>(() => agent.Apply(Lid, default));
        agent.Release();

        Assert.Equal([Display, Both, Display], native.Applications);
        Assert.Equal(new AppliedAwakeOptions(false, true), Live(manual).CurrentApplied);
        Assert.True(native.SystemAwake);
        Assert.Equal(0, native.ReleaseCount);
    }

    [Fact]
    public void FailedRollbackAndFailedLastReleaseRemainRetryable()
    {
        var native = new NativeRequests();
        using var shared = new SharedPowerRequests(native);
        using var manual = shared.CreateClient();
        using var agent = shared.CreateClient();
        manual.Apply(Display, default);
        native.ApplyFailures = 2;

        Assert.Throws<InvalidOperationException>(() => agent.Apply(Lid, default));
        Assert.True(native.SystemAwake);
        Assert.Equal(default, Live(manual).CurrentApplied);
        agent.Release();
        Assert.True(Live(manual).CurrentApplied.DisplayAwake);
        Assert.Equal(0, native.ReleaseCount);

        native.ReleaseFailures = 1;
        Assert.Throws<InvalidOperationException>(manual.Dispose);
        Assert.Null(shared.LastConfirmed);
        Assert.True(native.SystemAwake);
        manual.Dispose();
        Assert.Equal(2, native.ReleaseCount);
        Assert.False(native.SystemAwake);
        Assert.Throws<ObjectDisposedException>(() => manual.Apply(Display, default));
    }

    [Fact]
    public void PendingLidCleanupCanBeRetriedWithoutLosingAnothersDisplayOrBaseRequest()
    {
        var native = new NativeRequests();
        using var shared = new SharedPowerRequests(native);
        using var manual = shared.CreateClient();
        using var agent = shared.CreateClient();
        manual.Apply(Lid, default);
        agent.Apply(Display, default);

        native.LidRestoreFailures = 1;
        Assert.Throws<InvalidOperationException>(manual.Release);
        Assert.True(((IPendingLidRestore)manual).HasPendingClosedLidRestore);
        Assert.True(Live(agent).CurrentApplied.DisplayAwake);
        Assert.True(native.SystemAwake);
        Assert.Equal(0, native.ReleaseCount);

        manual.Release();
        Assert.False(((IPendingLidRestore)manual).HasPendingClosedLidRestore);
        Assert.Equal([Lid, Both, Display, Display], native.Applications);
        Assert.True(Live(agent).CurrentApplied.DisplayAwake);
        Assert.True(native.SystemAwake);
        Assert.Equal(0, native.ReleaseCount);
    }

    [Fact]
    public void RejectedDisplayDowngradeRemainsVisibleAndCanBeRetried()
    {
        var native = new NativeRequests { SupportsClosedLid = false };
        using var shared = new SharedPowerRequests(native);
        using var manual = shared.CreateClient();
        using var agent = shared.CreateClient();
        manual.Apply(default, default);
        agent.Apply(Display, default);
        native.DisplayClearFailures = 2;

        Assert.False(Live(manual).CurrentApplied.DisplayAwake);
        Assert.True(agent.Apply(default, default).DisplayAwake);
        Assert.True(Live(agent).CurrentApplied.DisplayAwake);
        Assert.Throws<InvalidOperationException>(agent.Release);
        Assert.Equal(new AppliedAwakeOptions(false, true), shared.LastConfirmed);
        agent.Release();

        Assert.Equal([default, Display, default, default, default], native.Applications);
        Assert.False(Live(manual).CurrentApplied.DisplayAwake);
        Assert.True(native.SystemAwake);
        Assert.Equal(0, native.ReleaseCount);
    }

    [Fact]
    public async Task CancellationWhileWaitingAllowsIdleCleanupAndDoesNotTouchAnotherClient()
    {
        var native = new NativeRequests();
        using var shared = new SharedPowerRequests(native);
        using var manual = shared.CreateClient();
        using var agent = shared.CreateClient();
        using var canceled = new CancellationTokenSource();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var continueApply = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        native.AfterApply = _ =>
        {
            entered.TrySetResult();
            continueApply.Task.GetAwaiter().GetResult();
        };

        var manualApply = Task.Run(() => manual.Apply(Display, default));
        try
        {
            await entered.Task.WaitAsync(TestTimeout);
            var agentEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var agentApply = Task.Run(() =>
            {
                agentEntered.SetResult();
                return agent.Apply(Lid, canceled.Token);
            });
            await agentEntered.Task.WaitAsync(TestTimeout);
            canceled.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => agentApply.WaitAsync(TestTimeout));
            await Task.Run(agent.Dispose).WaitAsync(TestTimeout);
            Assert.Equal(default, Live(manual).CurrentApplied);
        }
        finally
        {
            continueApply.TrySetResult();
        }

        Assert.Equal(new AppliedAwakeOptions(false, true), await manualApply.WaitAsync(TestTimeout));
        Assert.Equal([Display], native.Applications);
        Assert.Equal(0, native.ReleaseCount);
    }

    [Fact]
    public async Task CancelAfterNativeSuccessRestoresOnlyTheRemainingDemand()
    {
        var native = new NativeRequests();
        using var shared = new SharedPowerRequests(native);
        using var manual = shared.CreateClient();
        using var agent = shared.CreateClient();
        using var stop = new CancellationTokenSource();
        manual.Apply(Display, default);
        native.AfterApply = options =>
        {
            if (options.AllowClosedLid)
            {
                stop.Cancel();
            }
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Task.Run(() => agent.Apply(Lid, stop.Token)));
        agent.Release();

        Assert.Equal([Display, Both, Display], native.Applications);
        Assert.True(Live(manual).CurrentApplied.DisplayAwake);
        Assert.True(native.SystemAwake);
        Assert.Equal(0, native.ReleaseCount);
    }

    [Fact]
    public void CancelledLidAttemptKeepsItsRestoreDebtAfterRollback()
    {
        var native = new NativeRequests { RejectLid = true };
        using var shared = new SharedPowerRequests(native);
        using var manual = shared.CreateClient();
        using var agent = shared.CreateClient();
        using var stop = new CancellationTokenSource();
        manual.Apply(Both, default);
        native.AfterApply = options =>
        {
            if (options.AllowClosedLid)
            {
                native.LidRestoreFailures = 2;
                stop.Cancel();
            }
        };

        Assert.ThrowsAny<OperationCanceledException>(() => agent.Apply(Lid, stop.Token));
        Assert.True(((IPendingLidRestore)agent).HasPendingClosedLidRestore);
        Assert.Throws<InvalidOperationException>(agent.Release);
        agent.Release();

        Assert.Equal([Both, Both, Display, Display, Display], native.Applications);
        Assert.False(((IPendingLidRestore)agent).HasPendingClosedLidRestore);
        Assert.True(Live(manual).CurrentApplied.DisplayAwake);
        Assert.True(native.SystemAwake);
        Assert.Equal(0, native.ReleaseCount);
    }

    [Fact]
    public async Task ConcurrentReleaseKeepsTheBaseAfterAQueuedApplyCommits()
    {
        var native = new NativeRequests();
        using var shared = new SharedPowerRequests(native);
        using var manual = shared.CreateClient();
        using var agent = shared.CreateClient();
        manual.Apply(Lid, default);
        var applying = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finishApply = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        native.AfterApply = options =>
        {
            if (options == Both)
            {
                applying.TrySetResult();
                finishApply.Task.GetAwaiter().GetResult();
            }
        };
        var apply = Task.Run(() => agent.Apply(Display, default));
        Task release;
        try
        {
            await applying.Task.WaitAsync(TestTimeout);
            var releasing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            release = Task.Run(() =>
            {
                releasing.SetResult();
                manual.Release();
            });
            await releasing.Task.WaitAsync(TestTimeout);
            Assert.False(release.IsCompleted);
        }
        finally
        {
            finishApply.TrySetResult();
        }

        Assert.Equal(new AppliedAwakeOptions(false, true), await apply.WaitAsync(TestTimeout));
        await release.WaitAsync(TestTimeout);
        Assert.Equal([Lid, Both, Display], native.Applications);
        Assert.True(native.SystemAwake);
        Assert.Equal(0, native.ReleaseCount);
    }

    [Fact]
    public async Task WindowsWakeRequiresEachOwnerToVerifyItsOwnConditions()
    {
        var native = new ResumableRequests();
        using var shared = new SharedPowerRequests(native);
        using var manual = shared.CreateClient();
        using var agent = shared.CreateClient();
        using var idle = shared.CreateClient();
        manual.Apply(default, default);
        agent.Apply(Display, default);
        var manualResume = ObserveResume(manual);
        var agentResume = ObserveResume(agent);
        var idleResume = ObserveResume(idle);

        native.Resume();
        await Task.WhenAll(manualResume, agentResume).WaitAsync(TestTimeout);
        Assert.Null(shared.LastConfirmed);
        Assert.False(idleResume.IsCompleted);
        Assert.Null(Resume(manual).TryApply(default, default, allowReapply: false));
        Assert.Equal(default(AppliedAwakeOptions), Resume(manual).TryApply(default, default, allowReapply: true));
        Assert.False(Resume(manual).RequiresReapply);
        Assert.True(Resume(agent).RequiresReapply);
        Assert.Equal(default, Live(agent).CurrentApplied);
        Assert.Equal([default, Display, default], native.Applications);

        Assert.Null(Resume(agent).TryApply(Display, default, allowReapply: false));
        Assert.Equal(new AppliedAwakeOptions(false, true), Resume(agent).TryApply(Display, default, allowReapply: true));
        Assert.False(Resume(agent).RequiresReapply);
        Assert.Equal([default, Display, default, Display], native.Applications);
        Assert.Equal(0, native.ReleaseCount);
    }

    [Fact]
    public async Task WakeDuringFirstApplyStillNotifiesItsNewOwner()
    {
        var native = new ResumableRequests();
        using var shared = new SharedPowerRequests(native);
        using var agent = shared.CreateClient();
        var resumed = ObserveResume(agent);
        native.AfterApply = _ => native.Resume();

        Assert.Equal(default, agent.Apply(Display, default));
        await resumed.WaitAsync(TestTimeout);
        Assert.True(Resume(agent).RequiresReapply);
        Assert.Equal(default, Live(agent).CurrentApplied);
    }

    [Fact]
    public async Task DisplayLossIsVisibleOnlyToOwnersOfThatOption()
    {
        var native = new NativeRequests { SupportsClosedLid = false };
        using var shared = new SharedPowerRequests(native);
        using var manual = shared.CreateClient();
        using var agent = shared.CreateClient();
        manual.Apply(default, default);
        agent.Apply(Display, default);
        var lost = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ((IAwakeStatusSource)agent).ProtectionLost += (_, _) => lost.TrySetResult();

        native.LoseProtection();
        await lost.Task.WaitAsync(TestTimeout);
        Assert.True(((IAwakeStatusSource)agent).IsProtectionLost);
        Assert.False(((IAwakeStatusSource)manual).IsProtectionLost);
        Assert.False(Live(agent).CurrentApplied.DisplayAwake);
        Assert.True(native.SystemAwake);

        Assert.True(agent.Apply(Display, default).DisplayAwake);
        Assert.False(((IAwakeStatusSource)agent).IsProtectionLost);
        Assert.Equal([default, Display, Display], native.Applications);
    }

    [Fact]
    public void OwnerDisposalIsRetryableAndOwnsNativeDisposal()
    {
        var native = new NativeRequests { ReleaseFailures = 1 };
        using var shared = new SharedPowerRequests(native);
        using var agent = shared.CreateClient();
        agent.Apply(default, default);

        Assert.Throws<InvalidOperationException>(shared.Dispose);
        Assert.Throws<ObjectDisposedException>(() => shared.CreateClient());
        Assert.Throws<ObjectDisposedException>(() => agent.Apply(default, default));
        shared.Dispose();
        shared.Dispose();
        agent.Dispose();

        Assert.Equal(2, native.DisposeCount);
        Assert.False(native.SystemAwake);
    }

    private static ILiveAwakeOptions Live(IKeepAwakeProvider client) => (ILiveAwakeOptions)client;

    private static IAwakeResumeSource Resume(IKeepAwakeProvider client) => (IAwakeResumeSource)client;

    private static Task ObserveResume(IKeepAwakeProvider client)
    {
        var resumed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Resume(client).Resumed += (_, _) => resumed.TrySetResult();
        return resumed.Task;
    }

    private class NativeRequests : IKeepAwakeProvider, IAwakeStatusSource, IPendingLidRestore
    {
        private bool _displayAwake;
        public bool SupportsClosedLid { get; init; } = true;
        public bool SystemAwake { get; protected set; }
        public bool IsProtectionLost { get; private set; }
        public bool HasPendingClosedLidRestore { get; private set; }
        public bool RejectLid { get; set; }
        public int ApplyFailures { get; set; }
        public int ReleaseFailures { get; set; }
        public int LidRestoreFailures { get; set; }
        public int DisplayClearFailures { get; set; }
        public int ReleaseCount { get; private set; }
        public int DisposeCount { get; private set; }
        public List<AwakeOptions> Applications { get; } = [];
        public Action<AwakeOptions>? AfterApply { get; set; }
        public event EventHandler? ProtectionLost;

        public virtual AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Applications.Add(options);
            SystemAwake = true;
            if (ApplyFailures > 0)
            {
                ApplyFailures--;
                throw new InvalidOperationException("Fake application failure.");
            }
            IsProtectionLost = false;
            HasPendingClosedLidRestore = !options.AllowClosedLid && LidRestoreFailures > 0;
            if (HasPendingClosedLidRestore)
            {
                LidRestoreFailures--;
            }
            if (!options.PreventDisplaySleep && _displayAwake && DisplayClearFailures > 0)
            {
                DisplayClearFailures--;
            }
            else
            {
                _displayAwake = options.PreventDisplaySleep;
            }
            AfterApply?.Invoke(options);
            return new AppliedAwakeOptions(options.AllowClosedLid && !RejectLid, _displayAwake);
        }

        public void LoseProtection()
        {
            IsProtectionLost = true;
            ProtectionLost?.Invoke(this, EventArgs.Empty);
        }

        public void Release()
        {
            ReleaseCount++;
            if (ReleaseFailures > 0)
            {
                ReleaseFailures--;
                throw new InvalidOperationException("Fake restoration failure.");
            }
            SystemAwake = false;
            _displayAwake = false;
        }

        public void Dispose()
        {
            DisposeCount++;
            Release();
        }
    }

    private sealed class ResumableRequests : NativeRequests, IAwakeResumeSource
    {
        public bool RequiresReapply { get; private set; }
        public event EventHandler? Resumed;

        public AppliedAwakeOptions? TryApply(AwakeOptions options, CancellationToken token, bool allowReapply)
        {
            if (RequiresReapply && !allowReapply)
            {
                return null;
            }
            RequiresReapply = false;
            return Apply(options, token);
        }

        public void Resume()
        {
            RequiresReapply = true;
            SystemAwake = false;
            Resumed?.Invoke(this, EventArgs.Empty);
        }
    }
}
