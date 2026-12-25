using AmphetamineNet.Services;
using Xunit;
using DisplayInhibitor = AmphetamineNet.Services.LinuxKeepAwakeProvider.DisplayInhibitor;

namespace AmphetamineNet.Tests;

public sealed class LinuxKeepAwakeProviderTests
{
    [Fact]
    public void DisplayInhibitorIsIndependentAndTheSystemInhibitorIsReused()
    {
        var system = new Lease();
        var display = new Lease();
        var native = new Inhibitors(_ => system, _ => new DisplayInhibitor(display, default));
        using var provider = new LinuxKeepAwakeProvider(native);

        Assert.False(provider.SupportsClosedLid);
        Assert.Equal(new AppliedAwakeOptions(false, false), provider.Apply(new AwakeOptions(true, false), default));
        Assert.Equal(new AppliedAwakeOptions(false, true), provider.Apply(new AwakeOptions(true, true), default));
        Assert.Equal(new AppliedAwakeOptions(false, true), provider.Apply(new AwakeOptions(false, true), default));
        Assert.Equal(new AppliedAwakeOptions(false, false), provider.Apply(default, default));

        Assert.Equal(1, native.SystemCalls);
        Assert.Equal(1, native.DisplayCalls);
        Assert.Equal(0, system.Disposals);
        Assert.Equal(1, display.Disposals);

        provider.Release();
        provider.Release();

        Assert.Equal(1, system.Disposals);
        Assert.Equal(1, display.Disposals);
    }

    [Fact]
    public void MissingDisplayInhibitorReturnsPartialResultAndCanBeRetried()
    {
        var system = new Lease();
        var display = new Lease();
        DisplayInhibitor? available = null;
        var native = new Inhibitors(_ => system, _ => available);
        using var provider = new LinuxKeepAwakeProvider(native);
        var options = new AwakeOptions(false, true);

        Assert.Equal(new AppliedAwakeOptions(false, false), provider.Apply(options, default));
        Assert.Equal(0, system.Disposals);
        available = new DisplayInhibitor(display, default);

        Assert.Equal(new AppliedAwakeOptions(false, true), provider.Apply(options, default));
        Assert.Equal(1, native.SystemCalls);
        Assert.Equal(2, native.DisplayCalls);
    }

    [Fact]
    public void SystemInhibitorFailurePreventsADisplayOnlySession()
    {
        var system = new Lease();
        var fail = true;
        var native = new Inhibitors(
            _ => fail ? throw new InvalidOperationException("System inhibit was rejected") : system,
            _ => null);
        using var provider = new LinuxKeepAwakeProvider(native);

        Assert.Throws<InvalidOperationException>(() => provider.Apply(new AwakeOptions(false, true), default));
        Assert.Equal(0, native.DisplayCalls);
        provider.Release();

        fail = false;
        provider.Apply(default, default);
        Assert.Equal(2, native.SystemCalls);
    }

    [Fact]
    public void CancellationWhileAcquiringDisplayLeavesBothResourcesAvailableForCleanup()
    {
        using var cancellation = new CancellationTokenSource();
        var system = new Lease();
        var display = new Lease();
        var native = new Inhibitors(_ => system, token =>
        {
            Assert.Equal(cancellation.Token, token);
            cancellation.Cancel();
            return new DisplayInhibitor(display, default);
        });
        using var provider = new LinuxKeepAwakeProvider(native);

        Assert.Throws<OperationCanceledException>(() => provider.Apply(new AwakeOptions(false, true), cancellation.Token));
        provider.Release();

        Assert.Equal(1, system.Disposals);
        Assert.Equal(1, display.Disposals);
    }

    [Fact]
    public async Task DisplayOwnerLossIsReportedAndAReplacementKeepsTheOriginalSystemInhibitor()
    {
        using var ownerLost = new CancellationTokenSource();
        var system = new Lease();
        var oldDisplay = new Lease();
        var newDisplay = new Lease();
        var available = new DisplayInhibitor(oldDisplay, ownerLost.Token);
        var native = new Inhibitors(_ => system, _ => available);
        using var provider = new LinuxKeepAwakeProvider(native);
        var observation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        provider.ProtectionLost += (_, _) => observation.TrySetResult(provider.IsProtectionLost);
        var options = new AwakeOptions(false, true);

        Assert.True(provider.Apply(options, default).DisplayAwake);
        ownerLost.Cancel();
        Assert.True(await observation.Task.WaitAsync(TimeSpan.FromSeconds(5)));

        available = new DisplayInhibitor(newDisplay, default);
        Assert.True(provider.Apply(options, default).DisplayAwake);
        Assert.False(provider.IsProtectionLost);
        Assert.Equal(1, native.SystemCalls);
        Assert.Equal(1, oldDisplay.Disposals);
        Assert.Equal(0, system.Disposals);
    }

    [Fact]
    public void IntentionalDisconnectDoesNotReportLostProtection()
    {
        using var ownerLost = new CancellationTokenSource();
        var display = new Lease(ownerLost.Cancel);
        var native = new Inhibitors(_ => new Lease(), _ => new DisplayInhibitor(display, ownerLost.Token));
        using var provider = new LinuxKeepAwakeProvider(native);
        var reported = false;
        provider.ProtectionLost += (_, _) => reported = true;

        provider.Apply(new AwakeOptions(false, true), default);
        provider.Release();

        Assert.True(ownerLost.IsCancellationRequested);
        Assert.False(reported);
        Assert.False(provider.IsProtectionLost);
        Assert.Equal(1, display.Disposals);
    }

    [Fact]
    public void AFailedDisplayReleaseCanBeRetriedWithoutReleasingTheSystemTwice()
    {
        var fail = true;
        var system = new Lease();
        var display = new Lease(() =>
        {
            if (fail)
            {
                fail = false;
                throw new InvalidOperationException("Display release failed");
            }
        });
        var native = new Inhibitors(_ => system, _ => new DisplayInhibitor(display, default));
        using var provider = new LinuxKeepAwakeProvider(native);
        provider.Apply(new AwakeOptions(false, true), default);

        Assert.Throws<InvalidOperationException>(provider.Release);
        Assert.Equal(1, system.Disposals);
        Assert.Equal(1, display.Disposals);

        provider.Release();

        Assert.Equal(1, system.Disposals);
        Assert.Equal(2, display.Disposals);
    }

    private sealed class Inhibitors(
        Func<CancellationToken, IDisposable> acquireSystem,
        Func<CancellationToken, DisplayInhibitor?> acquireDisplay) : LinuxKeepAwakeProvider.ILinuxInhibitors
    {
        public int SystemCalls { get; private set; }
        public int DisplayCalls { get; private set; }

        public IDisposable InhibitSleep(CancellationToken cancellationToken)
        {
            SystemCalls++;
            return acquireSystem(cancellationToken);
        }

        public DisplayInhibitor? TryInhibitDisplay(CancellationToken cancellationToken)
        {
            DisplayCalls++;
            return acquireDisplay(cancellationToken);
        }
    }

    private sealed class Lease(Action? onDispose = null) : IDisposable
    {
        public int Disposals { get; private set; }

        public void Dispose()
        {
            Disposals++;
            onDispose?.Invoke();
        }
    }
}
