using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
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
            Click(page, "Extend");
            Assert.Equal("extend", main.QuickAction);
            Assert.False(main.RunShortcut(true));
            Assert.True(main.RunShortcut(false));
            await WaitFor(() => main.IsSessionActive && !main.IsBusy);
            Assert.True(main.RunShortcut(true));
            await WaitFor(() => !main.IsBusy);
            Assert.True(main.RemainingText.StartsWith("29") || main.RemainingText.StartsWith("30"));
            Click(page, "StatusTab");
            await WaitFor(() => !state.Busy);
            Assert.Contains(main.StatusText, page.Session.Text);
            Assert.Equal(Localization.T("prefs.saver"), page.Power.Text);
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

    private static Task WithPanel(bool pending, Func<SessionPanel, MainViewModel, DesktopPreferences, string, FakePower, Task> test, bool interrupted = false) =>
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
            using var main = new MainViewModel(provider, new AppSettings(path)
            {
                Language = "ru", Theme = "newyear", StartWithSession = pending, DurationMinutes = 15,
            }) { ReadPower = () => false };
            main.BlockStartup(true);
            var login = LoginStartup.ForLinux(dir.FullName, null, Path.Combine(dir.FullName, "AmphetamineNet"));
            await using var state = new DesktopPreferences(main, provider, true, () => { }, login);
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
                await main.CloseAsync().WaitAsync(TimeSpan.FromSeconds(8));
                dir.Delete(true);
            }
        });
}
