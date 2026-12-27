using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using static AmphetamineNet.Tests.GlobalShortcutsTests;
using static AmphetamineNet.Tests.MacKeepAwakeServiceTests;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class PreferencesUxTests
{
    [Theory]
    [InlineData("en", 1)]
    [InlineData("ru", 2)]
    [InlineData("ar", 1)]
    public Task SettingsAndStatusFitAndRemainKeyboardAccessible(string language, double scale) =>
        WithPanel(language, scale, async (panel, main, preferences, _, _) =>
        {
            var settings = panel.PreferencesButton;
            Dispatcher.UIThread.RunJobs();
            Assert.Single(panel.AppearanceText.TextLayout.TextLines);
            Assert.Single(panel.PreferencesText.TextLayout.TextLines);
            Assert.Equal(Localization.T("prefs.title"), panel.PreferencesText.Text);
            Assert.Equal(panel.PreferencesText.Text, AutomationProperties.GetName(settings));
            Assert.True(settings.Focus(NavigationMethod.Tab));
            Key(panel, PhysicalKey.Enter);
            var page = Assert.IsType<PreferencesPage>(panel.PreferencesHost.Content);
            await preferences.Operation;
            Assert.True(page.SettingsTab.IsFocused);
            Assert.Equal(Localization.T("prefs.startOff"), page.StartHint.Text);
            Assert.Equal(Localization.T("prefs.mcpOff"), page.McpHint.Text);
            AssertPageFits(panel, page, $"{language}/off");
            page.StartSwitch.IsChecked = true;
            Assert.True(main.StartWithSession);
            Assert.Equal(string.Format(Localization.T("prefs.startHint"), Localization.FormatDuration(30)), page.StartHint.Text);
            Assert.Equal(page.StartHint.Text, AutomationProperties.GetHelpText(page.StartSwitch));
            AssertPageFits(panel, page, $"{language}/on");
            page.StartSwitch.IsChecked = false;
            Assert.Equal(Localization.T("prefs.startOff"), page.StartHint.Text);
            Assert.True(page.McpSwitch.Focus(NavigationMethod.Tab));
            Key(panel, PhysicalKey.Space);
            Assert.True(main.EnableMcp);
            Assert.True(page.McpSwitch.IsChecked);
            Assert.Equal(Localization.T("prefs.mcpHint"), page.McpHint.Text);
            Assert.Equal(page.McpHint.Text, AutomationProperties.GetHelpText(page.McpSwitch));

            Assert.True(page.ControlsTab.Focus(NavigationMethod.Tab));
            Key(panel, PhysicalKey.Enter);
            Assert.True(page.ControlsBody.IsEffectivelyVisible);
            Assert.False(page.SettingsBody.IsEffectivelyVisible);
            Assert.Equal(Localization.T("prefs.keysOff"), page.KeysExplanation.Text);
            Assert.Equal(Localization.T("prefs.altMenuHint"), page.QuickHint.Text);
            Assert.False(page.QuickActionHint.IsEffectivelyVisible);
            foreach (var action in new[] { page.Toggle, page.Extend })
            {
                Assert.True(action.Focus(NavigationMethod.Tab));
                Key(panel, PhysicalKey.Enter);
                Assert.Contains("⌥ Option", page.QuickHint.Text);
                Assert.Contains("Ctrl", page.QuickHint.Text);
                Assert.Contains(Assert.IsType<string>(action.Content), page.QuickHint.Text);
                Assert.Contains(Localization.T("prefs.quickFallback"), page.QuickActionHint.Text);
                Assert.Contains(AutomationProperties.GetHelpText(action)!, page.QuickActionHint.Text);
                AssertPageFits(panel, page, $"{language}/{main.QuickAction}");
            }
            Assert.True(page.Menu.Focus(NavigationMethod.Tab));
            Key(panel, PhysicalKey.Enter);
            Assert.Equal(Localization.T("prefs.altMenuHint"), page.QuickHint.Text);
            Assert.True(page.SettingsTab.Focus(NavigationMethod.Tab));
            Key(panel, PhysicalKey.Enter);
            await preferences.Operation;
            foreach (var theme in Appearance.Themes)
            {
                main.Theme = theme;
                AssertPageFits(panel, page, $"{language}/{theme}/settings");
                var offTrack = page.StartSwitch.GetVisualDescendants().OfType<Border>().Single(x => x.Name == "OuterBorder");
                Assert.Equal(1, offTrack.Opacity);
                Assert.NotEqual(Colors.Transparent, Assert.IsAssignableFrom<ISolidColorBrush>(offTrack.BorderBrush).Color);
            }
            Assert.True(page.StatusTab.Focus(NavigationMethod.Tab));
            Key(panel, PhysicalKey.Enter);
            await preferences.Operation;
            Assert.True(page.StatusBody.IsEffectivelyVisible);
            Assert.False(page.SettingsBody.IsEffectivelyVisible);
            Assert.False(preferences.Checked);
            var check = ControlAutomationPeer.CreatePeerForElement(page.Check);
            Assert.Equal(Localization.T("prefs.update"), check.GetName());
            Assert.Equal(page.CheckHint.Text, check.GetHelpText());
            foreach (var theme in Appearance.Themes)
            {
                main.Theme = theme;
                AssertPageFits(panel, page, $"{language}/{theme}/status");
            }
            Key(panel, PhysicalKey.Escape);
            Assert.True(settings.IsFocused);
            Assert.False(panel.PreferencesHost.IsVisible);
        });

    [Theory]
    [InlineData("en", PhysicalKey.ArrowRight, PhysicalKey.ArrowLeft)]
    [InlineData("ar", PhysicalKey.ArrowLeft, PhysicalKey.ArrowRight)]
    public Task KeyNavigationKeepsFocusAndSelectionDistinct(string language, PhysicalKey next, PhysicalKey previous) =>
        WithPanel(language, 1, async (panel, main, preferences, _, _) =>
        {
            panel.OpenPreferences();
            var page = Assert.IsType<PreferencesPage>(panel.PreferencesHost.Content);
            await preferences.Operation;
            Dispatcher.UIThread.RunJobs();

            Assert.True(page.SettingsTab.IsFocused);
            Assert.Equal(2, Presenter(page.SettingsTab).BorderThickness.Left);
            AssertChoice(page.SettingsTab, true);
            AssertChoice(page.ControlsTab, false);
            AssertChoice(page.StatusTab, false);
            Key(panel, next);
            Assert.True(page.ControlsTab.IsFocused);
            Assert.Equal(2, Presenter(page.ControlsTab).BorderThickness.Left);
            Assert.True(page.SettingsBody.IsEffectivelyVisible);
            Key(panel, PhysicalKey.End);
            Assert.True(page.StatusTab.IsFocused);
            Key(panel, PhysicalKey.Enter);
            AssertChoice(page.SettingsTab, false);
            AssertChoice(page.StatusTab, true);
            Key(panel, PhysicalKey.Tab);
            Assert.True(page.Back.IsFocused);
            Key(panel, PhysicalKey.Tab);
            Assert.True(page.Check.IsFocused);
            Key(panel, PhysicalKey.Tab, RawInputModifiers.Shift);
            Assert.True(page.Back.IsFocused);
            Key(panel, PhysicalKey.Tab, RawInputModifiers.Shift);
            Assert.True(page.StatusTab.IsFocused);
            Key(panel, previous);
            Key(panel, PhysicalKey.Enter);
            await preferences.Operation;
            AssertChoice(page.ControlsTab, true);
            Assert.True(page.ControlsBody.IsEffectivelyVisible);

            Assert.True(page.Menu.Focus(NavigationMethod.Tab));
            Key(panel, next);
            Assert.True(page.Toggle.IsFocused);
            Assert.Equal("menu", main.QuickAction);
            AssertChoice(page.Menu, true);
            Key(panel, PhysicalKey.End);
            Assert.True(page.Extend.IsFocused);
            var extend = ControlAutomationPeer.CreatePeerForElement(page.Extend);
            Assert.StartsWith(Assert.IsType<string>(page.Extend.Content), extend.GetName());
            Assert.Contains(Localization.T("prefs.extend"), extend.GetName());
            Assert.Equal(Localization.T("prefs.extendHint"), extend.GetHelpText());
            Key(panel, PhysicalKey.Space);
            Assert.Equal("extend", main.QuickAction);
            AssertChoice(page.Extend, true);
            AssertChoice(page.Menu, false);
            Key(panel, PhysicalKey.Home);
            Assert.True(page.Menu.IsFocused);
            Key(panel, previous);
            Assert.True(page.Extend.IsFocused);
        });

    [Fact]
    public Task ConflictAndUnavailableActionAreVisibleBesideTheShortcutSettings() =>
        WithPanel("ru", 2, async (panel, main, preferences, shortcuts, shown) =>
        {
            panel.OpenPreferences();
            var page = Assert.IsType<PreferencesPage>(panel.PreferencesHost.Content);
            await preferences.Operation;
            Dispatcher.UIThread.RunJobs();
            Assert.True(page.ControlsTab.Focus(NavigationMethod.Tab));
            Key(panel, PhysicalKey.Enter);
            main.QuickAction = "toggle";
            shortcuts.FailExtend = true;
            page.KeysSwitch.IsChecked = true;
            await preferences.Operation;
            Assert.False(page.KeysSwitch.IsChecked);
            Assert.True(page.ShortcutProblem.IsEffectivelyVisible);
            Assert.False(page.ShortcutBindings.IsEffectivelyVisible);
            Assert.Contains(Localization.T("prefs.keysConflict"), page.ShortcutProblemText.Text);
            Assert.Contains("E/У", page.ShortcutProblemText.Text);
            var shortcutSwitch = ControlAutomationPeer.CreatePeerForElement(page.KeysSwitch);
            Assert.Contains(Assert.IsType<string>(page.ShortcutProblemText.Text), shortcutSwitch.GetHelpText());
            AssertPageFits(panel, page, "ru/conflicting shortcut");

            shortcuts.FailExtend = false;
            page.KeysSwitch.IsChecked = true;
            await preferences.Operation;
            Assert.True(page.KeysSwitch.IsChecked);
            Assert.False(page.ShortcutProblem.IsEffectivelyVisible);
            Assert.True(page.KeysHint.IsEffectivelyVisible);
            Assert.Contains(page.KeysHint.Text!, shortcutSwitch.GetHelpText());
            shortcuts.Activate(GlobalShortcut.Extend);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(1, shown());
            Assert.False(main.HasSession);
            Assert.True(page.ActionFeedback.IsEffectivelyVisible);
            Assert.Equal(Localization.T("prefs.shortcutNoTimer"), page.ActionFeedbackText.Text);
            AssertPageFits(panel, page, "ru/no timer");
            Assert.False(page.KeysExplanation.IsEffectivelyVisible);
            Assert.True(page.KeysHint.IsEffectivelyVisible);
            page.KeysHint.Text = string.Format(Localization.T("prefs.bindings"), "Ctrl+Alt+Shift+A/Ф", "Ctrl+Alt+Shift+E/У");
            AssertPageFits(panel, page, "ru/long bindings with feedback");

            Assert.True(page.StatusTab.Focus(NavigationMethod.Tab));
            Key(panel, PhysicalKey.Enter);
            await preferences.Operation;
            shortcuts.Activate(GlobalShortcut.Extend);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(2, shown());
            Assert.True(page.StatusBody.IsEffectivelyVisible);
            Assert.True(page.PageFeedback.IsEffectivelyVisible);
            Assert.Equal(Localization.T("prefs.shortcutNoTimer"), page.PageFeedbackText.Text);
            AssertPageFits(panel, page, "ru/status with feedback");

            Assert.True(page.ControlsTab.Focus(NavigationMethod.Tab));
            Key(panel, PhysicalKey.Enter);
            await preferences.Operation;
            page.KeysSwitch.IsChecked = false;
            await preferences.Operation;
            Assert.True(page.KeysExplanation.IsEffectivelyVisible);
            Assert.False(page.ActionFeedback.IsEffectivelyVisible);
            Assert.False(page.PageFeedback.IsEffectivelyVisible);
        });

    [Fact]
    public Task LanguagePickerIsReachableAndKeepsSettingsOpenWhileEditing() =>
        WithPanel("en", 2, async (panel, main, preferences, _, _) =>
        {
            panel.OpenPreferences();
            var page = Assert.IsType<PreferencesPage>(panel.PreferencesHost.Content);
            await preferences.Operation;
            Dispatcher.UIThread.RunJobs();
            Assert.True(page.StartSwitch.Focus(NavigationMethod.Tab));
            Key(panel, PhysicalKey.Tab);
            Assert.True(page.LanguagePicker.IsFocused);
            var languagePicker = ControlAutomationPeer.CreatePeerForElement(page.LanguagePicker);
            Assert.Equal(Localization.T("menu.language"), languagePicker.GetName());
            Key(panel, PhysicalKey.ArrowDown, RawInputModifiers.Alt);
            Assert.True(page.IsLanguagePickerOpen);
            Key(panel, PhysicalKey.Escape);
            Assert.False(page.IsLanguagePickerOpen);
            Assert.True(page.SettingsBody.IsEffectivelyVisible);

            page.LanguagePicker.SelectedItem = Localization.Languages.Single(language => language.Code == "ar");
            Assert.Equal("ar", main.Language);
            Assert.Equal(FlowDirection.RightToLeft, page.FlowDirection);
            Assert.Equal(Localization.T("menu.language"), languagePicker.GetName());
            Assert.Equal(Localization.T("prefs.general"), AutomationProperties.GetName(page.SettingsTab));
            AssertPageFits(panel, page, "language changed to RTL");
            Key(panel, PhysicalKey.Escape);
            Assert.True(panel.PreferencesButton.IsFocused);

            panel.OpenPreferences();
            Assert.Equal("ar", Assert.IsType<Localization.LanguageInfo>(page.LanguagePicker.SelectedItem).Code);
            Assert.True(page.SettingsBody.IsEffectivelyVisible);
        });

    [Fact]
    public Task ControlAvailabilityAndHapticsFollowThePlatform() =>
        WithPanel("en", 1, async (panel, main, preferences, _, _) =>
        {
            panel.OpenPreferences();
            var page = Assert.IsType<PreferencesPage>(panel.PreferencesHost.Content);
            await preferences.Operation;
            Dispatcher.UIThread.RunJobs();
            Assert.False(page.LoginSwitch.IsEnabled);
            Assert.Equal(Localization.T(OperatingSystem.IsMacOS() ? "prefs.loginMacUnavailable" : "prefs.unsupported"),
                AutomationProperties.GetHelpText(page.LoginSwitch));
            Assert.True(page.ControlsTab.Focus(NavigationMethod.Tab));
            Key(panel, PhysicalKey.Enter);
            Assert.Equal(OperatingSystem.IsMacOS(), page.HapticsOptions.IsEffectivelyVisible);
            Assert.Equal(!OperatingSystem.IsMacOS(), page.QuickOptions.IsEffectivelyVisible);
            if (OperatingSystem.IsMacOS())
            {
                Assert.Equal(Localization.T("prefs.quickMacUnavailable"), page.QuickHint.Text);
                var before = main.HapticsEnabled;
                var peer = ControlAutomationPeer.CreatePeerForElement(page.HapticsSwitch);
                Assert.Equal(Localization.T("prefs.haptics"), peer.GetName());
                Assert.Equal(Localization.T("prefs.hapticsHint"), peer.GetHelpText());
                Assert.True(page.HapticsSwitch.Focus(NavigationMethod.Tab));
                Key(panel, PhysicalKey.Space);
                Assert.Equal(!before, main.HapticsEnabled);
                Assert.Equal(!before, page.HapticsSwitch.IsChecked);
                await main.SettingsWritten;
            }
            AssertPageFits(panel, page, "controls without native menu bar");
        }, nativeMenuBar: false);

    private static ContentPresenter Presenter(Button button) =>
        button.GetVisualDescendants().OfType<ContentPresenter>().Single(p => p.Name == "PART_ContentPresenter");

    private static void AssertChoice(Button button, bool selected)
    {
        var label = Assert.IsType<TextBlock>(Presenter(button).Child);
        Assert.Equal(selected, label.TextDecorations?.Count > 0);
        var peer = ControlAutomationPeer.CreatePeerForElement(button);
        Assert.Equal(selected, Assert.IsAssignableFrom<ISelectionItemProvider>(peer).IsSelected);
        Assert.Equal(selected ? Localization.T("theme.selected") : string.Empty,
            ControlAutomationPeer.CreatePeerForElement(button).GetItemStatus());
    }

    private static void AssertPageFits(SessionPanel panel, PreferencesPage page, string scenario)
    {
        Dispatcher.UIThread.RunJobs();
        var surface = panel.Surface;
        Assert.True(surface.Extent.Height <= 600 && surface.Extent.Height <= surface.Viewport.Height + 0.5,
            $"{scenario}: extent {surface.Extent.Height:0.##}; viewport {surface.Viewport.Height:0.##}.");
        foreach (var text in page.GetVisualDescendants().OfType<TextBlock>()
                     .Where(text => text.IsEffectivelyVisible && !string.IsNullOrEmpty(text.Text)))
        {
            Assert.True(text.TextLayout.Width <= text.Bounds.Width + 1 && text.TextLayout.Height <= text.Bounds.Height + 1,
                $"{scenario}: visual bounds for {text.Name ?? text.Text}.");
        }
    }

    private static void Key(SessionPanel panel, PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        panel.KeyPressQwerty(key, modifiers);
        panel.KeyReleaseQwerty(key, modifiers);
        Dispatcher.UIThread.RunJobs();
    }

    private static Task WithPanel(string language, double scale,
        Func<SessionPanel, MainViewModel, DesktopPreferences, FakeRegistration, Func<int>, Task> test,
        bool nativeMenuBar = true) =>
        PanelTestSession.RunAsync(async () =>
        {
            var path = Path.Combine(Path.GetTempPath(), $"amphetamine-preferences-{Guid.NewGuid():N}.json");
            using var main = new MainViewModel(new MacKeepAwakeService(new FakePower(), TimeProvider.System, new MemoryJournal()),
                new AppSettings(path) { Language = language, Theme = "newyear", AnimationsEnabled = false, DurationMinutes = 30 })
            {
                ReadPower = () => true,
            };
            var shortcuts = new FakeRegistration();
            var shown = 0;
            var login = LoginStartup.ForLinux(Path.GetTempPath(), null, null);
            SessionPanel? panel = null;
            await using var preferences = new DesktopPreferences(main, null, nativeMenuBar, () =>
            {
                shown++;
                Assert.NotNull(panel);
                if (!panel.TryActivatePreferenceFeedback())
                {
                    panel.SetCompact(false);
                }
            }, login, shortcuts.Connect);
            panel = new SessionPanel(main, () => { }, () => { }) { Preferences = preferences };
            try
            {
                panel.AttachToTray(new PixelRect(450, 0, 22, 24), menuBarTimer: true);
                panel.MaxHeight = 600 + panel.Shell.Margin.Top + panel.Shell.Margin.Bottom;
                panel.SetRenderScaling(scale);
                await test(panel, main, preferences, shortcuts, () => shown);
            }
            finally
            {
                panel.Close();
                await main.CloseAsync().WaitAsync(TimeSpan.FromSeconds(8));
                File.Delete(path);
            }
        });
}
