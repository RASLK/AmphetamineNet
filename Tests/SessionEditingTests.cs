using System.Globalization;
using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class SessionEditingTests
{
    [Fact]
    public Task ChangedTimingKeepsNativeProtectionAndRestoreKeepsTheOriginalInstant() => PanelTestSession.RunAsync(async () =>
    {
        var clock = new AgentSessionsTests.ManualClock();
        using var provider = new FakeProvider();
        using var session = new AwakeSession(provider, clock, UiDispatch.Post);
        await session.StartAsync(new AwakeOptions(true, true), TimeSpan.FromMinutes(30));
        var original = session.CaptureTiming();
        var revision = session.TimingRevision;
        clock.Advance(3);

        var deadline = clock.GetUtcNow().AddMinutes(45).AddTicks(1234);
        Assert.True(session.TryEditTiming(revision, null, deadline));
        Assert.Equal(deadline, session.Deadline);
        Assert.Equal(deadline, session.EndsAt);
        Assert.False(session.CanExtend);
        Assert.False(session.TryRestoreTiming(revision, original));
        clock.Advance(5);
        Assert.True(session.TryRestoreTiming(session.TimingRevision, original));
        Assert.Null(session.Deadline);
        Assert.Equal(original.DurationEnd, session.EndsAt);
        Assert.Equal(TimeSpan.FromMinutes(22), session.Remaining);
        Assert.True(session.CanExtend);
        Assert.True(session.Applied.ClosedLid);
        Assert.True(session.Applied.DisplayAwake);
        Assert.Equal(1, provider.Applies);
        Assert.Equal(0, provider.Releases);

        clock.Advance(22);
        await WaitFor(() => session.Phase == SessionPhase.Ended);
        Assert.Equal(1, provider.Releases);
    });

    [Fact]
    public Task OldDraftCannotOverwriteAnExtensionOrStartAReplacement() => PanelTestSession.RunAsync(async () =>
    {
        var clock = new AgentSessionsTests.ManualClock();
        using var provider = new FakeProvider();
        using var session = new AwakeSession(provider, clock, UiDispatch.Post);
        await session.StartAsync(default, TimeSpan.FromMinutes(10));
        var firstDraft = session.TimingRevision;
        session.Extend();
        var deadline = clock.GetUtcNow().AddMinutes(50);
        Assert.False(session.TryEditTiming(firstDraft, null, deadline));
        Assert.Equal(TimeSpan.FromMinutes(25), session.Remaining);

        var secondDraft = session.TimingRevision;
        await session.StopAsync();
        Assert.False(session.TryEditTiming(secondDraft, null, deadline));
        await session.StartAsync(default, null);
        Assert.False(session.TryEditTiming(secondDraft, null, deadline));
        Assert.Null(session.EndsAt);
        Assert.Equal(2, provider.Applies);
    });

    [Fact]
    public Task DeadlineEditorOpensOnTheExactInstantAndCanChangeTimingInBothDirections() => WithPanel(async
        (main, panel, provider, clock, _) =>
        {
            var original = clock.GetUtcNow().AddDays(1).AddTicks(1234);
            await main.StartUntilAsync(original);
            Click(panel, "RestartTimer");
            var input = Find<TextBox>(panel, "TimeInput");
            Assert.True(input.IsEffectivelyVisible);
            Assert.Equal(MainViewModel.FormatDeadlineInput(main.LocalSessionEnd!.Value), input.Text);
            Assert.EndsWith(".0001234", input.Text);
            Assert.False(Find<Button>(panel, "ProcessMode").IsEffectivelyVisible);
            Assert.False(Find<Button>(panel, "ProfilesMode").IsEffectivelyVisible);
            Click(panel, "StartTime");
            Assert.Equal(original, main.Session.EndsAt);
            Assert.False(input.IsEffectivelyVisible);

            Click(panel, "RestartTimer");
            input.Text = MainViewModel.FormatDeadlineInput(main.LocalSessionEnd!.Value.AddMinutes(17));
            Click(panel, "StartTime");
            var changed = original.AddMinutes(17);
            Assert.Equal(changed, main.Session.Deadline);
            Assert.False(main.CanExtend);
            Click(panel, "RestartTimer");
            Click(panel, "DurationMode");
            Click(panel, "Start15");
            Assert.Null(main.Session.Deadline);
            Assert.Equal(TimeSpan.FromMinutes(15), main.Session.Remaining);
            Assert.True(main.CanExtend);
            var relativeEnd = main.Session.EndsAt;
            Click(panel, "RestartTimer");
            Click(panel, "DeadlineMode");
            Assert.Equal(main.LocalSessionEnd!.Value.ToString("HH:mm", CultureInfo.InvariantCulture), input.Text);
            Click(panel, "StartTime");
            Assert.Equal(relativeEnd, main.Session.Deadline);
            Assert.Equal(1, provider.Applies);
            Assert.Equal(0, provider.Releases);
        });

    [Fact]
    public Task LateSaveCannotStartAfterTheEditedSessionStops() => WithPanel(async
        (main, panel, provider, clock, _) =>
        {
            await main.StartUntilAsync(clock.GetUtcNow().AddMinutes(30));
            Click(panel, "RestartTimer");
            var input = Find<TextBox>(panel, "TimeInput");
            var submit = Find<Button>(panel, "StartTime");
            input.Text = main.LocalNow.AddHours(1).ToString("HH:mm", CultureInfo.InvariantCulture);
            await main.StopSessionCommand.ExecuteAsync(null);
            Assert.False(input.IsEffectivelyVisible);
            submit.RaiseEvent(new(Button.ClickEvent));
            Assert.True(main.CanStart);
            Assert.Equal(1, provider.Applies);
            Assert.Equal(1, provider.Releases);
        });

    [Fact]
    public Task PowerSettingPausesTheCurrentTimerAndCanResumeItOnBattery() => WithPanel(async
        (main, panel, provider, clock, setMains) =>
        {
            await main.StartWithDurationCommand.ExecuteAsync(30);
            clock.Advance(5);
            var power = Find<ToggleSwitch>(panel, "PowerSwitch");
            Assert.True(power.IsEffectivelyVisible && power.IsEnabled);
            power.IsChecked = true;
            await WaitFor(() => !main.IsBusy);
            Assert.True(main.OnlyOnMains);
            Assert.Equal(1, provider.Applies);

            setMains(null);
            clock.Advance(5);
            await WaitFor(() => main.IsPaused);
            Assert.True(main.Session.AwaitingPowerStatus);
            Assert.Null(main.Session.EndsAt);
            Assert.Equal(TimeSpan.FromMinutes(20), main.Session.Remaining);
            Assert.Equal(1, provider.Releases);
            Assert.True(power.IsEffectivelyVisible && power.IsEnabled);
            clock.Advance(60);
            power.IsChecked = false;
            await WaitFor(() => main.IsSessionActive);
            Assert.Equal(TimeSpan.FromMinutes(20), main.Session.Remaining);
            Assert.Equal(2, provider.Applies);

            power.IsChecked = true;
            await WaitFor(() => main.IsPaused);
            await main.StopSessionCommand.ExecuteAsync(null);
            Assert.False(main.OnlyOnMains);
        });

    [Fact]
    public Task DeadlineStillExpiresWhenTheNewPowerConditionHasPausedIt() => WithPanel(async
        (main, panel, provider, clock, setMains) =>
        {
            await main.StartUntilAsync(clock.GetUtcNow().AddMinutes(15));
            setMains(false);
            Find<ToggleSwitch>(panel, "PowerSwitch").IsChecked = true;
            await WaitFor(() => main.IsPaused);
            Assert.Equal(TimeSpan.FromMinutes(15), main.Session.Remaining);
            clock.Advance(15);
            await WaitFor(() => main.CanStart);
            Assert.Equal(1, provider.Applies);
            Assert.Equal(1, provider.Releases);
        });

    [Fact]
    public async Task EscapeClosesFlyoutWhilePowerIsBeingCheckedAndKeepsTheTimer()
    {
        using var finishRead = new ManualResetEventSlim();
        await WithPanel(async (main, panel, provider, _, _) =>
        {
            await main.StartWithDurationCommand.ExecuteAsync(30);
            var end = main.Session.EndsAt;
            try
            {
                Find<ToggleSwitch>(panel, "PowerSwitch").IsChecked = true;
                Assert.True(main.Session.EditingPower);
                Assert.False(main.CanCancel);
                panel.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                Assert.False(panel.IsVisible);
            }
            finally
            {
                finishRead.Set();
                await WaitFor(() => !main.IsBusy);
            }

            Assert.False(main.Session.EditingPower);
            Assert.True(main.IsSessionActive);
            Assert.Equal(end, main.Session.EndsAt);
            Assert.Equal(1, provider.Applies);
            Assert.Equal(0, provider.Releases);
        }, readPower: () => finishRead.Wait(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public Task PanelStopsWhileCheckingPowerAndKeepsAgentProtection() => PanelTestSession.RunAsync(async () =>
    {
        using var test = new AgentSessionsTests.Fixture();
        using var finishRead = new ManualResetEventSlim();
        var readFinished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var main = test.Main;
        var panel = new SessionPanel(main, () => { }, () => { });
        try
        {
            panel.AttachToTray(new PixelRect(450, 0, 78, 24), true);
            var lease = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "timer", minutes = 45 });
            var job = Assert.Single(test.Jobs.Jobs);
            var agentEnd = job.Session.EndsAt;
            await main.StartWithDurationCommand.ExecuteAsync(30);
            var edit = main.Session.EditPowerConditionAsync(() =>
            {
                var result = finishRead.Wait(TimeSpan.FromSeconds(5));
                readFinished.SetResult();
                return result;
            });
            Assert.Equal(SessionPhase.Updating, main.Session.Phase);
            Assert.True(main.CanStop);
            Assert.False(main.CanCancel);
            Assert.NotEmpty(main.AgentProtectionAfterManualStop);

            Click(panel, "StopSession");
            await main.StopSessionCommand.ExecutionTask!.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(SessionPhase.Ended, main.Session.Phase);
            finishRead.Set();
            await readFinished.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await edit.WaitAsync(TimeSpan.FromSeconds(5));
            Dispatcher.UIThread.RunJobs();

            Assert.True(main.CanStart);
            Assert.False(main.CanStop || main.CanCancel);
            Assert.Same(job, Assert.Single(test.Jobs.Jobs));
            Assert.Equal(agentEnd, job.Session.EndsAt);
            Assert.True(job.Session.IsActive && test.Native.Held);
            Assert.Equal(0, test.Native.Releases);
            await test.Release(lease);
            Assert.Equal(1, test.Native.Releases);
        }
        finally
        {
            finishRead.Set();
            panel.Close();
            await main.CloseAsync();
        }
    });

    [Theory]
    [InlineData("tray")]
    [InlineData("quick")]
    [InlineData("shortcut")]
    public Task ToggleStopsPendingBatteryResumeAndReleasesLateSuccessOnce(string entryPoint) => WithPanel(async
        (main, _, provider, _, setMains) =>
        {
            using var finishApply = new ManualResetEventSlim();
            var applying = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
            var registration = new GlobalShortcutsTests.FakeRegistration();
            var shortcutOutcome = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            int panelRequests = 0;
            await using var preferences = new DesktopPreferences(main, null, false, () => panelRequests++,
                shortcutRegistration: registration.Connect);
            preferences.ShortcutSucceeded += key => shortcutOutcome.TrySetResult(key);
            if (entryPoint == "shortcut")
            {
                await preferences.SetShortcutsAsync(true);
            }

            var icon = new TrayIcon();
            using var tray = new TrayMenu(icon, main, () => { }, () => { }, () => { });
            var toggle = Assert.Single(icon.Menu!.Items.OfType<NativeMenuItem>(),
                item => item.Command == main.ToggleSessionCommand);
            setMains(false);
            main.OnlyOnMains = true;
            await main.StartWithDurationCommand.ExecuteAsync(30);
            Assert.True(main.IsPaused);
            Assert.Equal(0, provider.Applies);
            provider.BeforeApply = token =>
            {
                applying.SetResult(token);
                // Simulate a provider that completes its native call even after cancellation.
                finishApply.Wait(TimeSpan.FromSeconds(5));
            };

            try
            {
                main.OnlyOnMains = false;
                var token = await applying.Task.WaitAsync(TimeSpan.FromSeconds(5));
                Assert.Equal(SessionPhase.Starting, main.Session.Phase);
                Assert.False(main.HasSession || main.CanCancel);
                Assert.True(main.CanStop);
                Assert.True(toggle.IsVisible && toggle.IsEnabled);
                Assert.Equal(Localization.T("menu.stop"), toggle.Header);

                switch (entryPoint)
                {
                    case "tray":
                        toggle.Command!.Execute(toggle.CommandParameter);
                        break;
                    case "quick":
                        main.QuickAction = "toggle";
                        preferences.RunQuickAction();
                        break;
                    case "shortcut":
                        registration.Activate(GlobalShortcut.Toggle);
                        Dispatcher.UIThread.RunJobs();
                        break;
                }

                Assert.True(token.IsCancellationRequested);
                Assert.False(main.CanStop || main.CanStart);
                Assert.False(toggle.IsVisible);
                Assert.Equal(0, provider.Releases);
                var stop = Assert.IsAssignableFrom<Task>(main.ToggleSessionCommand.ExecutionTask);
                Assert.False(stop.IsCompleted);
                finishApply.Set();
                await stop.WaitAsync(TimeSpan.FromSeconds(5));
                if (entryPoint == "shortcut")
                {
                    Assert.Equal("prefs.shortcutStopped", await shortcutOutcome.Task.WaitAsync(TimeSpan.FromSeconds(5)));
                }
            }
            finally
            {
                finishApply.Set();
            }

            Assert.Equal(0, panelRequests);
            Assert.Equal(SessionPhase.Ended, main.Session.Phase);
            Assert.True(main.CanStart);
            Assert.True(main.OnlyOnMains);
            Assert.Equal(1, provider.Applies);
            Assert.Equal(1, provider.Releases);
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task TrayDurationsCannotReplaceAnActiveProfileOrProcess(bool profile) => WithPanel(async
        (main, _, provider, _, _) =>
        {
            var icon = new TrayIcon();
            using var tray = new TrayMenu(icon, main, () => { }, () => { }, () => { });
            var timer = Assert.Single(icon.Menu!.Items.OfType<NativeMenuItem>(), item =>
                item.Menu?.Items.OfType<NativeMenuItem>().Any(child => child.Command == main.StartWithDurationCommand) == true);
            Assert.True(timer.IsEnabled);
            if (profile)
            {
                await main.StartProfileAsync(new SessionProfile("Render", 90, false, false, false));
                Assert.Equal("Render", main.ProfileName);
            }
            else
            {
                var pid = Environment.ProcessId;
                var started = Assert.IsType<long>(SessionSources.ReadProcessStart(pid));
                await main.StartProcessAsync(new ProcessChoice(pid, "Test process", started));
                Assert.True(main.IsProcessSession);
            }

            var previous = main.Session.CaptureTiming();
            var configured = main.SelectedDurationMinutes;
            Assert.False(timer.IsEnabled);
            await main.StartWithDurationCommand.ExecuteAsync(60);
            await main.SetCustomDurationAndStartAsync(47);
            Assert.Equal(previous, main.Session.CaptureTiming());
            Assert.Equal(configured, main.SelectedDurationMinutes);
            Assert.Equal(profile ? "Render" : null, main.ProfileName);
            Assert.Equal(!profile, main.IsProcessSession);
            Assert.Equal(1, provider.Applies);
            Assert.Equal(0, provider.Releases);
        });

    [Fact]
    public Task RetryAfterFailedBatteryResumeKeepsTheFrozenTimeAndPowerPolicy() => WithPanel(async
        (main, panel, provider, clock, setMains) =>
        {
            main.OnlyOnMains = true;
            await main.StartWithDurationCommand.ExecuteAsync(30);
            setMains(false);
            clock.Advance(20);
            await WaitFor(() => main.IsPaused);
            Assert.Equal(TimeSpan.FromMinutes(10), main.Session.Remaining);

            provider.FailNextApply = true;
            Find<ToggleSwitch>(panel, "PowerSwitch").IsChecked = false;
            await WaitFor(() => main.Session.Phase == SessionPhase.Failed);
            Assert.True(main.Session.CanRetryPowerEdit);
            Assert.True(main.OnlyOnMains);
            Assert.Equal(30, main.SelectedDurationMinutes);
            clock.Advance(15);
            await main.RetryCommand.ExecuteAsync(null);
            Assert.True(main.IsSessionActive);
            Assert.False(main.Session.CanRetryPowerEdit);
            Assert.False(main.OnlyOnMains);
            Assert.Equal(TimeSpan.FromMinutes(10), main.Session.Remaining);
            Assert.Equal(1d / 3, main.SessionProgress);
            await main.StopSessionCommand.ExecuteAsync(null);
            Assert.True(main.OnlyOnMains);
        });

    [Fact]
    public Task RetryingAnAbsoluteDeadlineExplainsTheDifferentPowerCondition() => WithPanel(async
        (main, panel, provider, clock, setMains) =>
        {
            main.OnlyOnMains = true;
            var deadline = clock.GetUtcNow().AddMinutes(45);
            await main.StartUntilAsync(deadline);
            setMains(false);
            clock.Advance(10);
            await WaitFor(() => main.IsPaused);
            provider.FailNextApply = true;
            Find<ToggleSwitch>(panel, "PowerSwitch").IsChecked = false;
            await WaitFor(() => main.Session.Phase == SessionPhase.Failed);
            Assert.Equal(Localization.T("mode.retry_battery"), panel.RetryText.Text);
            Assert.True(main.OnlyOnMains);
            clock.Advance(10);
            await main.RetryCommand.ExecuteAsync(null);
            Assert.True(main.IsSessionActive);
            Assert.False(main.OnlyOnMains);
            Assert.Equal(deadline, main.Session.EndsAt);
        });

    [Fact]
    public Task PausingTheRelativeTimerInvalidatesUndoEvenAfterItResumes() => WithPanel(async
        (main, panel, _, clock, setMains) =>
        {
            await main.StartWithDurationCommand.ExecuteAsync(30);
            main.ExtendSessionCommand.Execute(null);
            Assert.True(main.UndoRemaining > TimeSpan.Zero);
            var editedRevision = main.Session.TimingRevision;
            var extendedEnd = main.Session.EndsAt;

            setMains(false);
            var power = Find<ToggleSwitch>(panel, "PowerSwitch");
            power.IsChecked = true;
            await WaitFor(() => main.IsPaused);
            Assert.Equal(editedRevision + 1, main.Session.TimingRevision);
            clock.Advance(5);
            power.IsChecked = false;
            await WaitFor(() => main.IsSessionActive);
            Assert.Equal(extendedEnd!.Value.AddMinutes(5), main.Session.EndsAt);
            Assert.False(main.UndoTiming());
            Assert.Equal(TimeSpan.FromMinutes(45), main.Session.Remaining);
        });

    private static Task WithPanel(Func<MainViewModel, SessionPanel, FakeProvider,
        AgentSessionsTests.ManualClock, Action<bool?>, Task> test, Func<bool?>? readPower = null) =>
        PanelTestSession.RunAsync(async () =>
    {
        var dir = Directory.CreateTempSubdirectory("session-editing-");
        var provider = new FakeProvider();
        var clock = new AgentSessionsTests.ManualClock();
        bool? mains = true;
        using var main = new MainViewModel(provider, new AppSettings(Path.Combine(dir.FullName, "settings.json"))
        {
            Language = "en", AnimationsEnabled = false,
        }, clock) { ReadPower = readPower ?? (() => mains) };
        var panel = new SessionPanel(main, () => { }, () => { });
        try
        {
            panel.AttachToTray(new PixelRect(450, 0, 78, 24), true);
            await test(main, panel, provider, clock, value => mains = value);
        }
        finally
        {
            panel.Close();
            await main.CloseAsync();
            dir.Delete(true);
        }
    });

    private static T Find<T>(Window panel, string name) where T : Control => panel.FindControl<T>(name)!;

    private static void Click(Window panel, string name)
    {
        Dispatcher.UIThread.RunJobs();
        var button = Find<Button>(panel, name);
        Assert.True(button.IsEffectivelyVisible && button.IsEnabled && button.Focus(), name);
        panel.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        panel.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
    }

    private static async Task WaitFor(Func<bool> ready)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!ready())
        {
            await Task.Delay(10, limit.Token);
        }
    }

    private sealed class FakeProvider : IKeepAwakeProvider
    {
        public bool SupportsClosedLid => true;
        public int Applies { get; private set; }
        public int Releases { get; private set; }
        public bool FailNextApply { get; set; }
        public Action<CancellationToken>? BeforeApply { get; set; }

        public AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken token)
        {
            BeforeApply?.Invoke(token);
            Applies++;
            if (FailNextApply)
            {
                FailNextApply = false;
                throw new InvalidOperationException();
            }
            return new(options.AllowClosedLid, options.PreventDisplaySleep);
        }

        public void Release() => Releases++;
        public void Dispose() { }
    }
}
