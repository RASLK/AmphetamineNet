using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using static AmphetamineNet.Services.Localization;

namespace AmphetamineNet.Views;

internal sealed partial class PreferencesPage : UserControl
{
    private readonly MainViewModel _main;
    private readonly DesktopPreferences _state;
    private readonly Action _quickChanged;
    private readonly Action _back;
    private bool _attached;
    private bool _refreshing;
    private bool _status;
    private int _revision;

    internal PreferencesPage(MainViewModel main, DesktopPreferences state, Action quickChanged,
        Action back, Action exit, Action<Control> transition)
    {
        _main = main;
        _state = state;
        _quickChanged = quickChanged;
        _back = back;
        InitializeComponent();
        SettingsTab.Click += (_, _) => Select(false);
        StatusTab.Click += (_, _) => Select(true);
        Back.Click += (_, _) => back();
        SessionPanel.EnableRowTap(LoginRow, LoginSwitch);
        SessionPanel.EnableRowTap(StartRow, StartSwitch);
        SessionPanel.EnableRowTap(KeysRow, KeysSwitch);
        SessionPanel.EnableRowTap(McpRow, McpSwitch);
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
        Configure.Click += (_, _) => _ = state.ConfigureAsync();
        Menu.Click += (_, _) => SetAction("menu");
        Toggle.Click += (_, _) => SetAction("toggle");
        Extend.Click += (_, _) => SetAction("extend");
        Check.Click += (_, _) => _ = state.Update == null ? state.CheckAsync() : state.OpenReleaseAsync();
        Restore.Click += (_, _) => _ = ResolveAsync(state.Recovery == MacSleepRecoveryStatus.DecisionRequired ? true : null);
        Leave.Click += (_, _) => _ = ResolveAsync(false);
        Quit.Click += (_, _) => exit();

        void Select(bool status)
        {
            if (_status == status)
            {
                return;
            }
            _status = status;
            Refresh();
            transition(status ? StatusBody : SettingsBody);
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
        _status = false;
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
        if (!target.Focus())
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (target.IsEffectivelyVisible && !IsKeyboardFocusWithin)
                {
                    target.Focus();
                }
            }, DispatcherPriority.Loaded);
        }
    }

    private async Task ReadPageAsync()
    {
        var revision = ++_revision;
        if (_status)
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
            SettingsBody.IsVisible = !recovery && !_status;
            StatusBody.IsVisible = !recovery && _status;
            if (_attached)
            {
                _state.MonitorPower(StatusBody.IsVisible);
            }
            Failure.Text = _state.Error is { } key ? T(key) : _main.ErrorText;
            FailureBanner.IsVisible = !string.IsNullOrEmpty(Failure.Text);
            var feedback = _state.ShortcutFeedback;
            // Reuse the shortcut hint's space when the bindings wrap to a second line.
            KeysExplanation.IsVisible = feedback is null;
            ShowFeedback(ActionFeedback, ActionFeedbackText, SettingsBody.IsVisible ? feedback : null);
            ShowFeedback(PageFeedback, PageFeedbackText, SettingsBody.IsVisible ? null : feedback);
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
            ShowChoice(SettingsTab, "prefs.title", !_status);
            ShowChoice(StatusTab, "prefs.status", _status);
            Back.Content = T("prefs.done");
            if (_status)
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
                Check.Content = _state.Update is { } version ? string.Format(T("prefs.available"), version)
                    : _state.Busy ? "…" : T("prefs.update");
                Check.IsEnabled = !_state.Busy;
                return;
            }
            StartupTitle.Text = T("prefs.startup");
            LoginHint.Text = T(!_state.LoginRead ? _state.Busy ? "prefs.loginReading" : "prefs.loginUnknown" :
                !_state.LoginSupported ? "prefs.unsupported" : _state.LoginEnabled ? "prefs.loginHint" : "prefs.loginOff");
            StartHint.Text = _main.StartWithSession
                ? string.Format(T("prefs.startHint"), FormatDuration(_main.SelectedDurationMinutes))
                : T("prefs.startOff");
            KeysExplanation.Text = T(_state.ShortcutsActive ? "prefs.keysHint" : "prefs.keysOff");
            ShowSwitch(LoginTitle, LoginSwitch, "prefs.login", LoginHint.Text, _state.LoginEnabled);
            ShowSwitch(StartTitle, StartSwitch, "prefs.start", StartHint.Text, _main.StartWithSession);
            ShowSwitch(KeysTitle, KeysSwitch, "prefs.keys", KeysExplanation.Text, _state.ShortcutsActive);
            McpHint.Text = T(_main.EnableMcp ? "prefs.mcpHint" : "prefs.mcpOff");
            ShowSwitch(McpTitle, McpSwitch, "prefs.mcp", McpHint.Text, _main.EnableMcp);
            LoginSwitch.IsEnabled = !_state.Busy && _state.LoginRead && _state.LoginSupported;
            KeysHint.Text = _state.ShortcutHint;
            ShortcutProblemText.Text = _state.ShortcutError is { } shortcutError ? T(shortcutError) : null;
            if (_state.ShortcutConflictBinding is { } binding)
            {
                ShortcutProblemText.Text = $"{binding} · {T("prefs.keysConflict")}";
            }
            ShortcutProblem.IsVisible = ShortcutProblemText.Text is not null;
            KeysHint.IsVisible = !ShortcutProblem.IsVisible;
            KeysSwitch.IsEnabled = Configure.IsEnabled = !_state.Busy;
            Configure.IsVisible = _state.CanConfigure;
            ShortcutBindings.IsVisible = KeysHint.IsVisible || Configure.IsVisible;
            Configure.Content = T("prefs.configure");
            QuickOptions.IsVisible = _state.NativeMenuBar || !OperatingSystem.IsMacOS();
            QuickTitle.Text = T("prefs.tray");
            ShowChoice(Menu, "prefs.menu", _main.QuickAction == "menu");
            ShowChoice(Toggle, "prefs.toggle", _main.QuickAction == "toggle");
            ShowChoice(Extend, "panel.extend", _main.QuickAction == "extend");
            if (_state.NativeMenuBar)
            {
                QuickHint.Text = _main.QuickAction == "menu" ? T("prefs.altMenuHint") :
                    string.Format(T("prefs.altHint"), _main.QuickAction == "toggle" ? Toggle.Content : Extend.Content);
            }
            else
            {
                var hint = T(_main.QuickAction switch
                {
                    "toggle" => "prefs.toggleHint",
                    "extend" => "prefs.extendHint",
                    _ => "prefs.menuHint",
                });
                QuickHint.Text = string.Format(T("prefs.quickHint"), hint);
            }
        }
        finally
        {
            _refreshing = false;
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

    private static void ShowChoice(Button button, string key, bool selected)
    {
        button.Content = T(key);
        button.Classes.Set("current", selected);
        AutomationProperties.SetItemStatus(button, selected ? T("theme.selected") : string.Empty);
    }
}
