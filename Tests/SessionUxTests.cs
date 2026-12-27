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
public sealed class SessionUxTests
{
    [Theory]
    [InlineData(0, "cosmos")]
    [InlineData(5, "cosmos")]
    [InlineData(6, "sakura")]
    [InlineData(9, "sakura")]
    [InlineData(10, "forest")]
    [InlineData(16, "forest")]
    [InlineData(17, "sunset")]
    [InlineData(20, "sunset")]
    [InlineData(21, "cosmos")]
    [InlineData(23, "cosmos")]
    public void ScheduleUsesLocalHourAndWakesAtTheNextBoundary(int hour, string key)
    {
        var local = new DateTimeOffset(2026, 12, 31, hour, 59, 57, TimeSpan.FromHours(-8));
        var (theme, delay) = Appearance.At(local);
        Assert.Equal(key, theme);
        var boundary = Appearance.Schedule.Any(item => item.Hour == hour + 1);
        Assert.Equal(boundary ? TimeSpan.FromSeconds(3) : TimeSpan.FromMinutes(15), delay);
    }

    [Fact]
    public Task ScheduledThemesNeverOverwriteTheManualChoiceOrQueueSettingsWritesOnTick() =>
        PanelTestSession.RunAsync(async () =>
        {
            using var test = new AgentSessionsTests.Fixture();
            var main = test.Main;
            main.Theme = "rain";
            main.ToggleFavoriteTheme("newyear");
            main.ToggleFavoriteTheme("rain");
            main.ToggleFavoriteTheme("invalid");
            main.ToggleFavoriteTheme("system");
            main.ThemeIntensity = 2;
            main.HapticsEnabled = true;
            main.AutomaticTheme = true;
            await main.SettingsWritten;
            var write = main.SettingsWritten;
            var earlier = main.Theme;
            test.Clock.Advance(12 * 60);
            Dispatcher.UIThread.RunJobs();
            Assert.NotEqual(earlier, main.Theme);
            Assert.Equal(Appearance.At(main.LocalNow).Theme, main.Theme);
            Assert.Same(write, main.SettingsWritten);
            var saved = AppSettings.Load(test.Path);
            Assert.Equal("rain", saved.Theme);
            Assert.NotNull(saved.FavoriteThemes);
            Assert.Equal(["newyear", "rain"], saved.FavoriteThemes);
            Assert.Equal(2, saved.ThemeIntensity);
            Assert.True(saved.HapticsEnabled);
            Assert.True(saved.AutomaticTheme);
            main.AutomaticTheme = false;
            Assert.Equal("rain", main.Theme);
            main.AutomaticTheme = true;
            test.Clock.Advance(12 * 60);
            main.Theme = "ocean";
            Dispatcher.UIThread.RunJobs();
            Assert.False(main.AutomaticTheme);
            Assert.Equal("ocean", main.Theme);
            await main.CloseAsync();
        });

    [Fact]
    public Task FailedExitResumesTheScheduleWhileTheUserCanRetryRecovery() =>
        PanelTestSession.RunAsync(async () =>
        {
            using var test = new AgentSessionsTests.Fixture();
            var main = test.Main;
            main.AutomaticTheme = true;
            await main.StartWithDurationCommand.ExecuteAsync(0);
            var before = main.Theme;
            test.Native.FailRelease = true;
            Assert.False(await main.CloseAsync());
            test.Clock.Advance(12 * 60);
            Dispatcher.UIThread.RunJobs();
            Assert.NotEqual(before, main.Theme);
            Assert.Equal(Appearance.At(main.LocalNow).Theme, main.Theme);
            test.Native.FailRelease = false;
            Assert.True(await main.CloseAsync());
        });

    [Fact]
    public void UnknownAppearanceValuesCannotTurnOnAThemeOrDuplicateFavorites()
    {
        var settings = new AppSettings
        {
            Theme = "unknown", FavoriteThemes = [null!, "system", "ocean", "ocean", "?", "city"],
            ThemeIntensity = 47,
        };
        using var main = new MainViewModel(new AgentSessionsTests.NativeFake(), settings);
        Assert.Equal("system", main.Theme);
        Assert.Equal(["ocean", "city"], main.FavoriteThemes);
        Assert.Equal(1, main.ThemeIntensity);
        Assert.False(main.HapticsEnabled);
        Assert.False(main.AutomaticTheme);
    }

    [Fact]
    public Task UndoRestoresTheExactEndAndDefaultsButNeverResurrectsAPreviousSession() =>
        PanelTestSession.RunAsync(async () =>
        {
            using var test = new AgentSessionsTests.Fixture();
            var main = test.Main;
            await main.SetCustomDurationAndStartAsync(47);
            var original = main.Session.EndsAt;
            var other = await test.Acquire(new { requestId = Guid.NewGuid(), mode = "timer", minutes = 60, display = true });
            await main.StartWithDurationCommand.ExecuteAsync(0);
            Assert.Null(main.Session.EndsAt);
            Assert.True(main.UndoTiming());
            Assert.Equal(original, main.Session.EndsAt);
            Assert.False(main.UndoTiming());
            Assert.Equal(47, main.LastTimerMinutes);
            Assert.Equal("1:00:00", main.TrayTimer);
            Assert.True(test.Native.Options.PreventDisplaySleep);
            Assert.Equal(0, test.Native.Releases);
            await main.SettingsWritten;
            Assert.Equal(47, AppSettings.Load(test.Path).DurationMinutes);
            main.ExtendSessionCommand.Execute(null);
            Assert.True(main.UndoTiming());
            Assert.Equal(original, main.Session.EndsAt);
            await main.StartWithDurationCommand.ExecuteAsync(15);
            await main.StopSessionCommand.ExecuteAsync(null);
            await main.StartWithDurationCommand.ExecuteAsync(5);
            Assert.False(main.UndoTiming());
            Assert.Equal("5:00", main.RemainingText);
            await main.StartWithDurationCommand.ExecuteAsync(0);
            test.Clock.Advance(6);
            Assert.False(main.UndoTiming());
            Assert.Null(main.Session.EndsAt);
            await test.Release(other);
            Assert.True(test.Native.Held);
            await main.CloseAsync();
        });

    [Fact]
    public Task CancellingAChangeNeverConfirmsTheSavedDefaultAsApplied() =>
        PanelTestSession.RunAsync(async () =>
        {
            using var test = new AgentSessionsTests.Fixture();
            var main = test.Main;
            main.AnimationsEnabled = false;
            main.HapticsEnabled = true;
            var taps = 0;
            var panel = new SessionPanel(main, () => { }, () => { }) { ConfirmAction = () => taps++ };
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            try
            {
                panel.AttachToTray(new PixelRect(450, 0, 80, 24), true);
                await main.StartWithDurationCommand.ExecuteAsync(15);
                test.Native.BeforeApply = token =>
                {
                    // The coordinator can re-apply the previous request during rollback.
                    test.Native.BeforeApply = null;
                    entered.TrySetResult();
                    token.WaitHandle.WaitOne(TimeSpan.FromSeconds(5));
                };
                panel.DisplaySwitch.IsChecked = true;
                await entered.Task.WaitAsync(limit.Token);
                Assert.True(panel.CancelSession.Focus(NavigationMethod.Tab));
                panel.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                panel.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                Assert.False(main.CanCancel);
                while (main.IsBusy)
                {
                    await Task.Delay(10, limit.Token);
                }
                Assert.False(main.HasSession);
                Assert.True(main.PreventDisplaySleep);
                Assert.False(main.EffectiveDisplay);
                Assert.Equal(0, taps);
            }
            finally
            {
                panel.Close();
                await main.CloseAsync();
            }
        });

    [Fact]
    public Task RejectedLidRestoreDoesNotConfirmTheUncheckedSwitch() =>
        PanelTestSession.RunAsync(async () =>
        {
            var directory = Directory.CreateTempSubdirectory("amp-lid-feedback-");
            var backend = new MacKeepAwakeServiceTests.FakePower { HelperInstalled = true };
            var clock = new AgentSessionsTests.ManualClock();
            var settings = new AppSettings(Path.Combine(directory.FullName, "settings.json"))
            {
                AllowClosedLid = true, HapticsEnabled = true, AnimationsEnabled = false,
            };
            using var main = new MainViewModel(new MacKeepAwakeService(backend, clock,
                new MacKeepAwakeServiceTests.MemoryJournal()), settings, clock);
            var taps = 0;
            var panel = new SessionPanel(main, () => { }, () => { }) { ConfirmAction = () => taps++ };
            try
            {
                panel.AttachToTray(new PixelRect(450, 0, 80, 24), true);
                await main.StartWithDurationCommand.ExecuteAsync(15);
                Assert.True(main.EffectiveLid);
                backend.WriteSleep = (_, _) => true; // Sleep is still disabled after the write.
                panel.LidSwitch.IsChecked = false;
                await WaitForCompletion(main);
                Assert.True(main.PendingLidRestore);
                Assert.False(main.EffectiveLid);
                Assert.Equal(0, taps);
            }
            finally
            {
                panel.Close();
                backend.WriteSleep = null;
                await main.CloseAsync();
                directory.Delete(recursive: true);
            }
        });

    [Fact]
    public Task KeyboardEditsCanBeCancelledAndFeedbackFollowsConfirmationOnly() =>
        PanelTestSession.RunAsync(async () =>
        {
            using var test = new AgentSessionsTests.Fixture();
            var main = test.Main;
            main.AnimationsEnabled = false;
            var taps = 0;
            var panel = new SessionPanel(main, () => { }, () => { }) { ConfirmAction = () => taps++ };
            try
            {
                panel.AttachToTray(new PixelRect(450, 0, 80, 24), true);
                await main.StartWithDurationCommand.ExecuteAsync(15);
                var end = main.Session.EndsAt;
                Assert.Equal(0, taps);
                main.HapticsEnabled = true;
                Activate(panel.RestartTimer);
                Activate(panel.CustomDuration);
                panel.TimeInput.Text = "80";
                Key(PhysicalKey.Escape);
                Assert.False(panel.TimeEditor.IsEffectivelyVisible);
                Assert.True(panel.RestartTimer.IsFocused);
                Assert.Equal(end, main.Session.EndsAt);
                Assert.Equal(0, taps);
                Activate(panel.SwitchDuration);
                Assert.Null(main.Session.EndsAt);
                Assert.Equal(1, taps);
                Activate(panel.UndoTime);
                Assert.Equal(end, main.Session.EndsAt);
                Assert.False(panel.UndoBar.IsVisible);
                Assert.True(panel.Compact.IsEffectivelyVisible);
                Assert.Equal(2, taps);
                test.Native.DenyLid = true;
                panel.LidSwitch.IsChecked = true;
                await WaitForCompletion(main);
                Assert.True(main.CanRetry);
                Assert.False(main.EffectiveLid);
                Assert.Equal(2, taps);
                panel.DisplaySwitch.IsChecked = true;
                await WaitForCompletion(main);
                Assert.True(main.EffectiveDisplay);
                Assert.True(main.CanRetry);
                Assert.Equal(3, taps);
                test.Native.RefuseDisplayRemoval = true;
                panel.DisplaySwitch.IsChecked = false;
                await WaitForCompletion(main);
                Assert.True(main.EffectiveDisplay);
                Assert.Equal(3, taps);
            }
            finally
            {
                panel.Close();
                await main.CloseAsync();
            }

            void Activate(Button button)
            {
                Dispatcher.UIThread.RunJobs();
                Assert.True(button.IsEffectivelyVisible && button.Focus(NavigationMethod.Tab), button.Name);
                Key(PhysicalKey.Enter);
            }

            void Key(PhysicalKey key)
            {
                panel.KeyPressQwerty(key, RawInputModifiers.None);
                panel.KeyReleaseQwerty(key, RawInputModifiers.None);
            }
        });

    private static async Task WaitForCompletion(MainViewModel main)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (main.IsBusy)
        {
            await Task.Delay(10, limit.Token);
        }
    }
}
