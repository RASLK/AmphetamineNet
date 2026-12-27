using System.Text.Json;
using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class SharedPanelTests
{
    [Fact]
    public Task CombinedTimerAndManualControlsHaveDifferentOwners() => WithPanel(async (test, panel) =>
    {
        var main = test.Main;
        var tray = new TrayViewModel(main);
        await main.Session.StartAsync(default, TimeSpan.FromMinutes(10));
        var export = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "timer", minutes = 35, display = true });
        Assert.Equal("35:00", main.TrayTimer);
        Assert.Equal("35:00", panel.SessionHeading.Text);
        Assert.Equal(string.Format(Localization.T("shared.after_stop"), Localization.T("detail.display")),
            main.AgentProtectionAfterManualStop);
        Assert.Contains("35:00", tray.TrayToolTip);
        Assert.Contains("10:00", tray.TrayToolTip);
        Assert.Contains(Localization.T("detail.display"), panel.SessionDetail.Text);
        Assert.DoesNotContain(Localization.T("detail.system"), tray.TrayToolTip);
        Assert.Contains("10:00", panel.FindControl<TextBlock>("PersonalTitle")!.Text);
        Assert.Equal(main.TrayProgress, panel.Winter.Progress);
        Assert.False(panel.DisplaySwitch.IsChecked);
        Assert.NotEqual(Localization.T("panel.screen_off"), panel.DisplayHint.Text);

        panel.SetCompact(true);
        var build = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "indefinite" });
        Assert.True(panel.IsPinned);
        Assert.Equal("", main.TrayTimer);
        Assert.Equal(Localization.FormatDuration(0), panel.SessionHeading.Text);
        Assert.Contains("35:00", panel.SessionDetail.Text);
        Assert.Contains("35:00", tray.TrayToolTip);
        Assert.Contains("10:00", tray.TrayToolTip);
        Assert.Null(panel.Winter.Progress);

        test.Clock.Advance(1);
        await Until(() => main.RemainingText == "9:00");
        Assert.Contains("34:00", panel.SessionDetail.Text);
        Assert.Contains("9:00", panel.FindControl<TextBlock>("PersonalTitle")!.Text);
        Assert.Contains("34:00", tray.TrayToolTip);

        main.StopSessionCommand.Execute(null);
        await Until(() => !main.HasSession && !main.IsBusy);
        Assert.Equal(2, test.Jobs.Jobs.Count);
        Assert.False(panel.IsPinned);
        Assert.Contains("34:00", panel.SessionDetail.Text);
        Assert.DoesNotContain("9:00", tray.TrayToolTip);
        await test.Release(build);
        Assert.Equal("34:00", panel.SessionHeading.Text);
        Assert.True(test.Native.Held);
        await test.Release(export);
        Assert.False(test.Native.Held);
        Assert.Equal(Localization.T("panel.screen_off"), panel.DisplayHint.Text);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task StoppingInMiniPanelOrEditorShowsRemainingAgentProtection(bool compact) => WithPanel(async (test, panel) =>
    {
        panel.MaxHeight = 600;
        await test.Main.Session.StartAsync(default, TimeSpan.FromMinutes(10));
        var job = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "timer", minutes = 35, display = true });
        if (compact)
        {
            panel.SetCompact(true);
        }
        else
        {
            panel.RestartTimer.RaiseEvent(new(Button.ClickEvent));
            Assert.True(panel.CloseEditorLabel.IsEffectivelyVisible);
        }

        var originalLanguage = Localization.CurrentLanguage;
        try
        {
            CheckAllLanguages();
            if (!compact)
            {
                panel.DeadlineMode.RaiseEvent(new(Button.ClickEvent));
                CheckAllLanguages();
            }
        }
        finally
        {
            Localization.SetLanguage(originalLanguage);
        }

        void CheckAllLanguages()
        {
            foreach (var language in Localization.Languages)
            {
                Localization.SetLanguage(language.Code);
                Dispatcher.UIThread.RunJobs();
                var text = panel.RemainingProtection;
                Assert.True(panel.StopSession.IsEffectivelyVisible && text.IsEffectivelyVisible);
                var hint = string.Format(Localization.T("shared.after_stop"), Localization.T("detail.display"));
                Assert.Equal(hint, text.Text);
                Assert.Equal(hint, AutomationProperties.GetHelpText(panel.StopSession));
                foreach (var control in new Control[] { text, panel.StopSession })
                {
                    var y = control.TranslatePoint(default, panel.Surface)!.Value.Y;
                    Assert.True(y >= 0 && y + control.Bounds.Height <= panel.Surface.Viewport.Height + 1,
                        $"{language.Code}: {control.Name} outside the visible panel");
                }
                Assert.True(text.TextLayout.Width <= text.Bounds.Width + 1 && text.TextLayout.Height <= text.Bounds.Height + 1);
            }
        }

        await test.Release(job);
        Assert.False(panel.RemainingProtection.IsVisible);
        Assert.True(test.Main.IsSessionActive);
    });

    [Fact]
    public Task EarlierOptionDeadlinesTickEvenWhenComputerStaysAwake() => WithPanel(async (test, panel) =>
    {
        var main = test.Main;
        var tray = new TrayViewModel(main);
        main.ShowTrayTimer = false;
        var computer = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "indefinite" });
        var screen = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "timer", minutes = 23, display = true });
        var lid = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "timer", minutes = 12, lid = true });
        Assert.False(panel.DisplaySwitch.IsChecked);
        Assert.False(panel.LidSwitch.IsChecked);
        Assert.NotEqual(Localization.T("panel.screen_off"), panel.DisplayHint.Text);
        Assert.NotEqual(Localization.T("panel.lid_off"), panel.LidHint.Text);
        Assert.Contains("12:00", panel.SessionDetail.Text);
        Assert.Contains("23:00", panel.SessionDetail.Text);
        var compact = tray.FormatToolTip(tray.SessionHeader, tray.Detail, new string('x', 128), windows: true);
        Assert.Contains("12:00", compact);
        Assert.Contains("23:00", compact);
        Assert.Equal(127, compact.Length);
        Assert.EndsWith("…", compact);

        string? published = null;
        main.CountdownChanged += () => published = tray.TrayToolTip;
        test.Clock.Advance(2);
        await Until(() => published is not null);
        Assert.Contains("10:00", published);
        Assert.Contains("21:00", published);
        Assert.Contains("10:00", panel.SessionDetail.Text);
        Assert.Contains("21:00", panel.SessionDetail.Text);
        await test.Release(computer);
        Assert.Empty(main.TrayTimer);
        Assert.Equal("21:00", panel.SessionHeading.Text);
        await test.Release(lid);
        Assert.DoesNotContain("10:00", tray.TrayToolTip);
        Assert.Equal(Localization.T("panel.lid_off"), panel.LidHint.Text);
        await test.Release(screen);
    });

    [Fact]
    public Task DeniedAgentOptionIsNamedAndNeverReportedAsActive() => WithPanel(async (test, panel) =>
    {
        test.Native.DenyLid = true;
        await test.Acquire(new { requestId = Guid.NewGuid(), mode = "indefinite", lid = true });
        var jobs = Assert.IsType<AgentJobsPanel>(panel.AgentHost.Content);
        Assert.True(panel.SessionNotice.IsEffectivelyVisible);
        Assert.Contains("крышк", panel.SessionError.Text);
        Assert.Contains("крышк", new TrayViewModel(test.Main).TrayToolTip);
        Assert.False(test.Main.TrayVisual.Lid);
        Assert.False(panel.LidSwitch.IsChecked);
        jobs.ShowJobs.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Contains(Localization.T("message.lid"), jobs.State.Text);
        Assert.Contains(Localization.T("detail.system"), jobs.State.Text);
        await test.Main.Session.StartAsync(default, TimeSpan.FromMinutes(10));
        var tray = new TrayViewModel(test.Main);
        var compact = tray.FormatToolTip(tray.SessionHeader, tray.Detail, tray.Notice, windows: true);
        Assert.Contains("крышк", compact);
        Assert.Contains("10:00", compact);
        Assert.InRange(compact.Length, 1, 127);
    });

    [Fact]
    public Task MixedEndConditionsNeverClaimACommonTimerOrProcess() => WithPanel(async (test, panel) =>
    {
        var main = test.Main;
        var worker = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "process", pid = Environment.ProcessId, display = true });
        var build = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "process", pid = Environment.ProcessId });
        // The two independently revocable requests may outlive one another.
        Assert.Contains(Localization.T("mode.process_end"), panel.SessionDetail.Text);
        Assert.Equal(TrayMark.Process, main.TrayVisual.Mark);
        await test.Release(worker);
        Assert.False(main.TrayVisual.Display);
        await main.Session.StartAsync(default, TimeSpan.FromMinutes(8));
        Assert.Null(main.TrayProgress);
        Assert.Null(panel.Winter.Progress);
        Assert.Empty(main.TrayTimer);
        Assert.DoesNotContain("8:00", panel.SessionHeading.Text);
        await test.Release(build);
        Assert.Equal("8:00", main.TrayTimer);
        Assert.Equal("8:00", panel.SessionHeading.Text);
    });

    [Theory]
    [InlineData(false, "agents.paused_mains", "mode.resume")]
    [InlineData(null, "agents.paused_unknown", "prefs.unknown")]
    public Task PausedJobExplainsThePowerConditionAlongsideOtherProtection(bool? power, string summary, string reason) => WithPanel(async (test, panel) =>
    {
        test.Mains = power;
        await test.Main.Session.StartAsync(default, TimeSpan.FromMinutes(5));
        await test.Acquire(new { requestId = Guid.NewGuid(), mode = "timer", minutes = 25, onlyOnMains = true, display = true });
        var jobs = Assert.IsType<AgentJobsPanel>(panel.AgentHost.Content);
        Assert.False(jobs.Expanded);
        Assert.True(jobs.PausedSummary.IsEffectivelyVisible);
        Assert.Equal(string.Format(Localization.T(summary), 1), jobs.PausedSummary.Text);
        Assert.Equal(Localization.T("shared.after_stop_paused"), test.Main.AgentProtectionAfterManualStop);
        jobs.ShowJobs.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("5:00", panel.SessionHeading.Text);
        Assert.Contains(Localization.T("detail.system"), panel.SessionDetail.Text);
        Assert.Contains(Localization.T("mode.paused"), jobs.State.Text);
        Assert.Contains(Localization.T(reason), jobs.State.Text);
        Assert.Equal("25:00", jobs.Timing.Text);
        Assert.DoesNotContain("Сон разрешён", jobs.State.Text);
        Assert.False(test.Main.TrayVisual.Display);
        Assert.True(test.Native.Held);
    });

    [Fact]
    public Task JobNavigationShowsPositionAndGuardsAgainstAStaleRelease() => WithPanel(async (test, panel) =>
    {
        await test.Acquire(new { requestId = Guid.NewGuid(), mode = "timer", minutes = 25, display = true, label = "Export" });
        var jobs = Assert.IsType<AgentJobsPanel>(panel.AgentHost.Content);
        jobs.ShowJobs.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Contains("Export", jobs.JobName.Text);
        Assert.False(jobs.Timing.IsVisible);

        var build = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "timer", minutes = 12, label = "Build" });
        Assert.Equal("1 / 2", jobs.Position.Text);
        // Acquisition can complete synchronously before the lazy ContentControl
        // attaches its presenter. Keyboard input arrives after layout.
        panel.UpdateLayout();
        Assert.Same(panel, TopLevel.GetTopLevel(jobs.Next));
        Assert.True(jobs.Next.Focus(NavigationMethod.Tab));
        jobs.Next.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Right });
        Assert.Equal("2 / 2", jobs.Position.Text);
        Assert.Contains("Build", jobs.JobName.Text);
        Assert.Equal("12:00", jobs.Timing.Text);
        Assert.True(jobs.Next.IsFocused);

        Assert.True(jobs.Revoke.Focus(NavigationMethod.Tab));
        await test.Release(build);
        Assert.False(jobs.Expanded);
        Assert.True(jobs.ShowJobs.IsFocused);
        jobs.Revoke.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("Export", Assert.Single(test.Jobs.Jobs).Request.Label);
    });

    [Fact]
    public Task UnconfirmedReleaseDoesNotPresentRequestedOptionsAsActual() => WithPanel(async (test, panel) =>
    {
        var leaseId = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "indefinite", display = true, lid = true });
        var jobs = Assert.IsType<AgentJobsPanel>(panel.AgentHost.Content);
        jobs.ShowJobs.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        test.Native.FailRelease = true;
        try
        {
            var result = await test.Call("awake_release", new { leaseId });
            Assert.True(result.IsError);
            Assert.Equal(Localization.T("message.restore"), jobs.State.Text);
            Assert.Null(test.Jobs.LastConfirmed);
            Assert.Equal(Localization.T("message.restore"), AutomationProperties.GetHelpText(jobs.Revoke));
        }
        finally
        {
            test.Native.FailRelease = false;
        }
    });

    [Fact]
    public Task ExpiringManualTimerLeavesScreenAndBackgroundJobsIndependent() => WithPanel(async (test, panel) =>
    {
        var main = test.Main;
        await main.Session.StartAsync(default, TimeSpan.FromMinutes(10));
        await test.Acquire(new { requestId = Guid.NewGuid(), mode = "timer", minutes = 35, display = true });
        var build = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "indefinite" });
        test.Clock.Advance(10);
        await Until(() => !main.HasSession && !main.IsBusy);
        Assert.True(test.Native.Options.PreventDisplaySleep);
        Assert.Equal(2, test.Jobs.Jobs.Count);
        Assert.Contains("25:00", panel.SessionDetail.Text);
        test.Clock.Advance(25);
        await Until(() => test.Jobs.Jobs.Count == 1);
        Assert.True(test.Native.Held);
        Assert.False(test.Native.Options.PreventDisplaySleep);
        Assert.Equal(Localization.FormatDuration(0), panel.SessionHeading.Text);
        Assert.Equal(Localization.T("detail.system"), panel.SessionDetail.Text);
        await test.Release(build);
        Assert.False(test.Native.Held);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task FailedAgentLidDowngradeKeepsRestoreWarningWithoutPersonalSession(bool separateTimers) => PanelTestSession.RunAsync(async () =>
    {
        var backend = new MacKeepAwakeServiceTests.FakePower { HelperInstalled = true };
        var clock = new AgentSessionsTests.ManualClock();
        using var shared = new SharedPowerRequests(new MacKeepAwakeService(backend, clock,
            new MacKeepAwakeServiceTests.MemoryJournal()));
        var directory = Directory.CreateTempSubdirectory("amp-lid-ui-");
        try
        {
            var settings = new AppSettings(Path.Combine(directory.FullName, "settings.json")) { Language = "ru" };
            using var main = new MainViewModel(shared.CreateClient(), settings, clock);
            main.AttachAgents(shared, UiDispatch.Post);
            var client = Guid.NewGuid();
            Task<McpReply> Call(string tool, object args) => main.Agents!.HandleAsync(
                new AgentCall(client, tool, JsonSerializer.SerializeToElement(args)), default);

            var started = await Call("awake_acquire", separateTimers
                ? new { requestId = Guid.NewGuid(), mode = "timer", minutes = 35, lid = true }
                : new { requestId = Guid.NewGuid(), mode = "indefinite", lid = true });
            var leaseId = started.Data.GetProperty("leaseId").GetGuid();
            Guid? screen = null;
            Assert.True(main.TrayVisual.Lid);
            try
            {
                if (separateTimers)
                {
                    var export = await Call("awake_acquire", new { requestId = Guid.NewGuid(), mode = "timer", minutes = 23, display = true });
                    screen = export.Data.GetProperty("leaseId").GetGuid();
                }
                backend.WriteSleep = (_, _) => true; // Accepted, but the firmware state did not change.
                await Call("awake_update", new { leaseId, lid = false });
                Assert.False(main.HasSession);
                Assert.True(main.PendingLidRestore);
                var tray = new TrayViewModel(main);
                var warning = Localization.T("recovery.pending");
                Assert.Contains(warning, tray.TrayToolTip);
                var compact = tray.FormatToolTip(tray.SessionHeader, tray.Detail, tray.Notice, windows: true);
                Assert.InRange(compact.Length, 1, 127);
                Assert.Contains(separateTimers ? "35:00" : Localization.FormatDuration(0), compact);
                if (separateTimers)
                {
                    Assert.Contains("23:00", compact);
                }
                Assert.Contains(warning, compact);
                Assert.True(main.TrayVisual.Partial);
            }
            finally
            {
                backend.WriteSleep = null;
                await Call("awake_release", new { leaseId });
                if (screen.HasValue)
                {
                    await Call("awake_release", new { leaseId = screen.Value });
                }
            }
            Assert.False(main.PendingLidRestore);
            Assert.Null(main.ErrorText);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    });

    [Theory]
    [InlineData(false, "mode.resume")]
    [InlineData(null, "prefs.unknown")]
    public Task PausedPersonalTimerRetainsRemainingTimeAndItsOwnReason(bool? power, string reason) =>
        WithPanel(async (test, panel) =>
        {
            var main = test.Main;
            main.OnlyOnMains = true;
            await main.StartWithDurationCommand.ExecuteAsync(15);
            await test.Acquire(new { requestId = Guid.NewGuid(), mode = "indefinite", display = true });
            test.Mains = power;
            test.Clock.Advance(1);
            await Until(() => main.IsPaused);
            Assert.Equal(Localization.FormatDuration(0), panel.SessionHeading.Text);
            var personal = panel.FindControl<TextBlock>("PersonalTitle")!;
            Assert.Contains("14:00", personal.Text);
            Assert.Contains(Localization.T(reason), personal.Text);
            Assert.Contains("14:00", new TrayViewModel(main).TrayToolTip);
            Assert.Contains(Localization.T(reason), new TrayViewModel(main).TrayToolTip);
            Assert.DoesNotContain("Сон разрешён", personal.Text);
            test.Mains = true;
            test.Clock.Advance(1);
            await Until(() => main.IsSessionActive);
            Assert.Contains("14:00", personal.Text);
            Assert.DoesNotContain(Localization.T(reason), personal.Text);
        });

    [Theory]
    [InlineData(600, "ru")]
    [InlineData(660, "en")]
    [InlineData(600, "ar")]
    public Task JobDisclosureKeepsActionsOnScreen(int height, string language) => WithPanel(async (test, panel) =>
    {
        test.Main.Language = language;
        panel.MaxHeight = height + panel.Shell.Margin.Top + panel.Shell.Margin.Bottom;
        CheckLayout();
        await test.Acquire(new { requestId = Guid.NewGuid(), mode = "timer", minutes = 35, display = true, label = "Export" });
        var jobs = Assert.IsType<AgentJobsPanel>(panel.AgentHost.Content);
        CheckLayout();
        ToggleJobs();
        CheckLayout();
        ToggleJobs();
        await test.Acquire(new { requestId = Guid.NewGuid(), mode = "indefinite", lid = true, label = "Build" });
        CheckLayout();
        await test.Main.Session.StartAsync(default, TimeSpan.FromMinutes(10));
        CheckLayout();
        ToggleJobs();
        CheckLayout();
        await test.Main.Session.StopAsync();
        CheckLayout();

        void ToggleJobs() => jobs.ShowJobs.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        void CheckLayout()
        {
            Dispatcher.UIThread.RunJobs();
            var surface = panel.Surface;
            Assert.True(surface.Extent.Height <= surface.Viewport.Height + .5,
                $"{height} {language} {test.Jobs.Jobs.Count} jobs, content {surface.Extent.Height} vs {surface.Viewport.Height}");
            foreach (var control in new[] { panel.AppearanceButton, panel.PreferencesButton, panel.ExitApplication })
            {
                Assert.True(control.IsEffectivelyVisible);
                var y = control.TranslatePoint(default, panel.Shell)!.Value.Y;
                Assert.InRange(y, 0, panel.Shell.Bounds.Height - control.Bounds.Height + .5);
            }
            foreach (var text in panel.GetVisualDescendants().OfType<TextBlock>()
                .Where(x => x.IsEffectivelyVisible && !string.IsNullOrEmpty(x.Text)))
            {
                Assert.True(text.TextLayout.Width <= text.Bounds.Width + 1 && text.TextLayout.Height <= text.Bounds.Height + 1,
                    $"{language} {text.Name} {text.TextLayout.Width}x{text.TextLayout.Height} in {text.Bounds.Size}");
            }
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

    private static Task WithPanel(Func<AgentSessionsTests.Fixture, SessionPanel, Task> test) =>
        PanelTestSession.RunAsync(async () =>
        {
            using var fixture = new AgentSessionsTests.Fixture();
            fixture.Main.AnimationsEnabled = false;
            fixture.Main.ShowTrayTimer = true;
            await using var preferences = new DesktopPreferences(fixture.Main, null, true, () => { },
                LoginStartup.ForLinux(Path.GetTempPath(), null, null));
            var panel = new SessionPanel(fixture.Main, () => { }, () => { }) { Preferences = preferences };
            try
            {
                panel.AttachToTray(new PixelRect(450, 0, 80, 24), menuBarTimer: true);
                await test(fixture, panel);
            }
            finally
            {
                foreach (var job in fixture.Jobs.Jobs.ToArray())
                {
                    await fixture.Jobs.RevokeAsync(job);
                }
                panel.Close();
                await fixture.Main.CloseAsync();
            }
        });
}
