using AmphetamineNet.Services;

namespace AmphetamineNet.Tests;

public sealed class LinuxShortcutsTests
{
    [Fact]
    public async Task ManualEnableOffersDefaultsAndPublishesActualTriggers()
    {
        var portal = new FakePortal { Bound = new() { [LinuxShortcuts.ToggleId] = "Super+A" } };
        var ui = new Queue<Action>();
        var toggles = 0;
        var extensions = 0;
        using var owner = await RegisterAsync(portal, ui.Enqueue, () => toggles++, () => extensions++);

        Assert.NotNull(owner);
        Assert.True(owner.IsActive);
        Assert.Equal("Super+A", owner.ToggleTrigger);
        Assert.Null(owner.ExtendTrigger);
        Assert.Equal(
            [new(LinuxShortcuts.ToggleId, "Start", "CTRL+ALT+SHIFT+a"), new(LinuxShortcuts.ExtendId, "Extend", "CTRL+ALT+SHIFT+e")],
            portal.Requested);
        Assert.False(portal.Listed);
        portal.Activated!(LinuxShortcuts.ToggleId);
        portal.Activated(LinuxShortcuts.ExtendId);
        portal.Activated("unknown");
        Assert.Equal(0, toggles);

        Drain(ui);
        Assert.Equal(1, toggles);
        Assert.Equal(0, extensions);
    }

    [Fact]
    public async Task AutomaticEnableOnlyRequestsPreviouslyBoundActions()
    {
        var portal = new FakePortal
        {
            Existing = new() { [LinuxShortcuts.ExtendId] = "Super+E", ["unknown"] = "F6" },
            Bound = new() { [LinuxShortcuts.ExtendId] = "Super+E" }
        };
        var toggles = 0;
        var extensions = 0;
        using var owner = await RegisterAsync(portal, action => action(), () => toggles++, () => extensions++, onlyExisting: true);

        Assert.NotNull(owner);
        Assert.True(portal.Listed);
        Assert.Equal(new(LinuxShortcuts.ExtendId, "Extend", null), Assert.Single(portal.Requested));
        portal.Changed!(new Dictionary<string, string?>
        {
            [LinuxShortcuts.ToggleId] = "Super+A",
            [LinuxShortcuts.ExtendId] = "Super+E"
        });
        portal.Activated!(LinuxShortcuts.ToggleId);
        portal.Activated(LinuxShortcuts.ExtendId);
        Assert.Null(owner.ToggleTrigger);
        Assert.Equal("Super+E", owner.ExtendTrigger);
        Assert.Equal(0, toggles);
        Assert.Equal(1, extensions);
    }

    [Fact]
    public async Task AutomaticEnableWithNoKnownActionsSkipsBinding()
    {
        var portal = new FakePortal { Existing = new() { ["unknown"] = "F5" } };
        using var owner = await RegisterAsync(portal, action => action(), () => { }, () => { }, onlyExisting: true);

        Assert.Null(owner);
        Assert.True(portal.Listed);
        Assert.Empty(portal.Requested);
        Assert.Equal(1, portal.Disposals);
        Assert.Null(portal.Activated);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DeferredActivationCannotRunAfterDisposalOrSessionLoss(bool disposed)
    {
        var portal = new FakePortal();
        var ui = new Queue<Action>();
        var toggles = 0;
        var changes = 0;
        using var owner = await RegisterAsync(portal, ui.Enqueue, () => toggles++, () => { });
        Assert.NotNull(owner);
        owner.Changed += (_, _) => changes++;

        portal.Activated!(LinuxShortcuts.ToggleId);
        if (disposed)
        {
            owner.Dispose();
        }
        else
        {
            portal.Closed!();
            portal.Closed();
        }

        Assert.False(owner.IsActive);
        Assert.Null(owner.ToggleTrigger);
        Drain(ui);
        Assert.Equal(0, toggles);
        Assert.Equal(disposed ? 0 : 1, changes);
    }

    [Theory]
    [InlineData(1u, false)]
    [InlineData(2u, true)]
    public async Task UserCanConfigureOnVersionTwoAndSeeTheUpdatedTrigger(uint version, bool supported)
    {
        var portal = new FakePortal { Version = version };
        var ui = new Queue<Action>();
        using var owner = await RegisterAsync(portal, ui.Enqueue, () => { }, () => { });
        Assert.NotNull(owner);
        var changed = false;
        owner.Changed += (_, _) => changed = true;

        Assert.Equal(supported, owner.CanConfigure);
        Assert.Equal(supported, await owner.TryConfigureAsync(CancellationToken.None));
        Assert.Equal(supported, portal.Configured);
        portal.Changed!(new Dictionary<string, string?> { [LinuxShortcuts.ToggleId] = "Super+X" });

        Assert.False(changed);
        Drain(ui);
        Assert.True(changed);
        Assert.Equal("Super+X", owner.ToggleTrigger);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancellationOrDeadlineDuringBindingReleasesPortal(bool cancelExplicitly)
    {
        var portal = new FakePortal { Pending = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        using var cancellation = new CancellationTokenSource();
        var registration = RegisterAsync(portal, action => action(), () => { }, () => { },
            token: cancellation.Token, timeout: cancelExplicitly ? TimeSpan.FromSeconds(5) : TimeSpan.FromMilliseconds(100));
        await portal.BindingStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (cancelExplicitly)
        {
            await cancellation.CancelAsync();
        }

        Assert.Null(await registration.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(1, portal.Disposals);
    }

    [Fact]
    public async Task RefusalDisposesAnUncommittedSession()
    {
        var portal = new FakePortal { Bound = null };
        var count = 0;
        var owner = await RegisterAsync(portal, action => action(), () => count++, () => count++);

        Assert.Null(owner);
        portal.Activated!(LinuxShortcuts.ToggleId);
        Assert.Equal(0, count);
        Assert.Equal(1, portal.Disposals);
    }

    [Fact]
    public async Task ActivationBeforeBindingCompletesIsIgnored()
    {
        var portal = new FakePortal { Pending = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        var activations = 0;
        var registration = RegisterAsync(portal, action => action(), () => activations++, () => { });
        await portal.BindingStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

        portal.Changed!(new Dictionary<string, string?> { [LinuxShortcuts.ToggleId] = "Super+P" });
        portal.Activated!(LinuxShortcuts.ToggleId);
        portal.Pending.SetResult(portal.Bound);
        using var owner = await registration.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.NotNull(owner);
        Assert.Equal("Super+P", owner.ToggleTrigger);
        Assert.Equal(0, activations);
        portal.Activated(LinuxShortcuts.ToggleId);
        Assert.Equal(1, activations);
    }

    private static Task<LinuxShortcuts?> RegisterAsync(
        FakePortal portal, Action<Action> post, Action toggle, Action extend,
        bool onlyExisting = false, CancellationToken token = default, TimeSpan? timeout = null) =>
        LinuxShortcuts.TryRegisterAsync(portal, post, toggle, extend, token, onlyExisting,
            timeout ?? TimeSpan.FromSeconds(5), "Start", "Extend");

    private static void Drain(Queue<Action> ui)
    {
        while (ui.TryDequeue(out var callback))
        {
            callback();
        }
    }

    private sealed class FakePortal : ILinuxShortcutsPortal
    {
        internal uint Version { get; init; } = 2;
        internal Dictionary<string, string?> Existing { get; init; } = [];
        internal Dictionary<string, string?>? Bound { get; init; } = new() { [LinuxShortcuts.ToggleId] = "Ctrl+A" };
        internal TaskCompletionSource<IReadOnlyDictionary<string, string?>?>? Pending { get; init; }
        internal TaskCompletionSource BindingStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal LinuxShortcutRequest[] Requested { get; private set; } = [];
        internal Action<string>? Activated { get; private set; }
        internal Action<IReadOnlyDictionary<string, string?>>? Changed { get; private set; }
        internal Action? Closed { get; private set; }
        internal bool Listed { get; private set; }
        internal bool Configured { get; private set; }
        internal int Disposals { get; private set; }

        public Task<uint> ConnectAsync(CancellationToken cancellation) => Task.FromResult(Version);
        public Task<bool> CreateSessionAsync(CancellationToken cancellation) => Task.FromResult(true);

        public Task<IReadOnlyDictionary<string, string?>?> ListAsync(CancellationToken cancellation)
        {
            Listed = true;
            return Task.FromResult<IReadOnlyDictionary<string, string?>?>(Existing);
        }

        public Task<IReadOnlyDictionary<string, string?>?> BindAsync(LinuxShortcutRequest[] requests, CancellationToken cancellation)
        {
            Requested = requests;
            BindingStarted.SetResult();
            return Pending?.Task.WaitAsync(cancellation) ?? Task.FromResult<IReadOnlyDictionary<string, string?>?>(Bound);
        }

        public Task WatchAsync(Action<string> activated, Action<IReadOnlyDictionary<string, string?>> changed, Action closed,
            CancellationToken cancellation)
        {
            Activated = activated;
            Changed = changed;
            Closed = closed;
            return Task.CompletedTask;
        }

        public Task<bool> ConfigureAsync(CancellationToken cancellation)
        {
            Configured = true;
            return Task.FromResult(true);
        }

        public void Dispose() => Disposals++;
    }
}
