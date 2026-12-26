using System.Text.Json;
using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class AgentSessionsTests
{
    [Fact]
    public Task DesktopRechecksConsentAndRecoveryAtDispatchTime() => PanelTestSession.RunAsync(async () =>
    {
        using var test = new Fixture();
        var call = new AgentCall(test.Client, "awake_acquire",
            JsonSerializer.SerializeToElement(new { requestId = Guid.NewGuid(), mode = "indefinite" }));
        var main = test.Main;
        Assert.True((await main.HandleAgentCallAsync(call, default)).IsError);
        main.EnableMcp = true;
        await main.SettingsWritten;
        Assert.True(AppSettings.Load(test.Path).EnableMcp);
        main.BlockStartup(true);
        Assert.True((await main.HandleAgentCallAsync(call, default)).IsError);
        Assert.False(test.Native.Held);
        main.BlockStartup(false);
        var started = await main.HandleAgentCallAsync(call, default);
        Assert.False(started.IsError);
        main.EnableMcp = false;
        await main.SettingsWritten;
        var stop = new AgentCall(test.Client, "awake_release",
            JsonSerializer.SerializeToElement(new { leaseId = started.Data.GetProperty("leaseId").GetGuid() }));
        Assert.True((await main.HandleAgentCallAsync(stop, default)).IsError);
        Assert.True(test.Native.Held);
        await test.Jobs.RevokeAsync(Assert.Single(test.Jobs.Jobs));
        Assert.False(test.Native.Held);
    });

    [Fact]
    public Task ManualAndTwoAgentsCannotStopEachOtherEvenThroughOneBridge() => PanelTestSession.RunAsync(async () =>
    {
        using var test = new Fixture();
        var main = test.Main;
        await main.Session.StartAsync(default, TimeSpan.FromMinutes(5));
        var end = main.Session.EndsAt;
        var a = test.Acquire(new { requestId = Guid.NewGuid(), mode = "timer", minutes = 25, display = true });
        var b = test.Acquire(new { requestId = Guid.NewGuid(), mode = "indefinite", lid = true });
        await Task.WhenAll(a, b);
        Assert.NotEqual(await a, await b);
        Assert.Equal(new TrayVisual(TrayMark.Unlimited, true, true), main.TrayVisual);
        Assert.Equal("", main.TrayTimer);
        Assert.True(test.Native.Held);
        Assert.False(main.EffectiveLid);
        Assert.False(main.EffectiveDisplay);
        var status = await test.Call("awake_status", new { });
        Assert.Equal(2, status.Data.GetProperty("activeJobs").GetInt32());
        Assert.False(status.Data.TryGetProperty("leaseId", out _));

        var outsider = await test.Call("awake_release", new { leaseId = await a }, Guid.NewGuid());
        Assert.True(outsider.IsError);
        Assert.Equal(2, test.Jobs.Jobs.Count);
        await test.Release(await b);
        Assert.Equal(new TrayVisual(TrayMark.Timed, Display: true), main.TrayVisual);
        Assert.Equal("25:00", main.TrayTimer);
        Assert.Equal(end, main.Session.EndsAt);
        Assert.Equal(0, test.Native.Releases);

        Assert.True(main.RunShortcut(extend: false));
        await Until(() => !main.IsBusy);
        Assert.False(main.HasSession);
        Assert.True(test.Native.Held);
        Assert.Equal(0, test.Native.Releases);
        await test.Release(await a);
        Assert.Equal(1, test.Native.Releases);
        Assert.False(main.HasAgentJobs);
        Assert.False(test.Native.Held);
    });

    [Fact]
    public Task RetriesAndClosedJobsNeverDuplicateOrResurrectAnAcquisition() => PanelTestSession.RunAsync(async () =>
    {
        using var test = new Fixture();
        var requestId = Guid.NewGuid();
        var args = new { requestId, mode = "timer", minutes = 20 };
        var first = test.Acquire(args);
        var second = test.Acquire(args);
        var leaseId = await first;
        Assert.Equal(leaseId, await second);
        Assert.Single(test.Jobs.Jobs);
        Assert.True((await test.Call("awake_acquire", args, Guid.NewGuid())).IsError);
        Assert.True((await test.Call("awake_acquire", new { requestId, mode = "indefinite" })).IsError);
        var extend = new { leaseId, requestId = Guid.NewGuid() };
        Assert.False((await test.Call("awake_extend", extend)).IsError);
        Assert.False((await test.Call("awake_extend", extend)).IsError);
        Assert.Equal(TimeSpan.FromMinutes(35), test.Jobs.Jobs[0].Session.Remaining);
        var after = await test.Call("awake_update", new { leaseId, display = true });
        Assert.True(after.Data.GetProperty("display").GetBoolean());
        Assert.Equal(TimeSpan.FromMinutes(35), test.Jobs.Jobs[0].Session.Remaining);
        await test.Release(leaseId);
        await test.Release(leaseId);
        var retry = await test.Call("awake_acquire", args);
        Assert.Equal("ended", retry.Data.GetProperty("state").GetString());
        Assert.Equal(1, test.Native.Releases);
        Assert.Empty(test.Jobs.Jobs);
    });

    [Fact]
    public Task ReplacingAModeKeepsTheLeaseAndDoesNotReleaseBetweenModes() => PanelTestSession.RunAsync(async () =>
    {
        using var test = new Fixture();
        var leaseId = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "indefinite", display = true });
        var requestId = Guid.NewGuid();
        var replacement = new { requestId, leaseId, mode = "timer", minutes = 20 };
        var changed = await test.Call("awake_update", replacement);
        Assert.False(changed.IsError);
        Assert.Equal(leaseId, changed.Data.GetProperty("leaseId").GetGuid());
        Assert.True(changed.Data.GetProperty("display").GetBoolean());
        test.Clock.Advance(3);
        var retry = await test.Call("awake_update", replacement);
        Assert.Equal(17 * 60, retry.Data.GetProperty("remainingSeconds").GetInt32());
        Assert.True((await test.Call("awake_update", new { leaseId, mode = "timer", minutes = 30 })).IsError);
        Assert.True((await test.Call("awake_update", new { leaseId, requestId, mode = "indefinite" })).IsError);
        var until = test.Clock.GetUtcNow().AddMinutes(1).ToString("O");
        var changedAgain = await test.Call("awake_update", new { leaseId, requestId = Guid.NewGuid(), mode = "until", until });
        Assert.False(changedAgain.IsError);
        Assert.Single(test.Jobs.Jobs);
        Assert.Equal(0, test.Native.Releases);
        test.Clock.Advance(2);
        await Until(() => test.Jobs.Jobs.Count == 0);
        Assert.Equal(1, test.Native.Releases);
    });

    [Fact]
    public Task MainsPauseAndAnAbsoluteDeadlineLeaveOtherJobsAlone() => PanelTestSession.RunAsync(async () =>
    {
        using var test = new Fixture();
        var timer = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "timer", minutes = 10, display = true });
        var end = test.Clock.GetUtcNow().AddMinutes(3);
        var absolute = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "until", until = end.ToString("O"), lid = true });
        test.Mains = false;
        var paused = await test.Call("awake_update", new { leaseId = timer, onlyOnMains = true });
        Assert.Equal("paused", paused.Data.GetProperty("state").GetString());
        Assert.True(test.Native.Held);
        Assert.Equal(new AwakeOptions(true, false), test.Native.Options);
        Assert.False((await test.Call("awake_status", new { leaseId = absolute })).Data.GetProperty("canExtend").GetBoolean());
        test.Clock.Advance(4);
        await Until(() => test.Jobs.Jobs.Count == 1);
        Assert.False(test.Native.Held);
        Assert.Equal(TrayMark.Paused, test.Main.TrayVisual.Mark);
        var resumed = await test.Call("awake_update", new { leaseId = timer, onlyOnMains = false });
        Assert.True(resumed.Data.GetProperty("active").GetBoolean());
        Assert.True(test.Native.Held);
        Assert.Equal(TimeSpan.FromMinutes(10), test.Jobs.Jobs[0].Session.Remaining);
        test.Clock.Advance(11);
        await Until(() => !test.Main.HasAgentJobs);
        Assert.False(test.Native.Held);
    });

    [Fact]
    public Task OnlyTheLastVisibleDeadlineUpdatesTheTrayAndAnExpiredPauseNeverRestarts() => PanelTestSession.RunAsync(async () =>
    {
        using var test = new Fixture();
        var first = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "timer", minutes = 20 });
        var last = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "timer", minutes = 40 });
        var updates = 0;
        test.Main.CountdownChanged += () => updates++;
        test.Clock.Advance(1);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, updates);
        Assert.Equal("39:00", test.Main.TrayTimer);

        test.Mains = false;
        var until = test.Clock.GetUtcNow().AddMinutes(1).ToString("O");
        var conditional = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "until", until, onlyOnMains = true });
        var pause = await test.Call("awake_status", new { leaseId = conditional });
        Assert.Equal("paused", pause.Data.GetProperty("state").GetString());
        var indefinite = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "indefinite" });
        test.Clock.Advance(2);
        await Until(() => test.Jobs.Jobs.Count == 3);
        test.Mains = true;
        test.Clock.Advance(1);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, updates);
        Assert.Equal(3, test.Jobs.Jobs.Count);
        Assert.Equal(0, test.Native.Releases);
        Assert.True(test.Native.Held);
        await test.Release(indefinite);
        await test.Release(last);
        await test.Release(first);
        Assert.Equal(1, test.Native.Releases);
    });

    [Fact]
    public Task ProfileIsASnapshotAndLosingAProcessCannotEndOtherJobs() => PanelTestSession.RunAsync(async () =>
    {
        using var test = new Fixture();
        var profile = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "profile", profile = "Work" });
        test.Settings.Profiles = [];
        Assert.True(test.Native.Options.PreventDisplaySleep);
        Assert.False(test.Main.PreventDisplaySleep);
        Assert.Equal(0, test.Main.SelectedDurationMinutes);
        var registry = new AgentSessions(test.Power, test.Main.Session, () => [], test.Clock, UiDispatch.Post,
            () => true, _ => test.Start);
        var request = new AgentCall(Guid.NewGuid(), "awake_acquire",
            JsonSerializer.SerializeToElement(new { requestId = Guid.NewGuid(), mode = "process", pid = 123 }));
        var process = await registry.HandleAsync(request, default);
        Assert.True(process.Data.GetProperty("active").GetBoolean());
        test.Start++;
        test.Clock.Advance(1);
        await Until(() => registry.Jobs.Count == 0);
        Assert.True(test.Native.Held);
        Assert.Equal(0, test.Native.Releases);
        Assert.True(test.Native.Options.PreventDisplaySleep);
        await test.Release(profile);
        Assert.False(test.Native.Held);
    });

    [Fact]
    public Task FailedAcquisitionIsVisibleAndDoesNotMutateAnExistingRequest() => PanelTestSession.RunAsync(async () =>
    {
        using var test = new Fixture();
        var existing = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "indefinite" });
        test.Native.BeforeApply = token =>
        {
            if (token.CanBeCanceled)
            {
                throw new InvalidOperationException();
            }
        };
        var failure = await test.Call("awake_acquire", new { requestId = Guid.NewGuid(), mode = "indefinite", display = true });
        Assert.True(failure.IsError);
        Assert.Equal("apply_failed", failure.Data.GetProperty("code").GetString());
        Assert.Equal(string.Format(Localization.T("agents.failed"), 2), test.Main.ErrorText);
        Assert.Single(test.Jobs.Jobs);
        Assert.True(test.Native.Held);
        Assert.Equal(0, test.Native.Releases);
        await test.Release(existing);
    });

    [Fact]
    public Task UnreleasedDisplayReportsTheRetainedFlagAndRetryPreservesManualProtection() => PanelTestSession.RunAsync(async () =>
    {
        using var test = new Fixture();
        await test.Main.Session.StartAsync(default, null);
        var leaseId = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "indefinite", display = true });
        test.Native.RefuseDisplayRemoval = true;
        var recovery = await test.Call("awake_release", new { leaseId });
        Assert.True(recovery.IsError);
        Assert.True(recovery.Data.GetProperty("display").GetBoolean());
        Assert.Equal("recovery", recovery.Data.GetProperty("state").GetString());
        var view = new AgentJobsPanel(test.Main, _ => { });
        view.ShowForExit();
        Assert.Contains(Localization.T("detail.display"), view.State.Text);
        Assert.True(view.Revoke.IsEnabled);
        test.Native.RefuseDisplayRemoval = false;
        await test.Release(leaseId);
        Assert.Equal(0, test.Native.Releases);
        Assert.Equal(default, test.Native.Options);
        Assert.True(test.Native.Held);
        await test.Main.Session.StopAsync();
    });

    [Fact]
    public Task PartialProtectionAndRetryableRestorationRemainVisibleToTheirOwner() => PanelTestSession.RunAsync(async () =>
    {
        using var test = new Fixture();
        test.Native.DenyLid = true;
        var leaseId = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "indefinite", lid = true });
        var partial = await test.Call("awake_status", new { leaseId });
        Assert.Equal("partial", partial.Data.GetProperty("state").GetString());
        Assert.False(partial.Data.GetProperty("lid").GetBoolean());
        Assert.True(test.Main.TrayVisual.Partial);
        test.Native.FailRelease = true;
        var recovery = await test.Call("awake_release", new { leaseId });
        Assert.True(recovery.IsError);
        Assert.Equal("recovery", recovery.Data.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, recovery.Data.GetProperty("display").ValueKind);
        Assert.True(test.Main.HasAgentJobs);
        Assert.Equal(TrayMark.Recovery, test.Main.TrayVisual.Mark);
        test.Native.FailRelease = false;
        await test.Release(leaseId);
        Assert.False(test.Main.HasAgentJobs);
    });

    [Fact]
    public Task UntrustedFieldsAndPastDatesCannotStartAJobOrChangePreferences() => PanelTestSession.RunAsync(async () =>
    {
        using var test = new Fixture();
        var requestId = Guid.NewGuid();
        object[] invalid =
        [
            new { mode = "indefinite" },
            new { requestId, mode = "timer", minutes = 0 },
            new { requestId, mode = "timer", minutes = 1441 },
            new { requestId, mode = "profile", profile = "Work", lid = true },
            new { requestId, mode = "until", until = "2030-01-30T06:00:00" },
            new { requestId, mode = "until", until = "2020-01-30T06:00:00Z" },
            new { requestId, mode = "indefinite", label = "a\nb" },
            new { requestId, mode = "process", pid = 0 },
            new { requestId, mode = "timer", minutes = 30, pid = 1 },
            new { requestId, mode = "indefinite", stopAll = true },
            new { requestId, mode = "indefinite", display = 1 }
        ];
        foreach (var args in invalid)
        {
            Assert.True((await test.Call("awake_acquire", args)).IsError);
        }
        Assert.True((await test.Call("awake_release", new { })).IsError);
        Assert.False(test.Main.HasAgentJobs);
        Assert.False(test.Native.Held);
        Assert.False(test.Main.EnableMcp);
        Assert.False(test.Settings.PreventDisplaySleep);
    });

    [Fact]
    public Task LocalRevocationStaysAvailableAfterDisablingMcpAndDoesNotCascade() => PanelTestSession.RunAsync(async () =>
    {
        using var test = new Fixture();
        var main = test.Main;
        main.EnableMcp = true;
        await test.Acquire(new { requestId = Guid.NewGuid(), mode = "indefinite", label = "Build" });
        await test.Acquire(new { requestId = Guid.NewGuid(), mode = "timer", minutes = 10, label = "Export" });
        main.EnableMcp = false;
        await main.SettingsWritten;
        Assert.False(AppSettings.Load(test.Path).EnableMcp);
        var panel = new SessionPanel(main, () => { }, () => { });
        try
        {
            panel.Show();
            panel.ShowAgentJobsForExit();
            Dispatcher.UIThread.RunJobs();
            var view = Assert.IsType<AgentJobsPanel>(panel.AgentHost.Content);
            Assert.True(view.QuitHint.IsVisible);
            Assert.Contains("Build", view.JobName.Text);
            view.Next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Contains("Export", view.JobName.Text);
            view.Revoke.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Until(() => test.Jobs.Jobs.Count == 1);
            Assert.True(test.Native.Held);
            Assert.Equal("Build", test.Jobs.Jobs[0].Request.Label);
            Assert.False(view.Details.IsVisible);
            panel.ShowAgentJobsForExit();
            view.Revoke.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Until(() => !main.HasAgentJobs);
            Assert.False(panel.AgentHost.IsVisible);
        }
        finally
        {
            panel.Close();
        }
    });

    private static async Task Until(Func<bool> done)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(4));
        while (!done())
        {
            await Task.Delay(5, limit.Token);
        }
    }

    internal sealed class Fixture : IDisposable
    {
        private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("amp-jobs-");
        internal readonly Guid Client = Guid.NewGuid();
        internal readonly SharedPowerRequests Power;
        internal readonly AppSettings Settings;
        internal readonly MainViewModel Main;
        internal readonly NativeFake Native = new();
        internal readonly ManualClock Clock = new();
        internal AgentSessions Jobs => Main.Agents!;
        internal bool? Mains = true;
        internal long Start = 123;
        internal string Path => System.IO.Path.Combine(_dir.FullName, "settings.json");

        internal Fixture()
        {
            Settings = new AppSettings(Path) { Language = "ru", Profiles = [new("Work", 45, true, false, false)] };
            Power = new SharedPowerRequests(Native);
            Main = new MainViewModel(Power.CreateClient(), Settings, Clock, UiDispatch.Post) { ReadPower = () => Mains };
            Main.AttachAgents(Power, UiDispatch.Post);
        }

        internal Task<McpReply> Call(string tool, object args, Guid? client = null) =>
            Jobs.HandleAsync(new AgentCall(client ?? Client, tool, JsonSerializer.SerializeToElement(args)), default);

        internal async Task<Guid> Acquire(object args)
        {
            var result = await Call("awake_acquire", args);
            Assert.False(result.IsError);
            return result.Data.GetProperty("leaseId").GetGuid();
        }

        internal async Task Release(Guid leaseId)
        {
            var result = await Call("awake_release", new { leaseId });
            Assert.False(result.IsError);
            Assert.Equal("ended", result.Data.GetProperty("state").GetString());
        }

        public void Dispose()
        {
            Main.Dispose();
            Power.Dispose();
            _dir.Delete(true);
        }
    }

    internal sealed class NativeFake : IKeepAwakeProvider
    {
        public bool SupportsClosedLid => true;
        internal bool Held;
        internal bool DenyLid;
        internal bool FailRelease;
        internal bool RefuseDisplayRemoval;
        internal Action<CancellationToken>? BeforeApply;
        internal int Releases;
        internal AwakeOptions Options;
        public AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken token)
        {
            BeforeApply?.Invoke(token);
            token.ThrowIfCancellationRequested();
            Options = RefuseDisplayRemoval ? options with { PreventDisplaySleep = true } : options;
            Held = true;
            return new(Options.AllowClosedLid && !DenyLid, Options.PreventDisplaySleep);
        }

        public void Release()
        {
            if (FailRelease)
            {
                throw new InvalidOperationException();
            }
            Held = false;
            Releases++;
        }

        public void Dispose() => Held = false;
    }

    internal sealed class ManualClock : TimeProvider
    {
        private readonly List<Tick> _timers = [];
        private DateTimeOffset _now = DateTimeOffset.Parse("2026-01-02T03:04:05Z");
        public override DateTimeOffset GetUtcNow() => _now;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var tick = new Tick(() => callback(state));
            _timers.Add(tick);
            return tick;
        }

        public void Advance(int minutes)
        {
            _now = _now.AddMinutes(minutes);
            foreach (var tick in _timers.ToArray())
            {
                tick.Run();
            }
        }

        private sealed class Tick(Action run) : ITimer
        {
            private bool _disposed;
            public void Run()
            {
                if (!_disposed)
                {
                    run();
                }
            }
            public bool Change(TimeSpan dueTime, TimeSpan period) => !_disposed;
            public void Dispose() => _disposed = true;
            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }
}
