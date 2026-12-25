using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Threading;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class SessionTests
{
    [Theory]
    [InlineData(false, 1)]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    public Task CountdownKeepsItsPlaceWhenHoursDisappear(bool compact, int scale) =>
        PanelTestSession.RunAsync(async () =>
        {
            using var store = new TestStore();
            store.Settings.AnimationsEnabled = false;
            var clock = new TestClock();
            using var vm = new MainViewModel(new FakeProvider(), store.Settings, clock, a => a());
            var panel = new SessionPanel(vm, () => { }, () => { });
            try
            {
                await vm.StartWithDurationCommand.ExecuteAsync(60);
                panel.SetRenderScaling(scale);
                panel.AttachToTray(new PixelRect(450, 0, 80, 24), true);
                panel.SetCompact(compact);
                Dispatcher.UIThread.RunJobs();
                var heading = panel.FindControl<TextBlock>("SessionHeading")!;
                var detail = panel.FindControl<TextBlock>("SessionDetail")!;
                var position = panel.Position;
                var bounds = panel.Bounds;
                var row = heading.Bounds;
                var below = detail.Bounds;
                var hourWidth = heading.TextLayout.Width;
                Assert.Equal("1:00:00", heading.Text);

                void Check(int seconds, string expected)
                {
                    clock.Advance(seconds);
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal(expected, heading.Text);
                    Assert.Equal(expected, vm.TrayTimer);
                    Assert.Equal(position, panel.Position);
                    Assert.Equal(bounds, panel.Bounds);
                    Assert.Equal(row, heading.Bounds);
                    Assert.Equal(below, detail.Bounds);
                    Assert.True(heading.TextLayout.Width <= heading.Bounds.Width);
                }

                vm.AnimationsEnabled = true;
                Check(1, "59:59");
                var height = Assert.IsType<ScaleTransform>(heading.RenderTransform);
                Assert.Equal(1, height.ScaleX);
                Assert.InRange(height.ScaleY, .7, .85);
                vm.AnimationsEnabled = false;
                Assert.Null(heading.RenderTransform);
                var minuteWidth = heading.TextLayout.Width;
                Assert.InRange(Math.Abs(minuteWidth - hourWidth), 0, 1);
                Check(2928, "11:11");
                Assert.Equal(minuteWidth, heading.TextLayout.Width, 2);
                Check(72, "9:59");
                Check(598, "0:01");
                Assert.Null(heading.RenderTransform);
            }
            finally
            {
                panel.Close();
                await vm.CloseAsync();
            }
        });

    [Fact]
    public Task ExtendingTheSessionEasesTheSceneWhileTheTimerChangesImmediately() =>
        PanelTestSession.RunAsync(async () =>
        {
            using var store = new TestStore();
            store.Settings.Theme = "newyear";
            store.Settings.AnimationsEnabled = false;
            var clock = new TestClock();
            using var vm = new MainViewModel(new FakeProvider(), store.Settings, clock, a => a());
            var panel = new SessionPanel(vm, () => { }, () => { });
            try
            {
                await vm.StartWithDurationCommand.ExecuteAsync(5);
                panel.Show();
                clock.Advance(240);
                vm.AnimationsEnabled = true;
                var winter = panel.FindControl<WinterScene>("Winter")!;
                using var tray = new TrayAnimator(vm, _ => { }, native: true);
                Assert.Equal(.2, winter.Progress);
                vm.ExtendSessionCommand.Execute(null);
                Assert.Equal("16:00", vm.RemainingText);
                Assert.Equal(.8, vm.SessionProgress);
                Assert.Equal(.2, winter.Progress);
                Assert.Equal(4, tray.Current?.Level);
                vm.ExtendSessionCommand.Execute(null);
                Assert.Equal("31:00", vm.TrayTimer);
                Assert.Equal(.2, winter.Progress);
                Assert.Equal(4, tray.Current?.Level);
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
                while (winter.Progress != vm.SessionProgress || tray.Current?.Level != 15)
                {
                    await Task.Delay(20, timeout.Token);
                }
                vm.SetReducedMotion(true);
                vm.ExtendSessionCommand.Execute(null);
                Assert.Equal(vm.SessionProgress, winter.Progress);
                Assert.Equal(TrayAnimator.Snapshot(vm).Level, tray.Current?.Level);
                Assert.True(store.Settings.AnimationsEnabled);
                Assert.False(vm.MotionEnabled);
                vm.SetReducedMotion(false);
                Assert.True(vm.MotionEnabled);
            }
            finally
            {
                panel.Close();
                await vm.CloseAsync();
            }
        });

    [Fact]
    public Task MidnightCountdownResizeDoesNotInterruptPaletteTransition() => PanelTestSession.RunAsync(async () =>
    {
        using var store = new TestStore();
        store.Settings.Theme = "light";
        store.Settings.AnimationsEnabled = false;
        var clock = new TestClock();
        clock.Advance((int)(TimeSpan.FromDays(1) - clock.GetLocalNow().TimeOfDay).TotalSeconds - 1);
        using var vm = new MainViewModel(new FakeProvider(), store.Settings, clock, a => a());
        var panel = new SessionPanel(vm, () => { }, () => { });
        try
        {
            await vm.StartWithDurationCommand.ExecuteAsync(60);
            panel.Show();
            Dispatcher.UIThread.RunJobs();
            var heading = panel.FindControl<TextBlock>("SessionHeading")!;
            var overlay = panel.FindControl<Image>("OutgoingTheme")!;
            vm.AnimationsEnabled = true;
            vm.Theme = "dark";
            clock.Advance(1);
            Assert.Equal("59:59", heading.Text);
            Assert.IsType<ScaleTransform>(heading.RenderTransform);
            Assert.True(overlay.IsVisible);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            while (heading.RenderTransform is not null || overlay.IsVisible)
            {
                await Task.Delay(20, timeout.Token);
            }
            Assert.Null(overlay.Source);
        }
        finally
        {
            panel.Close();
            await vm.CloseAsync();
        }
    });

    [Theory]
    [InlineData("newyear")]
    [InlineData("city")]
    [InlineData("rain")]
    [InlineData("koi")]
    [InlineData("vinyl")]
    [InlineData("rail")]
    [InlineData("balloon")]
    [InlineData("ink")]
    public async Task AppearanceRoundTripsAndUnrecognizedThemesFallBackWithoutLosingOtherSettings(string theme)
    {
        using var store = new TestStore();
        File.WriteAllText(store.Path, """{"theme":"unknown","language":"ru","durationMinutes":30}""");
        using var vm = new MainViewModel(new FakeProvider(), AppSettings.Load(store.Path));
        Assert.Equal("system", vm.Theme);
        Assert.True(vm.AnimationsEnabled);
        vm.Theme = theme;
        vm.AnimationsEnabled = false;
        Assert.True(await vm.CloseAsync());
        var saved = AppSettings.Load(store.Path);
        Assert.Equal(theme, saved.Theme);
        Assert.False(saved.AnimationsEnabled);
        Assert.Equal("ru", saved.Language);
        Assert.Equal(30, saved.DurationMinutes);
    }

    [Fact]
    public async Task SettingsRoundTripIsSideEffectFreeAndPreservesCustomDuration()
    {
        using var store = new TestStore();
        Assert.False(store.Settings.AllowClosedLid);
        store.Settings.AllowClosedLid = true;
        store.Settings.PreventDisplaySleep = true;
        store.Settings.DurationMinutes = 45;
        store.Settings.CustomDurationMinutes = 45;
        store.Settings.Language = "ru";
        Assert.True(store.Settings.TrySave());
        var original = File.ReadAllBytes(store.Path);
        for (int i = 0; i < 2; i++)
        {
            using var vm = new MainViewModel(new FakeProvider(), AppSettings.Load(store.Path));
            Assert.True(vm.AllowClosedLid);
            Assert.True(vm.PreventDisplaySleep);
            Assert.Equal(45, vm.SelectedDurationMinutes);
            Assert.Equal(45, vm.CustomDurationMinutes);
            Assert.Equal("ru", vm.Language);
            Assert.True(await vm.CloseAsync());
            Assert.Equal(original, File.ReadAllBytes(store.Path));
        }
    }

    [Fact]
    public async Task CustomTimerIsRememberedEvenWhenItMatchesTheSelectedPreset()
    {
        using var store = new TestStore();
        store.Settings.DurationMinutes = 15;
        store.Settings.CustomDurationMinutes = 45;
        using var vm = new MainViewModel(new FakeProvider(), store.Settings);
        await vm.SetCustomDurationAndStartAsync(15);
        Assert.Equal(15, vm.CustomDurationMinutes);
        Assert.True(await vm.CloseAsync());
        var saved = AppSettings.Load(store.Path);
        Assert.Equal(15, saved.DurationMinutes);
        Assert.Equal(15, saved.CustomDurationMinutes);
    }

    [Theory]
    [InlineData("{\"startWithSession\":true}", false, false)]
    [InlineData("{\"startWithSession\":true,\"durationMinutes\":0}", true, false)]
    [InlineData("{\"startWithSession\":true,\"durationMinutes\":45,\"customDurationMinutes\":45}", true, true)]
    public async Task OnlyAnExplicitDurationCanAutoStart(string json, bool active, bool timed)
    {
        using var store = new TestStore();
        File.WriteAllText(store.Path, json);
        var provider = new FakeProvider();
        using var vm = new MainViewModel(provider, AppSettings.Load(store.Path));
        await vm.StartConfiguredSessionAsync();
        Assert.Equal(active, vm.IsSessionActive);
        Assert.Equal(timed, vm.IsTimedSession);
        Assert.Equal(active ? 1 : 0, provider.Applies);
        Assert.Equal(active, string.IsNullOrEmpty(vm.ErrorText));
        Assert.True(await vm.CloseAsync());
    }

    [Fact]
    public async Task NoNewWritesCanStartAfterExitHasStarted()
    {
        using var store = new TestStore();
        store.Settings.Language = "ru";
        using var vm = new MainViewModel(new FakeProvider(), store.Settings);
        vm.PreventDisplaySleep = true;
        var closing = vm.CloseAsync();
        vm.Language = "de";
        Assert.True(await closing);
        await vm.SettingsWritten;
        Assert.Equal("ru", AppSettings.Load(store.Path).Language);
        Assert.Equal("ru", vm.Language);
    }

    [Fact]
    public async Task InvalidPersistedDurationCannotStartAnUnboundedSession()
    {
        using var store = new TestStore();
        store.Settings.StartWithSession = true;
        store.Settings.DurationMinutes = 1500;
        store.Settings.CustomDurationMinutes = 1500;
        var provider = new FakeProvider();
        using var vm = new MainViewModel(provider, store.Settings);
        await vm.StartConfiguredSessionAsync();
        Assert.False(vm.IsSessionActive);
        Assert.NotEmpty(vm.ErrorText!);
        Assert.Equal(0, provider.Applies);
    }

    [Fact]
    public async Task MalformedSettingsAreReportedAndNotOverwrittenOnStartup()
    {
        using var store = new TestStore();
        File.WriteAllText(store.Path, "{");
        using var vm = new MainViewModel(new FakeProvider(), AppSettings.Load(store.Path));
        Assert.False(vm.IsSessionActive);
        Assert.NotEmpty(vm.ErrorText!);
        Assert.True(await vm.CloseAsync());
        Assert.Equal("{", File.ReadAllText(store.Path));
    }

    [Fact]
    public async Task WriteFailureIsVisibleAndDoesNotReplacePreviousDocument()
    {
        using var store = new TestStore();
        File.WriteAllText(store.Path, "unrelated");
        using var vm = new MainViewModel(new FakeProvider(), new AppSettings(Path.Combine(store.Path, "settings.json")));
        vm.PreventDisplaySleep = true;
        await vm.SettingsWritten;
        Assert.Equal(Localization.T("message.settings"), vm.ErrorText);
        Assert.Equal("unrelated", File.ReadAllText(store.Path));
    }

    [Fact]
    public async Task SettingsAndOptionalRequestWarningsAreVisibleTogether()
    {
        using var store = new TestStore();
        File.WriteAllText(store.Path, "unrelated");
        var settings = new AppSettings(Path.Combine(store.Path, "invalid-path.json"));
        using var vm = new MainViewModel(new FakeProvider { RejectDisplay = true }, settings);
        vm.PreventDisplaySleep = true;
        await vm.StartWithDurationCommand.ExecuteAsync(30);
        await vm.SettingsWritten;
        Assert.Contains(Localization.T("message.display"), vm.ErrorText);
        Assert.Contains(Localization.T("message.settings"), vm.ErrorText);
        Assert.True(await vm.CloseAsync());
    }

    [Fact]
    public async Task CancellationCallbacksCannotBlockTheDispatcher()
    {
        using var resume = new ManualResetEventSlim();
        var registrationReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var callbackStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var timedOut = false;
        var provider = new FakeProvider
        {
            Register = token =>
            {
                using var callback = token.Register(() =>
                {
                    callbackStarted.TrySetResult();
                    timedOut = !resume.Wait(TimeSpan.FromSeconds(4));
                });
                registrationReady.SetResult();
                // Keep the registration alive even after the token itself is signalled.
                resume.Wait(TimeSpan.FromSeconds(5));
            },
        };
        using var session = new AwakeSession(provider, new TestClock(), a => a());
        var operation = session.StartAsync(default, null);
        await registrationReady.Task.WaitAsync(TimeSpan.FromSeconds(3));
        session.Cancel();
        await callbackStarted.Task.WaitAsync(TimeSpan.FromSeconds(3));
        var pendingOnReturn = session.Cancelling && !operation.IsCompleted;
        resume.Set();
        await operation.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.True(pendingOnReturn);
        Assert.False(timedOut);
        Assert.Equal(SessionPhase.Ended, session.Phase);
        Assert.Equal(1, provider.Releases);
    }

    [Fact]
    public async Task TimerExpiryDuringDisplayUpdateWinsOverLateSuccess()
    {
        var clock = new TestClock();
        var provider = new FakeProvider();
        using var session = new AwakeSession(provider, clock, a => a());
        await session.StartAsync(default, TimeSpan.FromMinutes(1));
        using var resume = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        provider.BeforeApply = () =>
        {
            entered.SetResult();
            if (!resume.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException();
            }
        };
        var updating = session.UpdateAsync(new AwakeOptions(false, true));
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        clock.Advance(61);
        resume.Set();
        await updating.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(SessionPhase.Ended, session.Phase);
        Assert.Equal(1, provider.Releases);
        Assert.False(clock.Active);
        Assert.False(provider.Held);
    }

    [Fact]
    public async Task SettingsWriteOrderFollowsTheLastUserAction()
    {
        using var store = new TestStore();
        using var vm = new MainViewModel(new FakeProvider(), store.Settings);
        for (var i = 0; i < 9; i++)
        {
            vm.PreventDisplaySleep = !vm.PreventDisplaySleep;
        }
        await vm.SetCustomDurationAndStartAsync(45);
        vm.Language = "fr";
        Assert.True(await vm.CloseAsync());
        var saved = AppSettings.Load(store.Path);
        Assert.False(saved.LoadFailed);
        Assert.True(saved.PreventDisplaySleep);
        Assert.Equal("fr", saved.Language);
        Assert.Equal(45, saved.CustomDurationMinutes);
        Assert.Equal(45, saved.DurationMinutes);
        Assert.Single(Directory.EnumerateFiles(Path.GetDirectoryName(store.Path)!));
    }

    [Fact]
    public async Task UpdatingOptionsPreservesDeadlineAndExtendAddsExactlyFifteenMinutes()
    {
        var clock = new TestClock();
        var provider = new FakeProvider();
        using var session = new AwakeSession(provider, clock, a => a());
        await session.StartAsync(default, TimeSpan.FromMinutes(5));
        var end = session.EndsAt;
        clock.Advance(60);
        await session.UpdateAsync(new AwakeOptions(true, true));
        Assert.Equal(end, session.EndsAt);
        Assert.Equal(TimeSpan.FromMinutes(4), session.Remaining);
        Assert.Equal(0, provider.Releases);
        session.Extend();
        Assert.Equal(TimeSpan.FromMinutes(19), session.Remaining);
        Assert.Equal(end!.Value.AddMinutes(15), session.EndsAt);
        Assert.Equal(0.95, session.Progress!.Value, 4);
        await session.StopAsync();
        Assert.Null(session.Progress);
        Assert.Equal(1, provider.Releases);
        Assert.False(clock.Active);
    }

    [Fact]
    public async Task CallbackQueuedByPreviousSessionCannotStopNewSession()
    {
        var posted = new Queue<Action>();
        var clock = new TestClock();
        var provider = new FakeProvider();
        using var session = new AwakeSession(provider, clock, posted.Enqueue);
        await session.StartAsync(default, TimeSpan.FromMinutes(5));
        clock.Advance(300);
        var stale = posted.Dequeue();
        await session.StartAsync(default, TimeSpan.FromMinutes(30));
        stale();
        Assert.Equal(TimeSpan.FromMinutes(30), session.Remaining);
        Assert.True(session.IsActive);
        Assert.Equal(0, provider.Releases);
        await session.StopAsync();
    }

    [Fact]
    public async Task ExpirationAfterSleepIsProcessedOnceWithoutAnUnboundedTickQueue()
    {
        var posted = new Queue<Action>();
        var clock = new TestClock();
        var provider = new FakeProvider();
        using var session = new AwakeSession(provider, clock, posted.Enqueue);
        await session.StartAsync(default, TimeSpan.FromMinutes(1));
        for (int i = 0; i < 120; i++)
        {
            clock.Advance(1);
        }
        Assert.Single(posted);
        posted.Dequeue()();
        await session.StopAsync();
        Assert.Equal(SessionPhase.Ended, session.Phase);
        Assert.Equal(1, provider.Releases);
        Assert.False(clock.Active);
    }

    [Fact]
    public async Task CancellationWinsEvenIfTheProviderReturnsSuccessAndAnotherClickArrives()
    {
        var provider = new FakeProvider();
        var clock = new TestClock();
        using var session = new AwakeSession(provider, clock, a => a());
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var resume = new ManualResetEventSlim();
        provider.BeforeApply = () =>
        {
            entered.SetResult();
            if (!resume.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException();
            }
        };
        var first = session.StartAsync(default, null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(SessionPhase.Starting, session.Phase);
        Assert.False(first.IsCompleted);
        await session.StartAsync(default, TimeSpan.FromMinutes(5));
        session.Cancel();
        Assert.True(session.Cancelling);
        resume.Set();
        await first.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(1, provider.Applies);
        Assert.Equal(1, provider.Releases);
        Assert.Equal(SessionPhase.Ended, session.Phase);
    }

    [Fact]
    public async Task FailedApplyReleasesAcquiredResourcesAndKeepsFailureVisible()
    {
        using var store = new TestStore();
        var provider = new FakeProvider { BeforeApply = () => throw new InvalidOperationException() };
        using var vm = new MainViewModel(provider, store.Settings);
        await vm.StartWithDurationCommand.ExecuteAsync(0);
        Assert.False(provider.Held);
        Assert.False(vm.IsSessionActive);
        Assert.Contains(vm.StatusText, new TrayViewModel(vm).SessionHeader);
        Assert.Equal(Localization.T("message.failed"), new TrayViewModel(vm).Notice);
        provider.BeforeApply = null;
        await vm.RetryCommand.ExecuteAsync(null);
        Assert.True(vm.IsSessionActive);
        Assert.Null(vm.ErrorText);
        Assert.True(await vm.CloseAsync());
    }

    [Fact]
    public async Task FailedReleasePreventsExitAndKeepsRecoveryAvailable()
    {
        using var store = new TestStore();
        var provider = new FakeProvider { FailRelease = true };
        using var vm = new MainViewModel(provider, store.Settings);
        await vm.StartWithDurationCommand.ExecuteAsync(0);
        Assert.False(await vm.CloseAsync());
        Assert.True(vm.NeedsRecovery);
        Assert.True(vm.CanRetry);
        Assert.False(vm.CanStart);
        Assert.True(provider.Held);
        Assert.Equal(Localization.T("message.restore"), new TrayViewModel(vm).Notice);
        await vm.StartWithDurationCommand.ExecuteAsync(30);
        Assert.Equal(1, provider.Applies);
        provider.FailRelease = false;
        await vm.RetryCommand.ExecuteAsync(null);
        Assert.False(provider.Held);
        Assert.Equal(2, provider.Releases);
        Assert.True(await vm.CloseAsync());
    }

    [Fact]
    public async Task OptionalFailureCanBeRetriedWithoutLosingTimeOrEnablingUnsupportedLid()
    {
        using var store = new TestStore();
        store.Settings.PreventDisplaySleep = true;
        store.Settings.AllowClosedLid = true;
        var clock = new TestClock();
        var provider = new FakeProvider { SupportsClosedLid = false, RejectDisplay = true };
        using var vm = new MainViewModel(provider, store.Settings, clock, a => a());
        await vm.StartWithDurationCommand.ExecuteAsync(30);
        Assert.True(vm.IsPartial);
        Assert.True(vm.IsSessionActive);
        Assert.False(vm.EffectiveDisplay);
        Assert.False(vm.Session.Options.AllowClosedLid);
        Assert.Equal(Localization.T("message.display"), vm.ErrorText);
        clock.Advance(60);
        provider.RejectDisplay = false;
        await vm.RetryCommand.ExecuteAsync(null);
        Assert.True(vm.EffectiveDisplay);
        Assert.False(vm.IsPartial);
        Assert.Equal("29:00", vm.RemainingText);
        provider.LoseDisplay();
        Assert.True(vm.IsPartial);
        Assert.False(vm.EffectiveDisplay);
        Assert.True(await vm.CloseAsync());
    }

    [Fact]
    public Task LosingAnOptionUnpinsTheMiniPanelAndTheAppliedModeCanBeSaved() => PanelTestSession.RunAsync(async () =>
    {
        using var store = new TestStore();
        store.Settings.PreventDisplaySleep = true;
        var provider = new FakeProvider { SupportsClosedLid = false };
        var clock = new TestClock();
        using var vm = new MainViewModel(provider, store.Settings, clock, a => a());
        var panel = new SessionPanel(vm, () => { }, () => { });
        panel.Show();
        try
        {
            await vm.StartWithDurationCommand.ExecuteAsync(30);
            var deadline = vm.Session.EndsAt;
            panel.SetCompact(true);
            Assert.True(panel.Topmost);
            clock.Advance(70);
            provider.LoseDisplay();
            Assert.False(panel.Topmost);
            Assert.Equal(new TrayVisual(TrayMark.Timed, Partial: true), vm.TrayVisual);
            Assert.True(panel.FindControl<Button>("KeepApplied")!.IsEffectivelyVisible);
            await vm.KeepAppliedCommand.ExecuteAsync(null);
            await vm.SettingsWritten;
            Assert.Equal(deadline, vm.Session.EndsAt);
            Assert.False(vm.IsPartial);
            Assert.Equal(new TrayVisual(TrayMark.Timed), vm.TrayVisual);
            Assert.False(AppSettings.Load(store.Path).PreventDisplaySleep);
        }
        finally
        {
            panel.Close();
            await vm.CloseAsync();
        }
    });

    [Fact]
    public Task UnknownReleaseStateDoesNotPresentPendingPreferencesAsApplied() => PanelTestSession.RunAsync(async () =>
    {
        using var store = new TestStore();
        store.Settings.AllowClosedLid = true;
        store.Settings.PreventDisplaySleep = true;
        var provider = new FakeProvider { RejectDisplay = true, FailRelease = true };
        using var vm = new MainViewModel(provider, store.Settings);
        var icon = new TrayIcon();
        using var tray = new TrayMenu(icon, vm, () => { }, () => { }, () => { });
        var options = icon.Menu!.Items.OfType<NativeMenuItem>()
            .Where(item => item.ToggleType == MenuItemToggleType.CheckBox).ToArray();
        Assert.Equal(2, options.Length);
        await vm.StartWithDurationCommand.ExecuteAsync(30);
        Assert.Single(options, item => item.IsChecked && item.IsVisible);
        await vm.StopSessionCommand.ExecuteAsync(null);
        Assert.True(vm.NeedsRecovery);
        Assert.All(options, item => Assert.False(item.IsVisible));
        provider.FailRelease = false;
        await vm.RetryCommand.ExecuteAsync(null);
        Assert.All(options, item => Assert.True(item.IsVisible && item.IsChecked));
        Assert.True(await vm.CloseAsync());
    });

    [Fact]
    public async Task TrayReportsWaitingFailureAndRecoveryWithoutClaimingThatSleepIsRestored()
    {
        using var store = new TestStore();
        var provider = new FakeProvider();
        using var vm = new MainViewModel(provider, store.Settings);
        Assert.Equal(TrayMark.Idle, vm.TrayVisual.Mark);
        using var pause = new ManualResetEventSlim();
        provider.BeforeApply = () =>
        {
            pause.Wait(TimeSpan.FromSeconds(5));
            throw new InvalidOperationException();
        };
        var start = vm.StartWithDurationCommand.ExecuteAsync(30);
        Assert.Equal(TrayMark.Pending, vm.TrayVisual.Mark);
        pause.Set();
        await start;
        Assert.Equal(TrayMark.Failed, vm.TrayVisual.Mark);
        provider.BeforeApply = null;
        await vm.RetryCommand.ExecuteAsync(null);
        Assert.Equal(TrayMark.Timed, vm.TrayVisual.Mark);
        provider.FailRelease = true;
        await vm.StopSessionCommand.ExecuteAsync(null);
        Assert.Equal(TrayMark.Recovery, vm.TrayVisual.Mark);
        provider.FailRelease = false;
        await vm.RetryCommand.ExecuteAsync(null);
        Assert.Equal(TrayMark.Idle, vm.TrayVisual.Mark);
        Assert.True(await vm.CloseAsync());
    }

    [Fact]
    public Task TrayKeepsConfirmedOptionsAndDeadlineVisibleAlongsideAWarning() => PanelTestSession.RunAsync(async () =>
    {
        using var store = new TestStore();
        store.Settings.AllowClosedLid = true;
        store.Settings.PreventDisplaySleep = true;
        store.Settings.Language = "ru";
        var clock = new TestClock();
        var provider = new FakeProvider { RejectDisplay = true };
        using var vm = new MainViewModel(provider, store.Settings, clock, a => a());
        var icon = new TrayIcon();
        using var tray = new TrayMenu(icon, vm, () => { }, () => { }, () => { });
        await vm.StartWithDurationCommand.ExecuteAsync(30);
        var headers = icon.Menu!.Items.OfType<NativeMenuItem>().Where(i => i.IsVisible).Select(i => i.Header);
        Assert.Equal(new TrayVisual(TrayMark.Timed, Lid: true, Partial: true), vm.TrayVisual);
        Assert.Contains(vm.DetailText, headers);
        Assert.Contains(vm.ErrorText, headers);
        Assert.Contains(vm.ActiveOptionsText, icon.ToolTipText);
        Assert.DoesNotContain(Localization.T("detail.display"), icon.ToolTipText);
        Assert.Contains(Localization.T("detail.lid"), icon.ToolTipText);
        var originalDeadline = vm.Session.EndsAt;
        provider.RejectDisplay = false;
        await vm.RetryCommand.ExecuteAsync(null);
        Assert.Equal(originalDeadline, vm.Session.EndsAt);
        Assert.Contains(vm.DetailText, icon.ToolTipText);
        Assert.DoesNotContain(Localization.T("message.display"), icon.ToolTipText);
        vm.Language = "en";
        Assert.Contains(vm.ActiveOptionsText, icon.ToolTipText);
        Assert.True(await vm.CloseAsync());
    });

    [Fact]
    public Task TrayFramesFollowSettingsAndClockWithoutRebuildingTheMenu() => PanelTestSession.RunAsync(async () =>
    {
        using var store = new TestStore();
        store.Settings.AnimationsEnabled = false;
        store.Settings.Theme = "light";
        var clock = new TestClock();
        var provider = new FakeProvider();
        using var vm = new MainViewModel(provider, store.Settings, clock, a => a());
        var icon = new TrayIcon();
        using var tray = new TrayMenu(icon, vm, () => { }, () => { }, () => { });
        var roots = icon.Menu!.Items.ToArray();
        var idle = icon.Icon;
        vm.Theme = "sunset";
        Assert.NotSame(idle, icon.Icon);
        await vm.StartWithDurationCommand.ExecuteAsync(60);
        var full = icon.Icon;
        clock.Advance(60);
        Assert.Same(full, icon.Icon);
        clock.Advance(1740);
        Assert.NotSame(full, icon.Icon);
        Assert.Equal(8, TrayAnimator.Snapshot(vm).Level);
        var half = icon.Icon;
        vm.Theme = "forest";
        Assert.NotSame(half, icon.Icon);
        Assert.Equal(roots, icon.Menu.Items.ToArray());
        Assert.Equal(1, provider.Applies);
        Assert.True(await vm.CloseAsync());
    });

    [Fact]
    public Task TrayFramesReactToHoverAndStopOnDisableOrDispose() => PanelTestSession.RunAsync(async () =>
    {
        using var store = new TestStore();
        store.Settings.AnimationsEnabled = true;
        using var vm = new MainViewModel(new FakeProvider(), store.Settings);
        var shown = new List<TrayFrame>();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var left = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var animator = new TrayAnimator(vm, frame =>
        {
            shown.Add(frame);
            if (frame.Hover == TrayFrame.Lift)
            {
                entered.TrySetResult();
            }
            if (frame.Hover == 0 && entered.Task.IsCompleted)
            {
                left.TrySetResult();
            }
        }, native: true);
        animator.SetHovered(true);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(4));
        animator.SetHovered(false);
        await left.Task.WaitAsync(TimeSpan.FromSeconds(4));
        vm.AnimationsEnabled = false;
        Assert.Equal(TrayAnimator.Snapshot(vm) with { Scene = 0 }, shown.Last());
        var count = shown.Count;
        animator.SetHovered(true);
        Assert.Equal(count, shown.Count);
        vm.AnimationsEnabled = true;
        animator.Dispose();
        count = shown.Count;
        vm.Theme = "forest";
        animator.SetHovered(false);
        Assert.Equal(count, shown.Count);
        Assert.True(await vm.CloseAsync());
    });

    [Fact]
    public Task CountdownChangesOnlyStatusAndTooltipAndPreservesMenuObjects() => PanelTestSession.RunAsync(async () =>
    {
        using var store = new TestStore();
        store.Settings.AnimationsEnabled = false;
        var clock = new TestClock();
        using var vm = new MainViewModel(new FakeProvider(), store.Settings, clock, a => a());
        var icon = new TrayIcon();
        using var tray = new TrayMenu(icon, vm, () => { }, () => { }, () => { });
        var menu = icon.Menu!;
        var roots = menu.Items.ToArray();
        var status = (NativeMenuItem)roots[0];
        await vm.StartWithDurationCommand.ExecuteAsync(60);
        var timedIcon = icon.Icon;
        Assert.NotNull(timedIcon);
        var changes = new List<string>();
        var fullRefreshes = 0;
        var lightRefreshes = 0;
        vm.MenuChanged += () => fullRefreshes++;
        vm.CountdownChanged += () => lightRefreshes++;
        vm.PropertyChanged += (_, e) => changes.Add(e.PropertyName!);
        var headers = 0;
        var tips = 0;
        status.PropertyChanged += (_, e) => { if (e.Property.Name == "Header") headers++; };
        icon.PropertyChanged += (_, e) => { if (e.Property.Name == "ToolTipText") tips++; };
        for (int i = 0; i < 60; i++)
        {
            clock.Advance(1);
            clock.Advance(0);
        }
        Assert.Equal(0, fullRefreshes);
        Assert.Equal(60, lightRefreshes);
        Assert.Equal(OperatingSystem.IsLinux() ? 0 : 60, headers);
        Assert.Equal(OperatingSystem.IsLinux() ? 0 : 60, tips);
        Assert.Equal(120, changes.Count);
        Assert.All(changes, c => Assert.Contains(c, new[] { nameof(vm.RemainingText), nameof(vm.SessionProgress) }));
        Assert.Equal(roots, menu.Items.ToArray());
        Assert.Same(timedIcon, icon.Icon);
        Assert.Contains(OperatingSystem.IsLinux() ? vm.StatusText : "59:00", status.Header);
        Assert.Contains(OperatingSystem.IsLinux() ? vm.DetailText : "59:00", icon.ToolTipText);
        vm.ExtendSessionCommand.Execute(null);
        Assert.Contains(vm.DetailText, icon.ToolTipText);
        Assert.Contains(menu.Items.OfType<NativeMenuItem>(), i => i.IsVisible && i.Header == vm.DetailText);
        Assert.Same(timedIcon, icon.Icon);
        await vm.StartWithDurationCommand.ExecuteAsync(0);
        Assert.NotSame(timedIcon, icon.Icon);
        Assert.False(clock.Active);
        Assert.True(await vm.CloseAsync());
    });

    private sealed class TestStore : IDisposable
    {
        private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("awake-session-");
        public string Path => System.IO.Path.Combine(_dir.FullName, "settings.json");
        internal AppSettings Settings { get; }

        public TestStore() => Settings = new AppSettings(Path);

        public void Dispose() => _dir.Delete(true);
    }

    private sealed class FakeProvider : IKeepAwakeProvider, IAwakeStatusSource
    {
        public bool SupportsClosedLid { get; init; } = true;
        public bool RejectDisplay { get; set; }
        public bool FailRelease { get; set; }
        public bool Held { get; private set; }
        public int Applies { get; private set; }
        public int Releases { get; private set; }
        public Action? BeforeApply { get; set; }
        public Action<CancellationToken>? Register { get; init; }
        public bool IsProtectionLost { get; private set; }
        public event EventHandler? ProtectionLost;

        public AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken cancellationToken)
        {
            Applies++;
            Held = true;
            IsProtectionLost = false;
            BeforeApply?.Invoke();
            Register?.Invoke(cancellationToken);
            return new AppliedAwakeOptions(options.AllowClosedLid, options.PreventDisplaySleep && !RejectDisplay);
        }

        public void LoseDisplay()
        {
            IsProtectionLost = true;
            ProtectionLost?.Invoke(this, EventArgs.Empty);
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

    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UnixEpoch;
        private TickSource? _timer;

        public bool Active => _timer is { Disposed: false };
        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(int seconds)
        {
            _now = _now.AddSeconds(seconds);
            if (_timer is { Disposed: false })
            {
                _timer.Tick();
            }
        }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _timer = new TickSource(() => callback(state));
            return _timer;
        }

        private sealed class TickSource(Action tick) : ITimer
        {
            public bool Disposed { get; private set; }
            public void Tick() => tick();
            public void Dispose() => Disposed = true;
            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
            public bool Change(TimeSpan dueTime, TimeSpan period) => !Disposed;
        }
    }
}
