using AmphetamineNet.Services;
using Xunit;
using static AmphetamineNet.Native.IoKitNative;

namespace AmphetamineNet.Tests;

public sealed class MacKeepAwakeServiceTests
{
    private static readonly AwakeOptions SystemOnly = new(false, false);
    private static readonly AwakeOptions WithClosedLid = new(true, false);
    private static readonly AwakeOptions WithDisplay = new(false, true);

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(null, false)]
    public void ClosedLidSupportDependsOnThePresenceOfAPhysicalLid(bool? lidClosed, bool supported)
    {
        var power = new FakePower { LidClosed = lidClosed };
        using var provider = CreateProvider(power);

        Assert.Equal(supported, provider.SupportsClosedLid);
        Assert.Equal(supported, provider.SupportsClosedLid);
        Assert.Equal(1, power.LidReads);
        Assert.Equal(lidClosed, provider.IsLidClosed());
    }

    [Fact]
    public void DesktopMacKeepsSystemAndDisplayAssertionsWhenAskedForClosedLidProtection()
    {
        var power = new FakePower { LidClosed = null, SleepState = new(true, true) };
        var journal = new MemoryJournal();
        using var provider = new MacKeepAwakeService(power, new ManualClock(), journal);
        Assert.Equal(new AppliedAwakeOptions(false, true), provider.Apply(WithDisplay, default));
        Assert.Equal(0, power.LidReads);
        var assertionIds = power.Assertions.Keys.ToArray();

        Assert.Equal(new AppliedAwakeOptions(false, true), provider.Apply(WithDisplay with { AllowClosedLid = true }, default));
        Assert.Equal(assertionIds, power.Assertions.Keys);
        Assert.Equal(3, power.CreateAttempts);
        Assert.Equal(0, power.SleepReads);
        Assert.Equal(0, power.AuthorizationAttempts);
        Assert.Empty(power.SleepWrites);
        Assert.Empty(power.ClamshellWrites);
        Assert.Equal(MacSleepRecoveryEntry.None, journal.Read());

        provider.Release();
        Assert.Empty(power.Assertions);
    }

    [Fact]
    public void DesktopMacCanRestoreSleepFromAnOldRecoveryRecordWithoutCheckingTheLid()
    {
        var power = new FakePower { LidClosed = null, SleepState = new(true, true) };
        var journal = new MemoryJournal();
        journal.Save(MacSleepRecoveryEntry.Settled);
        using var provider = new MacKeepAwakeService(power, new ManualClock(), journal);

        Assert.Equal(MacSleepRecoveryStatus.DecisionRequired, provider.CheckSleepRecovery());
        Assert.Equal(MacSleepRecoveryStatus.None, provider.ResolveSleepRecovery(restoreSleep: true));
        Assert.Equal(new MacSleepState(false, false), power.SleepState);
        Assert.Equal(MacSleepRecoveryEntry.None, journal.Read());
        Assert.Equal(0, power.LidReads);
        Assert.Equal(0, power.AuthorizationAttempts);
        Assert.Equal(new[] { false }, power.SleepWrites);
        Assert.Empty(power.ClamshellWrites);
    }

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
        using var provider = new MacKeepAwakeService(power, clock, new MemoryJournal());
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
    public void AgentLidStaysPartialUntilAnExplicitManualRequestAuthorizesIt()
    {
        var power = new FakePower();
        using var shared = new SharedPowerRequests(CreateProvider(power));
        using var manual = shared.CreateClient();
        using var agent = shared.CreateClient(allowAuthorization: false);

        Assert.True(manual.Apply(WithDisplay, default).DisplayAwake);
        var assertionIds = power.Assertions.Keys.ToArray();
        Assert.False(agent.Apply(WithClosedLid, default).ClosedLid);
        Assert.False(agent.Apply(WithClosedLid, default).ClosedLid);
        Assert.False(power.HelperInstalled);
        Assert.Equal(0, power.AuthorizationAttempts);
        Assert.Empty(power.SleepWrites);
        Assert.Empty(power.ClamshellWrites);
        Assert.Equal(assertionIds, power.Assertions.Keys);

        var options = new AwakeOptions(AllowClosedLid: true, PreventDisplaySleep: true);
        Assert.Equal(new AppliedAwakeOptions(true, true), manual.Apply(options, default));
        Assert.True(power.HelperInstalled);
        Assert.Equal(1, power.AuthorizationAttempts);
        Assert.True(((ILiveAwakeOptions)agent).CurrentApplied.ClosedLid);
        Assert.True(manual.Apply(WithDisplay, default).DisplayAwake);
        Assert.Single(power.SleepWrites);

        agent.Release();
        Assert.Equal(new[] { true, false }, power.SleepWrites);
        Assert.Equal(assertionIds, power.Assertions.Keys);
        Assert.Equal(new AppliedAwakeOptions(false, true), ((ILiveAwakeOptions)manual).CurrentApplied);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AgentUsesAnInstalledHelperOnlyWhenItsCommandsAreAuthorized(bool usable)
    {
        var power = new FakePower { HelperInstalled = true, HelperUsable = usable };
        using var shared = new SharedPowerRequests(CreateProvider(power));
        using var agent = shared.CreateClient(allowAuthorization: false);

        Assert.Equal(new AppliedAwakeOptions(usable, true),
            agent.Apply(new AwakeOptions(AllowClosedLid: true, PreventDisplaySleep: true), default));
        Assert.Equal(3, power.Assertions.Count);
        Assert.Equal(0, power.AuthorizationAttempts);
        Assert.Equal(usable ? new[] { true } : [], power.SleepWrites);
        Assert.Equal(usable ? new[] { true } : [], power.ClamshellWrites);
    }

    [Fact]
    public void AddingDisplayDoesNotRecheckOrReleaseAnAcceptedLidRequest()
    {
        var power = new FakePower { HelperInstalled = true };
        using var shared = new SharedPowerRequests(CreateProvider(power));
        using var manual = shared.CreateClient();
        using var agent = shared.CreateClient(allowAuthorization: false);

        Assert.True(manual.Apply(WithClosedLid, default).ClosedLid);
        var sleepReads = power.SleepReads;
        var systemIds = power.Assertions.Keys.ToArray();
        power.NextSleepRead = new(true, null);
        Assert.True(agent.Apply(WithDisplay, default).DisplayAwake);
        power.NextSleepRead = null;

        Assert.True(((ILiveAwakeOptions)manual).CurrentApplied.ClosedLid);
        Assert.Equal(sleepReads, power.SleepReads);
        Assert.Equal(0, power.AuthorizationAttempts);
        Assert.Equal(new[] { true }, power.SleepWrites);
        Assert.Equal(new[] { true }, power.ClamshellWrites);
        Assert.All(systemIds, id => Assert.Contains(id, power.Assertions.Keys));
    }

    [Fact]
    public void ReleasingDisplayKeepsARemainingLidRequestWithoutRechecking()
    {
        var power = new FakePower { SleepState = new(true, true) };
        using var shared = new SharedPowerRequests(CreateProvider(power));
        using var manual = shared.CreateClient();
        using var agent = shared.CreateClient(allowAuthorization: false);

        Assert.True(manual.Apply(WithClosedLid, default).ClosedLid);
        var systemIds = power.Assertions.Keys.ToArray();
        Assert.True(agent.Apply(WithDisplay, default).DisplayAwake);
        var sleepReads = power.SleepReads;
        power.NextSleepRead = new(true, null);
        agent.Release();
        power.NextSleepRead = null;

        Assert.True(((ILiveAwakeOptions)manual).CurrentApplied.ClosedLid);
        Assert.Equal(sleepReads, power.SleepReads);
        Assert.Equal(0, power.AuthorizationAttempts);
        Assert.Empty(power.SleepWrites);
        Assert.Empty(power.ClamshellWrites);
        Assert.Equal(systemIds, power.Assertions.Keys);
    }

    [Fact]
    public void DisplayChangesAfterAnUnconfirmedHeartbeatKeepTheLidRequestRetryable()
    {
        var power = new FakePower { HelperInstalled = true };
        var clock = new ManualClock();
        using var shared = new SharedPowerRequests(new MacKeepAwakeService(power, clock, new MemoryJournal()));
        using var manual = shared.CreateClient();
        using var agent = shared.CreateClient(allowAuthorization: false);

        Assert.True(manual.Apply(WithClosedLid, default).ClosedLid);
        power.NextSleepRead = new(true, null);
        clock.Current.FireQueuedCallback();
        Assert.True(((IAwakeStatusSource)manual).IsProtectionLost);

        Assert.True(agent.Apply(WithDisplay, default).DisplayAwake);
        agent.Release();
        Assert.True(((IAwakeStatusSource)manual).IsProtectionLost);
        Assert.Equal(new[] { true }, power.SleepWrites);
        Assert.Equal(new[] { true }, power.ClamshellWrites);

        Assert.True(manual.Apply(WithClosedLid, default).ClosedLid);
        Assert.False(((IAwakeStatusSource)manual).IsProtectionLost);
        Assert.Equal(new[] { true }, power.SleepWrites);
        Assert.DoesNotContain(false, power.ClamshellWrites);
    }

    [Fact]
    public void AgentRollbackDoesNotAuthorizeWhenExternalLidProtectionDisappears()
    {
        var power = new FakePower { SleepState = new(true, true) };
        using var stop = new CancellationTokenSource();
        using var shared = new SharedPowerRequests(CreateProvider(power));
        using var manual = shared.CreateClient();
        using var agent = shared.CreateClient(allowAuthorization: false);

        Assert.True(agent.Apply(WithClosedLid, default).ClosedLid);
        Assert.True(manual.Apply(WithDisplay, default).DisplayAwake);
        var assertionIds = power.Assertions.Keys.ToArray();
        power.OnCloseClamshellConnection = () =>
        {
            power.SleepState = new(false, false);
            stop.Cancel();
        };

        Assert.ThrowsAny<OperationCanceledException>(() => agent.Apply(SystemOnly, stop.Token));
        Assert.False(((ILiveAwakeOptions)agent).CurrentApplied.ClosedLid);
        Assert.True(((ILiveAwakeOptions)manual).CurrentApplied.DisplayAwake);
        Assert.Equal(0, power.AuthorizationAttempts);
        Assert.Empty(power.SleepWrites);
        Assert.Equal(assertionIds, power.Assertions.Keys);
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

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task DisablingLidProtectionRetriesRestoreAndKeepsTheOriginalSession(int failedAttempts)
    {
        var requiresManualRetry = failedAttempts == 2;
        var power = new FakePower();
        var clock = new ManualClock();
        var journal = new MemoryJournal();
        var provider = new MacKeepAwakeService(power, clock, journal);
        using var session = new AwakeSession(provider, clock, action => action());
        await session.StartAsync(WithClosedLid, TimeSpan.FromMinutes(5));
        var expectedDeadline = session.EndsAt;
        var assertionIds = power.Assertions.Keys.ToArray();
        clock.Advance(TimeSpan.FromMinutes(1));

        power.WriteSleep = (disable, _) =>
        {
            if (failedAttempts-- <= 0)
            {
                power.SleepState = new(disable, disable);
            }

            return true; // An exit code of zero is not confirmation from the OS.
        };
        await session.UpdateAsync(SystemOnly);

        Assert.Equal(SessionPhase.Active, session.Phase);
        Assert.Equal(expectedDeadline, session.EndsAt);
        Assert.Equal(TimeSpan.FromMinutes(4), session.Remaining);
        Assert.Equal(assertionIds, power.Assertions.Keys);
        Assert.Equal(new[] { true, false, false }, power.SleepWrites);
        if (requiresManualRetry)
        {
            Assert.True(provider.HasPendingClosedLidRestore);
            Assert.True(session.Partial);
            Assert.Equal(MacSleepRecoveryEntry.Settled, journal.Read());
            await session.UpdateAsync(SystemOnly);
        }

        Assert.False(provider.HasPendingClosedLidRestore);
        Assert.False(session.Partial);
        Assert.Equal(expectedDeadline, session.EndsAt);
        Assert.Equal(assertionIds, power.Assertions.Keys);
        Assert.Equal(new MacSleepState(false, false), power.SleepState);
        Assert.Equal(MacSleepRecoveryEntry.None, journal.Read());
        Assert.Equal(1, power.AuthorizationAttempts);
    }

    [Fact]
    public void RestartNeverWritesUntilTheUserChoosesRecoveryAndRetainsUnconfirmedRecovery()
    {
        var directory = Directory.CreateTempSubdirectory("mac-sleep-recovery-test-");
        try
        {
            var path = Path.Combine(directory.FullName, "storage", "recovery");
            var journal = new MacSleepRecoveryJournal(path);
            var power = new FakePower
            {
                BeforeSleepCommand = () => Assert.Equal(MacSleepRecoveryEntry.Prepared,
                    new MacSleepRecoveryJournal(path).Read()),
            };
            // Model a forced exit by abandoning the provider without invoking Release or Dispose.
            var first = new MacKeepAwakeService(power, new ManualClock(), journal);
            Assert.True(first.Apply(WithClosedLid, default).ClosedLid);
            Assert.Equal(MacSleepRecoveryEntry.Settled, new MacSleepRecoveryJournal(path).Read());
            power.Assertions.Clear();
            power.BeforeSleepCommand = null;

            using var second = new MacKeepAwakeService(power, new ManualClock(), new MacSleepRecoveryJournal(path));
            Assert.Equal(MacSleepRecoveryStatus.DecisionRequired, second.CheckSleepRecovery());
            Assert.False(second.Apply(WithClosedLid, default).ClosedLid);
            Assert.Equal(new[] { true }, power.SleepWrites);

            power.WriteSleep = (_, _) => true;
            Assert.Equal(MacSleepRecoveryStatus.Unavailable, second.ResolveSleepRecovery(restoreSleep: true));
            Assert.Equal(MacSleepRecoveryEntry.Settled, journal.Read());

            power.WriteSleep = null;
            Assert.Equal(MacSleepRecoveryStatus.None, second.ResolveSleepRecovery(restoreSleep: true));
            Assert.Equal(new MacSleepState(false, false), power.SleepState);
            Assert.Equal(MacSleepRecoveryEntry.None, journal.Read());
            Assert.Equal(new[] { true, false, false }, power.SleepWrites);
            Assert.Equal(1, power.AuthorizationAttempts);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("Prepared")]
    [InlineData("Settled")]
    [InlineData("Invalid")]
    public void LeavingASuspiciousSettingPersistsTheChoiceWithoutTouchingTheSystem(string entryName)
    {
        var entry = Enum.Parse<MacSleepRecoveryEntry>(entryName);
        var power = new FakePower { SleepState = new(true, true) };
        var journal = new MemoryJournal();
        journal.Save(entry);
        using (var provider = new MacKeepAwakeService(power, new ManualClock(), journal))
        {
            Assert.Equal(entry == MacSleepRecoveryEntry.Invalid
                    ? MacSleepRecoveryStatus.Unavailable : MacSleepRecoveryStatus.DecisionRequired,
                provider.CheckSleepRecovery());
            if (entry == MacSleepRecoveryEntry.Invalid)
            {
                Assert.Equal(MacSleepRecoveryStatus.Unavailable, provider.ResolveSleepRecovery(restoreSleep: true));
            }
            Assert.Equal(MacSleepRecoveryStatus.None, provider.ResolveSleepRecovery(restoreSleep: false));
        }

        var reads = power.SleepReads;
        using var restarted = new MacKeepAwakeService(power, new ManualClock(), journal);
        Assert.Equal(MacSleepRecoveryStatus.None, restarted.CheckSleepRecovery());
        Assert.Equal(reads, power.SleepReads);
        Assert.Equal(MacSleepRecoveryEntry.LeftUnchanged, journal.Read());
        Assert.Equal(new MacSleepState(true, true), power.SleepState);
        Assert.Empty(power.SleepWrites);
        Assert.Equal(0, power.AuthorizationAttempts);
    }

    [Fact]
    public void LeavingAnUnreadableJournalNeverRequiresReadingTheOldRecordOrWritingSleep()
    {
        var journal = new MemoryJournal { ReadError = true };
        var power = new FakePower();
        using var provider = new MacKeepAwakeService(power, new ManualClock(), journal);
        Assert.Equal(MacSleepRecoveryStatus.Unavailable, provider.CheckSleepRecovery());
        Assert.Equal(MacSleepRecoveryStatus.None, provider.ResolveSleepRecovery(false));
        journal.ReadError = false;
        Assert.Equal(MacSleepRecoveryEntry.LeftUnchanged, journal.Read());
        Assert.Empty(power.SleepWrites);
    }

    [Fact]
    public void MissingJournalSkipsSystemReadAndUnwritableJournalPreventsGlobalChange()
    {
        var power = new FakePower();
        var journal = new MemoryJournal { SaveError = true };
        using var provider = new MacKeepAwakeService(power, new ManualClock(), journal);
        Assert.Equal(MacSleepRecoveryStatus.None, provider.CheckSleepRecovery());
        Assert.Equal(0, power.SleepReads);

        Assert.False(provider.Apply(WithClosedLid, default).ClosedLid);
        Assert.Empty(power.SleepWrites);
        Assert.Empty(power.ClamshellWrites);
        Assert.Equal(2, power.Assertions.Count);
    }

    [Fact]
    public void CorruptJournalRequiresAnExplicitChoiceAndCanBeLeftWithoutAnOsWrite()
    {
        var directory = Directory.CreateTempSubdirectory("mac-sleep-recovery-test-");
        try
        {
            var path = Path.Combine(directory.FullName, "recovery");
            File.WriteAllText(path, "v1:settled");
            var power = new FakePower { SleepState = new(true, true) };
            using var provider = new MacKeepAwakeService(power, new ManualClock(), new MacSleepRecoveryJournal(path));

            Assert.Equal(MacSleepRecoveryStatus.Unavailable, provider.CheckSleepRecovery());
            Assert.Equal(MacSleepRecoveryStatus.Unavailable, provider.ResolveSleepRecovery(restoreSleep: true));
            Assert.Equal("v1:settled", File.ReadAllText(path));
            Assert.Equal(MacSleepRecoveryStatus.None, provider.ResolveSleepRecovery(restoreSleep: false));
            Assert.Equal(MacSleepRecoveryEntry.LeftUnchanged, new MacSleepRecoveryJournal(path).Read());
            Assert.Equal(0, power.SleepReads);
            Assert.Empty(power.SleepWrites);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void InterruptedCommandIntentIsRetainedWhenTheSystemStillReportsSleepEnabled()
    {
        var power = new FakePower();
        var journal = new MemoryJournal();
        journal.Save(MacSleepRecoveryEntry.Prepared);
        using var provider = new MacKeepAwakeService(power, new ManualClock(), journal);
        Assert.Equal(MacSleepRecoveryStatus.Interrupted, provider.CheckSleepRecovery());
        Assert.Equal(MacSleepRecoveryStatus.Unavailable, provider.ResolveSleepRecovery(restoreSleep: true));
        Assert.Equal(MacSleepRecoveryEntry.Prepared, journal.Read());
        power.SleepState = new(null, true);
        Assert.Equal(MacSleepRecoveryStatus.Unavailable, provider.ResolveSleepRecovery(restoreSleep: true));
        Assert.Equal(MacSleepRecoveryEntry.Prepared, journal.Read());
        Assert.Empty(power.SleepWrites);

        power.SleepState = new(true, true);
        Assert.Equal(MacSleepRecoveryStatus.None, provider.ResolveSleepRecovery(restoreSleep: true));
        Assert.Equal(MacSleepRecoveryEntry.None, journal.Read());
        Assert.Equal(new[] { false }, power.SleepWrites);
        Assert.Equal(0, power.AuthorizationAttempts);
    }

    [Fact]
    public void ConfirmedEnabledStateClearsASettledJournalWithoutAWriteToTheSystem()
    {
        var power = new FakePower();
        var journal = new MemoryJournal();
        journal.Save(MacSleepRecoveryEntry.Settled);
        using var provider = new MacKeepAwakeService(power, new ManualClock(), journal);
        Assert.Equal(MacSleepRecoveryStatus.None, provider.CheckSleepRecovery());
        Assert.Equal(MacSleepRecoveryEntry.None, journal.Read());
        Assert.Empty(power.SleepWrites);
        Assert.Equal(0, power.AuthorizationAttempts);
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
        using var provider = new MacKeepAwakeService(power, clock, new MemoryJournal());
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
        using var provider = new MacKeepAwakeService(power, clock, new MemoryJournal());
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
        using var provider = new MacKeepAwakeService(power, clock, new MemoryJournal());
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
        using var provider = new MacKeepAwakeService(power, clock, new MemoryJournal());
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
        using var provider = new MacKeepAwakeService(power, clock, new MemoryJournal());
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

    private static MacKeepAwakeService CreateProvider(FakePower power) => new(power, new ManualClock(), new MemoryJournal());

    internal sealed class MemoryJournal : IMacSleepRecoveryJournal
    {
        private MacSleepRecoveryEntry _entry;
        public bool SaveError { get; init; }

        public bool ReadError { get; set; }
        public MacSleepRecoveryEntry Read() => ReadError ? throw new UnauthorizedAccessException() : _entry;
        public void Save(MacSleepRecoveryEntry entry)
        {
            if (SaveError)
            {
                throw new IOException("Cannot save the journal.");
            }

            _entry = entry;
        }

        public void Remove() => _entry = MacSleepRecoveryEntry.None;
    }

    internal sealed class FakePower : IMacPowerBackend
    {
        public bool IsSupported => true;
        public Dictionary<uint, string> Assertions { get; } = [];
        public List<bool> SleepWrites { get; } = [];
        public List<bool> ClamshellWrites { get; } = [];
        public int CreateAttempts { get; private set; }
        public int AuthorizationAttempts { get; private set; }
        public int CloseCalls { get; private set; }
        public int LidReads { get; private set; }
        public int SleepReads { get; private set; }
        public string? RejectAssertion { get; set; }
        public bool? LidClosed { get; init; } = false;
        public MacSleepState SleepState { get; set; } = new(false, false);
        public MacSleepState? NextSleepRead { get; set; }
        public bool HasPendingCommand { get; set; }
        public bool HelperInstalled { get; set; }
        public bool HelperUsable { get; set; } = true;
        public Func<CancellationToken, bool> Authorize { get; set; } = _ => true;
        public Action? BeforeSleepCommand { get; set; }
        public Action? OnCloseClamshellConnection { get; set; }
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

        public bool? ReadLidClosed()
        {
            LidReads++;
            return LidClosed;
        }

        public MacSleepState ReadSleepState()
        {
            SleepReads++;
            var state = NextSleepRead ?? SleepState;
            NextSleepRead = null;
            return state;
        }

        public MacSleepState ReadSleepState(bool expectedDisabled, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ReadSleepState();
        }

        public bool TrySetClamshellProtection(bool disable, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ClamshellWrites.Add(disable);
            return WriteClamshell?.Invoke(disable, cancellationToken) ?? true;
        }

        public void CloseClamshellConnection()
        {
            CloseCalls++;
            OnCloseClamshellConnection?.Invoke();
        }

        public bool EnsurePowerProtect(bool allowAuthorization, Action? prepare, Action? finish, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (HelperInstalled)
            {
                return HelperUsable;
            }
            if (!allowAuthorization)
            {
                return false;
            }

            AuthorizationAttempts++;
            prepare?.Invoke();
            try
            {
                HelperInstalled = Authorize(cancellationToken);
                return HelperInstalled && HelperUsable;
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
        private DateTimeOffset _time = DateTimeOffset.UnixEpoch;
        public ManualTimer Current { get; private set; } = null!;
        public override DateTimeOffset GetUtcNow() => _time;
        public void Advance(TimeSpan elapsed) => _time += elapsed;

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
