using AmphetamineNet.Services;
using Xunit;
using static AmphetamineNet.Native.IoKitNative;

namespace AmphetamineNet.Tests;

public sealed class MacKeepAwakeServiceTests
{
    private static readonly AwakeOptions SystemOnly = new(false, false);
    private static readonly AwakeOptions WithClosedLid = new(true, false);
    private static readonly AwakeOptions WithDisplay = new(false, true);

    [Fact]
    public void ChangingDisplayProtectionKeepsTheOriginalSystemAssertions()
    {
        var power = new FakePower();
        using var provider = CreateProvider(power);
        Assert.Equal(new AppliedAwakeOptions(false, false), provider.Apply(SystemOnly, default));
        var systemIds = power.Assertions.Keys.ToArray();

        power.RejectAssertion = PreventUserIdleDisplaySleep;
        Assert.False(provider.Apply(WithDisplay, default).DisplayAwake);
        Assert.Equal(systemIds, power.Assertions.Keys);

        power.RejectAssertion = null;
        Assert.True(provider.Apply(WithDisplay, default).DisplayAwake);
        Assert.Contains(PreventUserIdleDisplaySleep, power.Assertions.Values);
        Assert.False(provider.Apply(SystemOnly, default).DisplayAwake);
        Assert.Equal(systemIds, power.Assertions.Keys);

        provider.Release();
        Assert.Empty(power.Assertions);
        Assert.Equal(4, power.CreateAttempts);
    }

    [Fact]
    public void FailureOfTheSecondSystemAssertionLeavesTheFirstAvailableForCleanup()
    {
        var power = new FakePower { RejectAssertion = PreventSystemSleep };
        using var provider = CreateProvider(power);
        Assert.Throws<InvalidOperationException>(() => provider.Apply(WithClosedLid, default));
        Assert.Equal(PreventUserIdleSystemSleep, Assert.Single(power.Assertions.Values));
        Assert.Equal(0, power.AuthorizationAttempts);

        provider.Release();
        Assert.Empty(power.Assertions);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ExternalSleepDisabledBeforeOrDuringAuthorizationIsLeftAlone(bool initiallyDisabled)
    {
        var power = new FakePower();
        if (initiallyDisabled)
        {
            power.SleepState = new(true, true);
        }
        else
        {
            power.Authorize = _ =>
            {
                power.SleepState = new(true, true);
                return true;
            };
        }

        var clock = new ManualClock();
        using var provider = new MacKeepAwakeService(power, clock);
        Assert.True(provider.Apply(WithClosedLid, default).ClosedLid);
        clock.Current.FireQueuedCallback();
        provider.Release();

        Assert.Equal(new MacSleepState(true, true), power.SleepState);
        Assert.Equal(initiallyDisabled ? 0 : 1, power.AuthorizationAttempts);
        Assert.Empty(power.SleepWrites);
        Assert.Empty(power.ClamshellWrites);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(null, false)]
    [InlineData(false, null)]
    public void UnknownOrAlreadyDisabledPreferencesNeverTriggerGlobalWrites(bool? configured, bool? effective)
    {
        var power = new FakePower { SleepState = new(configured, effective) };
        using var provider = CreateProvider(power);
        Assert.False(provider.Apply(WithClosedLid, default).ClosedLid);
        Assert.Equal(2, power.Assertions.Count);
        provider.Release();

        Assert.Equal(0, power.AuthorizationAttempts);
        Assert.Empty(power.SleepWrites);
    }

    [Fact]
    public void AuthorizationDenialAllowsAnExplicitRetryWithoutResettingSystemProtection()
    {
        var power = new FakePower { Authorize = _ => false };
        using var provider = CreateProvider(power);
        Assert.False(provider.Apply(WithClosedLid, default).ClosedLid);
        Assert.Empty(power.SleepWrites);
        Assert.Empty(power.ClamshellWrites);

        power.Authorize = _ => true;
        Assert.True(provider.Apply(WithClosedLid, default).ClosedLid);
        Assert.Equal(2, power.CreateAttempts);
        Assert.Equal(2, power.AuthorizationAttempts);
        Assert.Equal(new[] { true }, power.SleepWrites);

        Assert.False(provider.Apply(SystemOnly, default).ClosedLid);
        Assert.Equal(new[] { true, false }, power.SleepWrites);
        Assert.Equal(new[] { true, false }, power.ClamshellWrites);
        Assert.Equal(2, power.Assertions.Count);
    }

    [Fact]
    public void CancellationDuringAuthorizationCompletesUiCleanupWithoutASecondPromptOrWrites()
    {
        using var cancellation = new CancellationTokenSource();
        var power = new FakePower
        {
            Authorize = _ =>
            {
                cancellation.Cancel();
                return true;
            },
        };
        using var provider = CreateProvider(power);
        List<string> callbacks = [];
        provider.PrepareForAdminPrompt = () => callbacks.Add("prepare");
        provider.FinishAdminPrompt = () => callbacks.Add("finish");

        Assert.ThrowsAny<OperationCanceledException>(() => provider.Apply(WithClosedLid, cancellation.Token));
        provider.Release();

        Assert.Equal(new[] { "prepare", "finish" }, callbacks);
        Assert.Equal(1, power.AuthorizationAttempts);
        Assert.Empty(power.SleepWrites);
        Assert.Empty(power.ClamshellWrites);
        Assert.Empty(power.Assertions);
    }

    [Fact]
    public void UnconfirmedSuccessfulPmsetCommandRestoresThePersistentPreference()
    {
        var power = new FakePower();
        power.WriteSleep = (disable, _) =>
        {
            power.SleepState = new(disable, false);
            return true;
        };
        using var provider = CreateProvider(power);

        Assert.False(provider.Apply(WithClosedLid, default).ClosedLid);
        Assert.Equal(new[] { true, false }, power.SleepWrites);
        Assert.Empty(power.ClamshellWrites);
        Assert.Equal(new MacSleepState(false, false), power.SleepState);
        Assert.Equal(2, power.Assertions.Count);
    }

    [Fact]
    public void ClamshellDenialRollsBackPmsetAndPreservesSystemAndDisplayProtection()
    {
        var power = new FakePower { WriteClamshell = (disable, _) => !disable };
        using var provider = CreateProvider(power);

        Assert.Equal(new AppliedAwakeOptions(false, true), provider.Apply(new AwakeOptions(true, true), default));
        Assert.Equal(new[] { true, false }, power.SleepWrites);
        Assert.Equal(new[] { true }, power.ClamshellWrites);
        Assert.Equal(new MacSleepState(false, false), power.SleepState);
        Assert.Equal(3, power.Assertions.Count);
    }

    [Fact]
    public void CancellationAfterPmsetStartedStillRestoresTheSettingAndDoesNotTouchClamshell()
    {
        using var cancellation = new CancellationTokenSource();
        var power = new FakePower();
        power.WriteSleep = (disable, _) =>
        {
            power.SleepState = new(disable, disable);
            if (disable)
            {
                cancellation.Cancel();
            }

            return true;
        };
        using var provider = CreateProvider(power);
        Assert.ThrowsAny<OperationCanceledException>(() => provider.Apply(WithClosedLid, cancellation.Token));
        provider.Release();

        Assert.Equal(new[] { true, false }, power.SleepWrites);
        Assert.Empty(power.ClamshellWrites);
        Assert.Equal(1, power.AuthorizationAttempts);
    }

    [Fact]
    public void CancellationBeforePmsetStartsLeavesSubsequentExternalChangesAlone()
    {
        using var cancellation = new CancellationTokenSource();
        var power = new FakePower();
        power.BeforeSleepCommand = () =>
        {
            cancellation.Cancel();
            power.SleepState = new(true, true);
        };
        using var provider = CreateProvider(power);

        Assert.ThrowsAny<OperationCanceledException>(() => provider.Apply(WithClosedLid, cancellation.Token));
        provider.Release();

        Assert.Empty(power.SleepWrites);
        Assert.Equal(new MacSleepState(true, true), power.SleepState);
    }

    [Fact]
    public void FailedReadBackOfRestoreRetainsOwnershipAndAllowsRetryWithoutAuthorization()
    {
        var power = new FakePower();
        using var provider = CreateProvider(power);
        Assert.True(provider.Apply(WithClosedLid, default).ClosedLid);
        power.WriteSleep = (_, _) => true;

        Assert.Throws<AggregateException>(provider.Release);
        Assert.Empty(power.Assertions);
        Assert.Equal(new MacSleepState(true, true), power.SleepState);
        Assert.Equal(new[] { true, false }, power.SleepWrites);

        power.WriteSleep = null;
        provider.Release();
        provider.Release();
        Assert.Equal(new MacSleepState(false, false), power.SleepState);
        Assert.Equal(new[] { true, false, false }, power.SleepWrites);
        Assert.Equal(new[] { true, false }, power.ClamshellWrites);
        Assert.Equal(1, power.AuthorizationAttempts);
    }

    [Fact]
    public void FailedClamshellRestoreKeepsTheRequestForRetryAndStillRestoresPmset()
    {
        var power = new FakePower();
        using var provider = CreateProvider(power);
        Assert.True(provider.Apply(WithClosedLid, default).ClosedLid);
        power.WriteClamshell = (disable, _) => disable;

        Assert.Throws<AggregateException>(provider.Release);
        Assert.Equal(new MacSleepState(false, false), power.SleepState);
        Assert.Equal(0, power.CloseCalls);
        Assert.Empty(power.Assertions);

        power.WriteClamshell = null;
        provider.Release();
        Assert.Equal(1, power.CloseCalls);
        Assert.Equal(new[] { true, false, false }, power.ClamshellWrites);
        Assert.Equal(new[] { true, false }, power.SleepWrites);
    }

    [Fact]
    public void AnUnfinishedPmsetCommandKeepsReleasePendingEvenWhenBothSleepValuesAreFalse()
    {
        var power = new FakePower();
        power.WriteSleep = (_, _) =>
        {
            power.HasPendingCommand = true;
            throw new InvalidOperationException("Command has not stopped.");
        };
        using var provider = CreateProvider(power);
        Assert.Throws<InvalidOperationException>(() => provider.Apply(WithClosedLid, default));
        Assert.Throws<AggregateException>(provider.Release);
        Assert.Empty(power.Assertions);

        power.HasPendingCommand = false;
        power.SleepState = new(true, true);
        power.WriteSleep = null;
        provider.Release();
        Assert.Equal(new[] { true, false }, power.SleepWrites);
        Assert.Equal(new MacSleepState(false, false), power.SleepState);
    }

    [Fact]
    public void StaleHeartbeatCannotWriteAfterReleaseOrDuringAnotherSession()
    {
        var power = new FakePower();
        var clock = new ManualClock();
        using var provider = new MacKeepAwakeService(power, clock);
        Assert.True(provider.Apply(WithClosedLid, default).ClosedLid);
        var previousTimer = clock.Current;
        provider.Release();
        previousTimer.FireQueuedCallback();
        Assert.Equal(new[] { true, false }, power.SleepWrites);

        Assert.True(provider.Apply(WithClosedLid, default).ClosedLid);
        power.SleepState = new(false, false);
        previousTimer.FireQueuedCallback();
        Assert.Equal(new[] { true, false, true }, power.SleepWrites);
        clock.Current.FireQueuedCallback();
        Assert.Equal(new[] { true, false, true, true }, power.SleepWrites);
    }

    [Fact]
    public async Task ReleasingCancelsAHeartbeatInProgressAndPreventsItFromReapplyingProtection()
    {
        var power = new FakePower();
        var clock = new ManualClock();
        using var provider = new MacKeepAwakeService(power, clock);
        Assert.True(provider.Apply(WithClosedLid, default).ClosedLid);
        power.SleepState = new(false, false);
        using var entered = new ManualResetEventSlim();
        power.WriteSleep = (_, token) =>
        {
            entered.Set();
            Assert.True(token.WaitHandle.WaitOne(TimeSpan.FromSeconds(5)));
            token.ThrowIfCancellationRequested();
            return true;
        };
        var lossReported = false;
        provider.ProtectionLost += (_, _) => lossReported = true;

        var queuedHeartbeat = Task.Run(clock.Current.FireQueuedCallback);
        Assert.True(entered.Wait(TimeSpan.FromSeconds(5)));
        await Task.Run(provider.Release).WaitAsync(TimeSpan.FromSeconds(5));
        await queuedHeartbeat.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(lossReported);
        Assert.Equal(new MacSleepState(false, false), power.SleepState);
        Assert.Equal(new[] { true, false }, power.ClamshellWrites);
        Assert.Empty(power.Assertions);
    }

    [Fact]
    public void FailedHeartbeatReportsLossOnceAndExplicitRetryReappliesTheClamshellRequest()
    {
        var power = new FakePower();
        var clock = new ManualClock();
        using var provider = new MacKeepAwakeService(power, clock);
        var losses = 0;
        provider.ProtectionLost += (_, _) => losses++;
        Assert.True(provider.Apply(WithClosedLid, default).ClosedLid);
        power.WriteClamshell = (disable, _) => !disable;
        clock.Current.FireQueuedCallback();
        clock.Current.FireQueuedCallback();

        Assert.Equal(1, losses);
        Assert.True(provider.IsProtectionLost);
        Assert.Equal(2, power.Assertions.Count);
        power.WriteClamshell = null;
        Assert.True(provider.Apply(WithClosedLid, default).ClosedLid);
        Assert.False(provider.IsProtectionLost);
        Assert.Equal(new[] { true, true, true }, power.ClamshellWrites);
        Assert.Equal(2, power.CreateAttempts);
    }

    [Fact]
    public void HeartbeatDoesNotTakeOwnershipWhenExternalProtectionEnds()
    {
        var power = new FakePower { SleepState = new(true, true) };
        var clock = new ManualClock();
        using var provider = new MacKeepAwakeService(power, clock);
        Assert.True(provider.Apply(WithClosedLid, default).ClosedLid);
        power.SleepState = new(false, false);

        clock.Current.FireQueuedCallback();
        Assert.True(provider.IsProtectionLost);
        provider.Release();
        Assert.Equal(0, power.AuthorizationAttempts);
        Assert.Empty(power.SleepWrites);
        Assert.Empty(power.ClamshellWrites);
    }

    [Fact]
    public void RetryAfterHeartbeatCannotReportSuccessWhileThePreviousCommandIsStillRunning()
    {
        var power = new FakePower();
        var clock = new ManualClock();
        using var provider = new MacKeepAwakeService(power, clock);
        Assert.True(provider.Apply(WithClosedLid, default).ClosedLid);
        power.SleepState = new(false, false);
        power.WriteSleep = (_, _) =>
        {
            power.SleepState = new(true, true);
            power.HasPendingCommand = true;
            throw new InvalidOperationException("Command has not stopped.");
        };

        clock.Current.FireQueuedCallback();
        Assert.True(provider.IsProtectionLost);
        Assert.Throws<InvalidOperationException>(() => provider.Apply(WithClosedLid, default));
        Assert.Equal(new[] { true }, power.ClamshellWrites);

        power.HasPendingCommand = false;
        power.WriteSleep = null;
        provider.Release();
        Assert.Equal(new MacSleepState(false, false), power.SleepState);
    }

    private static MacKeepAwakeService CreateProvider(FakePower power) => new(power, new ManualClock());

    private sealed class FakePower : IMacPowerBackend
    {
        public bool IsSupported => true;
        public Dictionary<uint, string> Assertions { get; } = [];
        public List<bool> SleepWrites { get; } = [];
        public List<bool> ClamshellWrites { get; } = [];
        public int CreateAttempts { get; private set; }
        public int AuthorizationAttempts { get; private set; }
        public int CloseCalls { get; private set; }
        public string? RejectAssertion { get; set; }
        public MacSleepState SleepState { get; set; } = new(false, false);
        public bool HasPendingCommand { get; set; }
        public Func<CancellationToken, bool> Authorize { get; set; } = _ => true;
        public Action? BeforeSleepCommand { get; set; }
        public Func<bool, CancellationToken, bool>? WriteSleep { get; set; }
        public Func<bool, CancellationToken, bool>? WriteClamshell { get; set; }

        public uint? TryCreateAssertion(string type)
        {
            var id = (uint)++CreateAttempts;
            if (type == RejectAssertion)
            {
                return null;
            }

            Assertions.Add(id, type);
            return id;
        }

        public void ReleaseAssertion(uint id) => Assert.True(Assertions.Remove(id));
        public bool? ReadLidClosed() => false;
        public MacSleepState ReadSleepState() => SleepState;

        public MacSleepState ReadSleepState(bool expectedDisabled, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return SleepState;
        }

        public bool TrySetClamshellProtection(bool disable, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ClamshellWrites.Add(disable);
            return WriteClamshell?.Invoke(disable, cancellationToken) ?? true;
        }

        public void CloseClamshellConnection() => CloseCalls++;

        public bool EnsurePowerProtect(Action? prepare, Action? finish, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AuthorizationAttempts++;
            prepare?.Invoke();
            try
            {
                return Authorize(cancellationToken);
            }
            finally
            {
                finish?.Invoke();
            }
        }

        public bool TrySetSleepDisabled(bool disable, CancellationToken cancellationToken, Action? onStarted = null)
        {
            BeforeSleepCommand?.Invoke();
            cancellationToken.ThrowIfCancellationRequested();
            onStarted?.Invoke();
            SleepWrites.Add(disable);
            if (WriteSleep is not null)
            {
                return WriteSleep(disable, cancellationToken);
            }

            SleepState = new(disable, disable);
            return true;
        }

        public void EnsureSleepCommandFinished()
        {
            if (HasPendingCommand)
            {
                throw new InvalidOperationException("Command has not stopped.");
            }
        }
    }

    private sealed class ManualClock : TimeProvider
    {
        public ManualTimer Current { get; private set; } = null!;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Current = new ManualTimer(callback, state);
            return Current;
        }
    }

    private sealed class ManualTimer(TimerCallback callback, object? state) : ITimer
    {
        // A callback already queued by the runtime can still run after Change or Dispose.
        public void FireQueuedCallback() => callback(state);
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;
        public void Dispose() { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
