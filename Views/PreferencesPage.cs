using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using static AmphetamineNet.Services.Localization;

namespace AmphetamineNet.Views;

internal sealed partial class PreferencesPage : UserControl
{
    private enum Page
    {
        General,
        Controls,
        Status,
    }

    private readonly MainViewModel _main;
    private readonly DesktopPreferences _state;
    private readonly Action _quickChanged;
    private readonly Action _back;
    private bool _attached;
    private bool _refreshing;
    private Page _page;
    private int _revision;

    internal bool IsLanguagePickerOpen => SettingsBody.IsEffectivelyVisible && LanguagePicker.IsDropDownOpen;

    internal PreferencesPage(MainViewModel main, DesktopPreferences state, Action quickChanged,
        Action back, Action exit, Action<Control> transition)
    {
        _main = main;
        _state = state;
        _quickChanged = quickChanged;
        _back = back;
        InitializeComponent();
        SettingsTab.Click += (_, _) => Select(Page.General, SettingsBody);
        ControlsTab.Click += (_, _) => Select(Page.Controls, ControlsBody);
        StatusTab.Click += (_, _) => Select(Page.Status, StatusBody);
        Back.Click += (_, _) => back();
        LanguagePicker.ItemsSource = Languages;
        LanguagePicker.DisplayMemberBinding = new Binding(nameof(LanguageInfo.NativeName));
        LanguagePicker.SelectionChanged += (_, _) =>
        {
            if (!_refreshing && LanguagePicker.SelectedItem is LanguageInfo language)
            {
                main.Language = language.Code;
            }
        };
        SessionPanel.EnableRowTap(LoginRow, LoginSwitch);
        SessionPanel.EnableRowTap(StartRow, StartSwitch);
        SessionPanel.EnableRowTap(KeysRow, KeysSwitch);
        SessionPanel.EnableRowTap(McpRow, McpSwitch);
        SessionPanel.EnableRowTap(HapticsRow, HapticsSwitch);
        HapticsOptions.IsVisible = OperatingSystem.IsMacOS();
        LoginSwitch.IsCheckedChanged += (_, _) =>
        {
            if (!_refreshing)
            {
                _ = state.SetLoginAsync(LoginSwitch.IsChecked == true);
            }
        };
        StartSwitch.IsCheckedChanged += (_, _) =>
        {
            if (!_refreshing)
            {
                main.StartWithSession = StartSwitch.IsChecked == true;
            }
        };
        KeysSwitch.IsCheckedChanged += (_, _) =>
        {
            if (!_refreshing)
            {
                _ = state.SetShortcutsAsync(KeysSwitch.IsChecked == true);
            }
        };
        McpSwitch.IsCheckedChanged += (_, _) =>
        {
            if (!_refreshing)
            {
                main.EnableMcp = McpSwitch.IsChecked == true;
            }
        };
        HapticsSwitch.IsCheckedChanged += (_, _) =>
        {
            if (!_refreshing)
            {
                main.HapticsEnabled = HapticsSwitch.IsChecked == true;
            }
        };
        Configure.Click += (_, _) => _ = state.ConfigureAsync();
        Menu.Click += (_, _) => SetAction("menu");
        Toggle.Click += (_, _) => SetAction("toggle");
        Extend.Click += (_, _) => SetAction("extend");
        EnableChoiceNavigation(SettingsTab, ControlsTab, StatusTab);
        EnableChoiceNavigation(Menu, Toggle, Extend);
        Check.Click += (_, _) => _ = state.Update == null ? state.CheckAsync() : state.OpenReleaseAsync();
        Restore.Click += (_, _) => _ = ResolveAsync(state.Recovery == MacSleepRecoveryStatus.DecisionRequired ? true : null);
        Leave.Click += (_, _) => _ = ResolveAsync(false);
        Quit.Click += (_, _) => exit();

        void Select(Page page, Control body)
        {
            if (_page == page)
            {
                return;
            }
            LanguagePicker.IsDropDownOpen = false;
            _page = page;
            Refresh();
            transition(body);
            _ = ReadPageAsync();
        }
    }

    private async Task ResolveAsync(bool? restore)
    {
        await _state.RecoverAsync(restore);
        if (_state.Recovery == MacSleepRecoveryStatus.None)
        {
            _back();
        }
    }

    private void SetAction(string action)
    {
        _main.QuickAction = action;
        _quickChanged();
        Refresh();
    }

    internal void Attach()
    {
        _attached = true;
        _state.Changed += Refresh;
        _state.PowerChanged += RefreshPower;
        _main.MenuChanged += Refresh;
        _main.PreferencesChanged += Refresh;
        _main.AppearanceChanged += RefreshPower;
        _page = Page.General;
        Refresh();
        if (RecoveryBody.IsVisible)
        {
            FocusEntry(Quit);
        }
        else
        {
            FocusEntry(SettingsTab);
            _ = ReadPageAsync();
        }
    }

    private void FocusEntry(Button target)
    {
        if (!target.Focus(NavigationMethod.Tab))
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (target.IsEffectivelyVisible && !IsKeyboardFocusWithin)
                {
                    target.Focus(NavigationMethod.Tab);
                }
            }, DispatcherPriority.Loaded);
        }
    }

    private async Task ReadPageAsync()
    {
        var revision = ++_revision;
        if (_page != Page.General)
        {
            return;
        }
        while (_state.Busy)
        {
            await _state.Operation;
            if (revision != _revision)
            {
                return;
            }
        }
        await _state.ReadLoginAsync();
    }

    internal void Detach()
    {
        ++_revision;
        _attached = false;
        LanguagePicker.IsDropDownOpen = false;
        _state.MonitorPower(false);
        _state.Changed -= Refresh;
        _state.PowerChanged -= RefreshPower;
        _main.MenuChanged -= Refresh;
        _main.PreferencesChanged -= Refresh;
        _main.AppearanceChanged -= RefreshPower;
    }

    internal void Refresh()
    {
        _refreshing = true;
        try
        {
            var recovery = _state.Recovery != MacSleepRecoveryStatus.None;
            RecoveryBody.IsVisible = recovery;
            Navigation.IsVisible = !recovery;
            SettingsBody.IsVisible = !recovery && _page == Page.General;
            ControlsBody.IsVisible = !recovery && _page == Page.Controls;
            StatusBody.IsVisible = !recovery && _page == Page.Status;
            if (_attached)
            {
                _state.MonitorPower(StatusBody.IsVisible);
            }
            Failure.Text = _state.Error is { } key ? T(key) : _main.ErrorText;
            FailureBanner.IsVisible = !string.IsNullOrEmpty(Failure.Text);
            var feedback = _state.ShortcutFeedback;
            // Reuse the shortcut hint's space when the bindings wrap to a second line.
            KeysExplanation.IsVisible = feedback is null;
            ShowFeedback(ActionFeedback, ActionFeedbackText, ControlsBody.IsVisible ? feedback : null);
            ShowFeedback(PageFeedback, PageFeedbackText, ControlsBody.IsVisible ? null : feedback);
            if (recovery)
            {
                var decision = _state.Recovery == MacSleepRecoveryStatus.DecisionRequired;
                RecoveryText.Text = T(decision ? "recovery.explain" :
                    _state.Recovery == MacSleepRecoveryStatus.Interrupted ? "recovery.interrupted" : "recovery.unavailable");
                Restore.Content = T(decision ? "recovery.restore" : "panel.retry");
                Leave.Content = T("recovery.leave");
                Quit.Content = T("recovery.exit");
                Restore.IsEnabled = Leave.IsEnabled = !_state.Busy;
                return;
            }
            ShowChoice(SettingsTab, "prefs.general", _page == Page.General);
            ShowChoice(ControlsTab, "prefs.controls", _page == Page.Controls);
            ShowChoice(StatusTab, "prefs.status", _page == Page.Status);
            Back.Content = T("prefs.done");
            if (_page == Page.Status)
            {
                StatusTitle.Text = T("prefs.sessionStatus");
                var provider = OperatingSystem.IsMacOS() ? "macOS · IOKit"
                    : OperatingSystem.IsWindows() ? "Windows · Power Requests" : "Linux · logind / ScreenSaver";
                Provider.Text = string.Format(T("prefs.provider"), provider);
                Session.Text = SessionSummary();
                RefreshPower();
                UpdatesTitle.Text = T("prefs.updates");
                VersionText.Text = $"AmphetamineNet  {ReleaseCheck.Current}";
                CheckHint.Text = T(_state.Checked && _state.Update == null ? "prefs.current" : "prefs.manual");
                var checkLabel = _state.Update is { } version ? string.Format(T("prefs.available"), version) : T("prefs.update");
                Check.Content = _state.Busy && _state.Update is null ? "…" : checkLabel;
                AutomationProperties.SetName(Check, checkLabel);
                AutomationProperties.SetHelpText(Check, CheckHint.Text);
                Check.IsEnabled = !_state.Busy;
                return;
            }
            RefreshGeneral();
            RefreshControls();
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void RefreshGeneral()
    {
        StartupTitle.Text = T("prefs.startup");
        LoginHint.Text = T(_state switch
        {
            { LoginRead: false, Busy: true } => "prefs.loginReading",
            { LoginRead: false } => "prefs.loginUnknown",
            { LoginSupported: false } => OperatingSystem.IsMacOS() ? "prefs.loginMacUnavailable" : "prefs.unsupported",
            { Busy: true } => "prefs.settingsBusy",
            { LoginEnabled: true } => "prefs.loginHint",
            _ => "prefs.loginOff",
        });
        StartHint.Text = _main.StartWithSession
            ? string.Format(T("prefs.startHint"), FormatDuration(_main.SelectedDurationMinutes))
            : T("prefs.startOff");
        ShowSwitch(LoginTitle, LoginSwitch, "prefs.login", LoginHint.Text, _state.LoginEnabled);
        ShowSwitch(StartTitle, StartSwitch, "prefs.start", StartHint.Text, _main.StartWithSession);
        LoginSwitch.IsEnabled = !_state.Busy && _state.LoginRead && _state.LoginSupported;
        LanguageTitle.Text = T("menu.language");
        AutomationProperties.SetName(LanguagePicker, LanguageTitle.Text);
        LanguagePicker.SelectedItem = Languages.First(language => language.Code == _main.Language);
        McpHint.Text = T(_main.EnableMcp ? "prefs.mcpHint" : "prefs.mcpOff");
        ShowSwitch(McpTitle, McpSwitch, "prefs.mcp", McpHint.Text, _main.EnableMcp);
    }

    private void RefreshControls()
    {
        QuickTitle.Text = T("prefs.tray");
        var action = _main.QuickAction;
        ShowChoice(Menu, "prefs.menu", action == "menu");
        ShowChoice(Toggle, "prefs.toggle", action == "toggle");
        ShowChoice(Extend, "panel.extend", action == "extend", nameKey: "prefs.extend");
        var menuHelp = T("prefs.menuHint");
        var toggleHelp = T("prefs.toggleHint");
        var extendHelp = T("prefs.extendHint");
        AutomationProperties.SetHelpText(Menu, menuHelp);
        AutomationProperties.SetHelpText(Toggle, toggleHelp);
        AutomationProperties.SetHelpText(Extend, extendHelp);
        QuickOptions.IsVisible = _state.NativeMenuBar || !OperatingSystem.IsMacOS();
        var label = action switch
        {
            "toggle" => Toggle.Content,
            "extend" => Extend.Content,
            _ => Menu.Content,
        };
        QuickHint.Text = !QuickOptions.IsVisible ? T("prefs.quickMacUnavailable") :
            !_state.NativeMenuBar ? string.Format(T("prefs.quickHint"), label) :
            action == "menu" ? T("prefs.altMenuHint") : string.Format(T("prefs.altHint"), label);
        QuickActionHint.IsVisible = QuickOptions.IsVisible && action != "menu";
        QuickActionHint.Text = $"{(action == "extend" ? extendHelp : toggleHelp)} {T("prefs.quickFallback")}";

        KeysExplanation.Text = T(_state.Busy ? "prefs.settingsBusy" :
            _state.ShortcutsActive ? "prefs.keysHint" : "prefs.keysOff");
        KeysHint.Text = _state.ShortcutHint;
        ShortcutActionsHint.Text = $"{toggleHelp} {extendHelp}";
        ShortcutProblemText.Text = _state.ShortcutConflictBinding is { } binding
            ? $"{binding} · {T("prefs.keysConflict")}"
            : _state.ShortcutError is { } shortcutError ? T(shortcutError) : null;
        ShortcutProblem.IsVisible = ShortcutProblemText.Text is not null;
        KeysHint.IsVisible = ShortcutActionsHint.IsVisible = !ShortcutProblem.IsVisible;
        KeysSwitch.IsEnabled = Configure.IsEnabled = !_state.Busy;
        Configure.IsVisible = _state.CanConfigure;
        ShortcutBindings.IsVisible = KeysHint.IsVisible || Configure.IsVisible;
        Configure.Content = T("prefs.configure");
        AutomationProperties.SetHelpText(Configure, T("prefs.portal"));
        var shortcutDetail = ShortcutProblemText.Text ?? $"{KeysHint.Text} {ShortcutActionsHint.Text}";
        ShowSwitch(KeysTitle, KeysSwitch, "prefs.keys", $"{KeysExplanation.Text} {shortcutDetail}", _state.ShortcutsActive);

        if (HapticsOptions.IsVisible)
        {
            HapticsHint.Text = T("prefs.hapticsHint");
            ShowSwitch(HapticsTitle, HapticsSwitch, "prefs.haptics", HapticsHint.Text, _main.HapticsEnabled);
        }
    }

    private string SessionSummary()
    {
        if (!_main.HasAgentJobs)
        {
            return _main.StatusText + Environment.NewLine + _main.DetailText;
        }
        var summary = _main.AgentSummary;
        if (_main.HasSession || _main.IsBusy || _main.CanRetry)
        {
            return summary + Environment.NewLine + T("agents.manual") + " · " + _main.StatusText;
        }
        var protection = _main.AgentProtectionText;
        return summary == protection ? summary : summary + Environment.NewLine + protection;
    }

    private void RefreshPower()
    {
        if (!_attached || !StatusBody.IsVisible)
        {
            return;
        }
        var motion = _main.MotionEnabled;
        var text = T(_state.OnMains switch
        {
            true => "prefs.mains",
            false => motion ? "prefs.saver" : "prefs.battery",
            null => "prefs.unknown"
        });
        if (Power.Text != text)
        {
            Power.Text = text;
        }
        MotionStatus.Text = motion ? null : T("prefs.still");
        MotionStatus.IsVisible = !motion;
    }

    private static void ShowFeedback(Border banner, TextBlock message, string? key)
    {
        banner.IsVisible = key is not null;
        if (key is null)
        {
            return;
        }
        var success = key == "prefs.shortcutExtended";
        message.Text = T(key);
        message.Classes.Set("warning", !success);
        banner.Classes.Set("warning", !success);
        banner.Classes.Set("preference-success", success);
    }

    private static void ShowSwitch(TextBlock label, ToggleSwitch toggle, string key, string help, bool value)
    {
        label.Text = T(key);
        AutomationProperties.SetName(toggle, label.Text);
        AutomationProperties.SetHelpText(toggle, help);
        toggle.IsChecked = value;
    }

    private static void ShowChoice(ChoiceButton button, string key, bool selected, string? nameKey = null)
    {
        var label = T(key);
        button.Content = label;
        AutomationProperties.SetName(button, nameKey is null ? label : $"{label} · {T(nameKey)}");
        button.Classes.Set("current", selected);
        button.SetSelection(selected);
    }

    private static void EnableChoiceNavigation(params Button[] choices)
    {
        for (var index = 0; index < choices.Length; index++)
        {
            var position = index;
            var choice = choices[position];
            choice.KeyDown += (_, e) =>
            {
                if (e.KeyModifiers != KeyModifiers.None || e.Key is not (Key.Left or Key.Right or Key.Home or Key.End))
                {
                    return;
                }
                var direction = (e.Key == Key.Right) != (choice.FlowDirection == FlowDirection.RightToLeft) ? 1 : -1;
                var next = e.Key switch
                {
                    Key.Home => 0,
                    Key.End => choices.Length - 1,
                    _ => (position + direction + choices.Length) % choices.Length,
                };
                e.Handled = choices[next].Focus(NavigationMethod.Directional);
            };
        }
    }
}
