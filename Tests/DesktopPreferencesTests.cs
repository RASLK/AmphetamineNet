using System.Text.Json;
using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using static AmphetamineNet.Native.IoKitNative;
using static AmphetamineNet.Tests.MacKeepAwakeServiceTests;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class DesktopPreferencesTests
{
    [Fact]
    public void ProcessGuardRejectsASecondInstanceUntilTheLastHandleCloses()
    {
        var name = $"test.amphetaminenet.{Guid.NewGuid():N}";
        using (var first = Program.TryEnter(name))
        {
            Assert.NotNull(first);
            Assert.Null(Program.TryEnter(name));
        }
        using var next = Program.TryEnter(name);
        Assert.NotNull(next);
    }

    [Fact]
    public Task SettingsSurviveReopenAndUseTheExistingSessionCommands() =>
        WithPanel(false, async (panel, main, state, path, _) =>
        {
            Assert.Equal("menu", main.QuickAction);
            Assert.False(main.GlobalShortcutsEnabled);
            Assert.False(main.StartWithSession);
            Assert.False(state.LoginEnabled);
            Click(panel, "PreferencesButton");
            var page = GetPage(panel);
            await WaitFor(() => !state.Busy);
            Assert.True(page.SettingsBody.IsEffectivelyVisible);
            Assert.False(panel.PanelBody.IsVisible);
            page.LoginSwitch.IsChecked = true;
            await WaitFor(() => !state.Busy);
            Assert.True(state.LoginEnabled);
            page.LoginSwitch.IsChecked = false;
            await WaitFor(() => !state.Busy);
            Assert.False(state.LoginEnabled);
            page.StartSwitch.IsChecked = true;
            Click(page, "ControlsTab");
            Click(page, "Extend");
            Assert.Equal("extend", main.QuickAction);
            Assert.False(main.RunShortcut(true));
            Assert.True(main.RunShortcut(false));
            await WaitFor(() => main.IsSessionActive && !main.IsBusy);
            Assert.True(main.RunShortcut(true));
            await WaitFor(() => !main.IsBusy);
            Assert.True(main.RemainingText.StartsWith("29") || main.RemainingText.StartsWith("30"));
            Click(page, "StatusTab");
            await ExpectPower(page, "prefs.saver");
            Assert.Contains(main.StatusText, page.Session.Text);
            Assert.False(state.Checked);
            panel.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            panel.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Assert.True(panel.PanelBody.IsVisible);
            Click(panel, "PreferencesButton");
            Assert.True(page.SettingsBody.IsVisible);
            panel.DismissFlyout();
            Assert.False(panel.PreferencesHost.IsVisible);
            Assert.True(main.RunShortcut(false));
            await WaitFor(() => !main.HasSession);
            Assert.True(await main.CloseAsync());
            var saved = AppSettings.Load(path);
            Assert.True(saved.StartWithSession);
            Assert.Equal("extend", saved.QuickAction);
        });

    [Fact]
    public Task SwitchingTabsDuringLoginReadLoadsStatusAndKeepsBothPanelsInSync() =>
        WithPanel(false, async (panel, main, state, _, _) =>
        {
            panel.OpenPreferences();
            var page = GetPage(panel);
            Click(page, "StatusTab");
            await WaitFor(() => page.Power.Text == Localization.T("prefs.saver"));
            Click(page, "SettingsTab");
            main.StartWithSession = true;
            main.QuickAction = "toggle";
            Assert.True(page.StartSwitch.IsChecked);
            Assert.Contains("current", page.Toggle.Classes);
            await main.StartProfileAsync(new SessionProfile("Render", 90, false, false, false));
            var deadline = main.Session.EndsAt;
            await main.StartConfiguredSessionAsync();
            Assert.Equal(deadline, main.Session.EndsAt);
            Assert.Equal("Render", main.ProfileName);
        });

    [Fact]
    public Task OpenStatusTracksIdlePowerChangesWithMotionOff()
    {
        int source = 1;
        int reads = 0;
        return WithPanel(false, async (panel, main, _, _, _) =>
        {
            panel.OpenPreferences();
            var page = GetPage(panel);
            Click(page, "StatusTab");
            await ExpectPower(page, "prefs.mains");
            Assert.False(main.HasSession || main.HasAgentJobs);

            main.SetReducedMotion(true);
            Volatile.Write(ref source, 0);
            await ExpectPowerText(page, "Питание от батареи");
            Assert.True(page.Power.IsEffectivelyVisible);
            Volatile.Write(ref source, 2);
            await ExpectPower(page, "prefs.unknown");

            Click(page, "SettingsTab");
            var lastRead = Volatile.Read(ref reads);
            await Task.Delay(TimeSpan.FromSeconds(1.2));
            Assert.Equal(lastRead, Volatile.Read(ref reads));
        }, readPower: () =>
        {
            Interlocked.Increment(ref reads);
            return Volatile.Read(ref source) switch { 1 => true, 0 => false, _ => null };
        });
    }

    [Fact]
    public Task OpenStatusFollowsTheAgentPowerCheckWithoutAnotherProbe()
    {
        int source = 1;
        int reads = 0;
        var clock = new AgentSessionsTests.ManualClock();
        return WithPanel(false, async (panel, main, _, _, _) =>
        {
            var agent = await StartAgentAsync(main);
            Assert.True(agent.Session.IsActive);
            Assert.False(main.HasSession);
            var startingReads = Volatile.Read(ref reads);
            panel.OpenPreferences();
            var page = GetPage(panel);
            Click(page, "StatusTab");
            await ExpectPower(page, "prefs.mains");

            Volatile.Write(ref source, 0);
            clock.Advance(1);
            await WaitFor(() => agent.Session.Paused);
            await ExpectPower(page, "prefs.saver");
            Assert.Contains(main.AgentSummary, page.Session.Text);
            Assert.Equal(startingReads + 1, Volatile.Read(ref reads));

            Volatile.Write(ref source, 2);
            clock.Advance(1);
            await WaitFor(() => agent.Session.AwaitingPowerStatus);
            await ExpectPower(page, "prefs.unknown");
            Assert.Equal(startingReads + 2, Volatile.Read(ref reads));

            Volatile.Write(ref source, 1);
            await main.Agents!.RevokeAsync(agent);
            Assert.False(main.HasAgentJobs);
            await ExpectPower(page, "prefs.mains");
        }, readPower: () =>
        {
            Interlocked.Increment(ref reads);
            return Volatile.Read(ref source) switch { 1 => true, 0 => false, _ => null };
        }, clock: clock);
    }

    [Fact]
    public Task PendingIdleReadCannotOverwriteANewerAgentPowerSample()
    {
        int reads = 0;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var unblock = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        return WithPanel(false, async (panel, main, state, _, _) =>
        {
            panel.OpenPreferences();
            var page = GetPage(panel);
            Click(page, "StatusTab");
            await started.Task.WaitAsync(TimeSpan.FromSeconds(4));
            try
            {
                var agent = await StartAgentAsync(main);
                Assert.True(agent.Session.Paused);
                await ExpectPower(page, "prefs.saver");
            }
            finally
            {
                unblock.TrySetResult();
            }
            await state.Operation;
            await Task.Delay(100);
            Assert.Equal(Localization.T("prefs.saver"), page.Power.Text);
            Assert.Equal(2, Volatile.Read(ref reads));
        }, readPower: () =>
        {
            if (Interlocked.Increment(ref reads) == 1)
            {
                started.TrySetResult();
                unblock.Task.WaitAsync(TimeSpan.FromSeconds(8)).GetAwaiter().GetResult();
                return true;
            }
            return false;
        }, clock: new AgentSessionsTests.ManualClock());
    }

    [Fact]
    public Task ShortcutConflictSurvivesUnrelatedReadsAndRetryUpdatesTheActiveState()
    {
        var registration = new GlobalShortcutsTests.FakeRegistration { FailExtend = true };
        return WithPanel(false, async (panel, main, state, path, _) =>
        {
            main.GlobalShortcutsEnabled = true;
            await state.RestoreShortcutsAsync();
            Assert.False(state.ShortcutsActive);
            Assert.True(main.GlobalShortcutsEnabled);
            Assert.Equal("prefs.keysConflict", state.ShortcutError);

            await state.ReadLoginAsync();
            panel.OpenPreferences();
            var page = GetPage(panel);
            Click(page, "StatusTab");
            await ExpectPower(page, "prefs.saver");
            Assert.Equal("prefs.keysConflict", state.ShortcutError);
            Assert.EndsWith("E/У", state.ShortcutConflictBinding);
            Assert.Equal(GlobalShortcutsTests.FakeRegistration.ExtendConflict.Detail, state.ShortcutErrorDetail);

            registration.FailExtend = false;
            await state.SetShortcutsAsync(true);
            Assert.True(state.ShortcutsActive);
            await main.SettingsWritten;
            Assert.True(AppSettings.Load(path).GlobalShortcutsEnabled);
            Assert.Null(state.ShortcutError);
            Assert.Null(state.ShortcutErrorDetail);
            Assert.Null(state.ShortcutConflictBinding);

            await state.SetShortcutsAsync(false);
            Assert.False(state.ShortcutsActive);
            await main.SettingsWritten;
            Assert.False(AppSettings.Load(path).GlobalShortcutsEnabled);
        }, shortcutRegistration: registration.Connect);
    }

    [Fact]
    public Task ShortcutsOnlyExtendAnAdjustableTimerAndShowTheOutcome()
    {
        var registration = new GlobalShortcutsTests.FakeRegistration();
        int panelRequests = 0;
        return WithPanel(false, async (panel, main, state, _, _) =>
        {
            var successes = new List<(string Key, SessionPhase Phase)>();
            state.ShortcutSucceeded += key => successes.Add((key, main.Session.Phase));
            await state.SetShortcutsAsync(true);

            Activate(GlobalShortcut.Extend);
            Assert.False(main.HasSession);
            AssertFeedback("prefs.shortcutNoTimer");
            Assert.Equal(1, panelRequests);

            Activate(GlobalShortcut.Toggle);
            await WaitFor(() => successes.Count == 1);
            Assert.Equal(("prefs.shortcutStarted", SessionPhase.Active), Assert.Single(successes));
            var endsAt = main.Session.EndsAt;
            Assert.NotNull(endsAt);
            Activate(GlobalShortcut.Extend);
            Assert.Equal(endsAt.Value.AddMinutes(15), main.Session.EndsAt);
            AssertFeedback("prefs.shortcutExtended");
            Assert.Equal(("prefs.shortcutExtended", SessionPhase.Active), successes[1]);
            Assert.Equal(1, panelRequests);

            Activate(GlobalShortcut.Toggle);
            await WaitFor(() => successes.Count == 3);
            Assert.Equal(("prefs.shortcutStopped", SessionPhase.Ended), successes[2]);
            await main.StartWithDurationCommand.ExecuteAsync(0);
            Activate(GlobalShortcut.Extend);
            Assert.Null(main.Session.EndsAt);
            AssertFeedback("prefs.shortcutUnlimited");

            await main.StopSessionCommand.ExecuteAsync(null);
            var fixedDeadline = main.LocalNow.AddMinutes(30);
            await main.StartUntilAsync(fixedDeadline);
            Activate(GlobalShortcut.Extend);
            Assert.Equal(fixedDeadline, main.Session.EndsAt);
            AssertFeedback("prefs.shortcutFixedDeadline");

            await main.StopSessionCommand.ExecuteAsync(null);
            int processId = Environment.ProcessId;
            long started = Assert.IsType<long>(SessionSources.ReadProcessStart(processId));
            await main.StartProcessAsync(new ProcessChoice(processId, "Test process", started));
            Assert.True(main.IsProcessSession);
            Activate(GlobalShortcut.Extend);
            Assert.Null(main.Session.EndsAt);
            Assert.True(main.IsProcessSession);
            AssertFeedback("prefs.shortcutProcess");
            Assert.Equal(4, panelRequests);
            Assert.Equal(3, successes.Count);

            void Activate(GlobalShortcut shortcut)
            {
                registration.Activate(shortcut);
                Dispatcher.UIThread.RunJobs();
            }

            void AssertFeedback(string key)
            {
                Assert.Equal(key, state.ShortcutFeedback);
                Assert.True(panel.ShortcutFeedbackText.IsEffectivelyVisible);
                Assert.Equal(Localization.T(key), panel.ShortcutFeedbackText.Text);
            }
        }, shortcutRegistration: registration.Connect, showPanel: () => panelRequests++);
    }

    [Fact]
    public Task ShortcutReportsPausedStartThenStopsThePausedSession()
    {
        var registration = new GlobalShortcutsTests.FakeRegistration();
        int panelRequests = 0;
        return WithPanel(false, async (_, main, state, _, power) =>
        {
            var successes = new List<(string Key, SessionPhase Phase)>();
            state.ShortcutSucceeded += key => successes.Add((key, main.Session.Phase));
            main.OnlyOnMains = true;
            await state.SetShortcutsAsync(true);

            registration.Activate(GlobalShortcut.Toggle);
            await WaitFor(() => successes.Count == 1);
            Assert.Equal(("mode.paused", SessionPhase.Paused), Assert.Single(successes));
            Assert.Empty(power.Assertions);

            registration.Activate(GlobalShortcut.Toggle);
            await WaitFor(() => successes.Count == 2);
            Assert.Equal(("prefs.shortcutStopped", SessionPhase.Ended), successes[1]);
            Assert.Equal(0, panelRequests);
        }, shortcutRegistration: registration.Connect, showPanel: () => panelRequests++);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task FailedOrPartialShortcutStartShowsThePanelWithoutSuccess(bool partial)
    {
        var registration = new GlobalShortcutsTests.FakeRegistration();
        int panelRequests = 0;
        return WithPanel(false, async (panel, main, state, _, power) =>
        {
            var successes = new List<string>();
            state.ShortcutSucceeded += successes.Add;
            main.PreventDisplaySleep = partial;
            power.RejectAssertion = partial ? PreventUserIdleDisplaySleep : PreventSystemSleep;
            await state.SetShortcutsAsync(true);

            registration.Activate(GlobalShortcut.Toggle);
            await WaitFor(() => panelRequests == 1);
            Assert.Empty(successes);
            Assert.Equal(partial ? SessionPhase.Active : SessionPhase.Failed, main.Session.Phase);
            Assert.Equal(partial, main.IsPartial);
            Assert.False(string.IsNullOrEmpty(main.ErrorText));
            Assert.Equal(Localization.T("prefs.shortcutUnavailable"), panel.ShortcutFeedbackText.Text);
        }, shortcutRegistration: registration.Connect, showPanel: () => panelRequests++);
    }

    [Fact]
    public Task InterruptedCommandWithSleepAllowedOffersRecheckInsteadOfAnUnconfirmableRestore() =>
        WithPanel(true, async (panel, main, state, _, power) =>
        {
            var page = GetPage(panel);
            Assert.Equal(MacSleepRecoveryStatus.Interrupted, state.Recovery);
            Assert.Equal(Localization.T("panel.retry"), page.Restore.Content);
            Click(page, "Restore");
            await WaitFor(() => !state.Busy);
            Assert.Equal(MacSleepRecoveryStatus.Interrupted, state.Recovery);
            Click(page, "Leave");
            await WaitFor(() => main.CanStart);
            Assert.Empty(power.SleepWrites);
        }, interrupted: true);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task PendingMacRecoveryBlocksCommandsAndSurvivesDismissalUntilAnExplicitChoice(bool restore) =>
        WithPanel(true, async (panel, main, state, _, power) =>
        {
            Assert.True(main.StartupBlocked);
            Assert.False(main.RunShortcut(false));
            await main.StartConfiguredSessionAsync();
            Assert.Empty(power.Assertions);
            Assert.True(GetPage(panel).RecoveryBody.IsEffectivelyVisible);
            panel.DismissFlyout();
            Assert.Equal(new MacSleepState(true, true), power.SleepState);
            panel.AttachToTray(new PixelRect(450, 0, 22, 24), true);
            Assert.True(GetPage(panel).RecoveryBody.IsEffectivelyVisible);
            Click(GetPage(panel), restore ? "Restore" : "Leave");
            await WaitFor(() => !state.Busy && !panel.PreferencesHost.IsVisible);
            Assert.Equal(new MacSleepState(!restore, !restore), power.SleepState);
            Assert.False(main.StartupBlocked);
            Assert.True(main.CanStart);
            Assert.Empty(power.Assertions);
        });

    private static PreferencesPage GetPage(SessionPanel panel) =>
        Assert.IsType<PreferencesPage>(panel.PreferencesHost.Content);

    private static void Click(Control root, string name)
    {
        Dispatcher.UIThread.RunJobs();
        var button = root.FindControl<Button>(name)!;
        Assert.True(button.IsEffectivelyVisible && button.IsEffectivelyEnabled, name);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static async Task WaitFor(Func<bool> ready)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(6));
        while (!ready())
        {
            await Task.Delay(10, timeout.Token);
        }
        Dispatcher.UIThread.RunJobs();
    }

    private static Task ExpectPower(PreferencesPage page, string key) =>
        ExpectPowerText(page, Localization.T(key));

    private static async Task ExpectPowerText(PreferencesPage page, string expected)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(4));
        while (page.Power.Text != expected && !limit.IsCancellationRequested)
        {
            await Task.Delay(20);
        }
        Assert.Equal(expected, page.Power.Text);
    }

    private static async Task<AgentSessions.Job> StartAgentAsync(MainViewModel main)
    {
        var call = new AgentCall(Guid.NewGuid(), "awake_acquire",
            JsonSerializer.SerializeToElement(new { requestId = Guid.NewGuid(), mode = "indefinite", onlyOnMains = true }));
        var reply = await main.Agents!.HandleAsync(call, default);
        Assert.False(reply.IsError);
        return Assert.Single(main.Agents.Jobs);
    }

    private static Task WithPanel(bool pending, Func<SessionPanel, MainViewModel, DesktopPreferences, string, FakePower, Task> test,
        bool interrupted = false, Func<Action<GlobalShortcut>, IGlobalShortcutRegistration?>? shortcutRegistration = null,
        Action? showPanel = null, Func<bool?>? readPower = null, TimeProvider? clock = null) =>
        PanelTestSession.RunAsync(async () =>
        {
            var dir = Directory.CreateTempSubdirectory("prefs-");
            var path = Path.Combine(dir.FullName, "session.json");
            var power = new FakePower { SleepState = new(pending && !interrupted, pending && !interrupted) };
            var journal = new MemoryJournal();
            if (pending)
            {
                journal.Save(interrupted ? MacSleepRecoveryEntry.Prepared : MacSleepRecoveryEntry.Settled);
            }
            var provider = new MacKeepAwakeService(power, TimeProvider.System, journal);
            using var shared = clock is null ? null : new SharedPowerRequests(provider);
            using var main = new MainViewModel(shared?.CreateClient() ?? provider, new AppSettings(path)
            {
                Language = "ru", Theme = "newyear", StartWithSession = pending, DurationMinutes = 15,
            }, clock) { ReadPower = readPower ?? (() => false) };
            if (shared is not null)
            {
                main.AttachAgents(shared, UiDispatch.Post);
            }
            main.BlockStartup(true);
            var login = LoginStartup.ForLinux(dir.FullName, null, Path.Combine(dir.FullName, "AmphetamineNet"));
            await using var state = new DesktopPreferences(main, provider, true, showPanel ?? (() => { }), login, shortcutRegistration);
            await state.InitializeAsync();
            var panel = new SessionPanel(main, () => { }, () => { }) { ReuseFlyout = true, Preferences = state };
            try
            {
                panel.PrepareFlyout();
                panel.AttachToTray(new PixelRect(450, 0, 22, 24), true);
                await test(panel, main, state, path, power);
            }
            finally
            {
                panel.Close();
                if (main.Agents is { } agents)
                {
                    foreach (var job in agents.Jobs.ToArray())
                    {
                        await agents.RevokeAsync(job).WaitAsync(TimeSpan.FromSeconds(8));
                    }
                }
                await main.CloseAsync().WaitAsync(TimeSpan.FromSeconds(8));
                dir.Delete(true);
            }
        });
}
