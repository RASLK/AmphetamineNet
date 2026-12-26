using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using Avalonia.Automation;
using Avalonia.Controls;
using static AmphetamineNet.Services.Localization;

namespace AmphetamineNet.Views;

internal sealed partial class PreferencesPage : UserControl
{
    private readonly MainViewModel _main;
    private readonly DesktopPreferences _state;
    private readonly Action _quickChanged;
    private readonly Action _back;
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
        _state.Changed += Refresh;
        _main.MenuChanged += Refresh;
        _main.PreferencesChanged += Refresh;
        _status = false;
        Refresh();
        if (RecoveryBody.IsVisible)
        {
            Quit.Focus();
        }
        else
        {
            SettingsTab.Focus();
            _ = ReadPageAsync();
        }
    }

    private async Task ReadPageAsync()
    {
        var revision = ++_revision;
        while (_state.Busy)
        {
            await _state.Operation;
            if (revision != _revision)
            {
                return;
            }
        }
        await (_status ? _state.ReadPowerAsync() : _state.ReadLoginAsync());
    }

    internal void Detach()
    {
        ++_revision;
        _state.Changed -= Refresh;
        _main.MenuChanged -= Refresh;
        _main.PreferencesChanged -= Refresh;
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
            Failure.Text = _state.Error is { } key ? T(key) : _main.ErrorText;
            Failure.IsVisible = !string.IsNullOrEmpty(Failure.Text);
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
            SettingsTab.Content = T("prefs.title");
            StatusTab.Content = T("prefs.status");
            SettingsTab.Classes.Set("current", !_status);
            StatusTab.Classes.Set("current", _status);
            Back.Content = T("prefs.done");
            if (_status)
            {
                Provider.Text = OperatingSystem.IsMacOS() ? "macOS · IOKit"
                    : OperatingSystem.IsWindows() ? "Windows · Power Requests" : "Linux · logind / ScreenSaver";
                Session.Text = _main.StatusText + Environment.NewLine + _main.DetailText;
                Power.Text = _state.Motion is { } motion ? T(motion) : "…";
                VersionText.Text = $"AmphetamineNet  {ReleaseCheck.Current}";
                CheckHint.Text = T(_state.Checked && _state.Update == null ? "prefs.current" : "prefs.manual");
                Check.Content = _state.Update is { } version ? string.Format(T("prefs.available"), version)
                    : _state.Busy ? "…" : T("prefs.update");
                Check.IsEnabled = !_state.Busy;
                return;
            }
            ShowSwitch(LoginTitle, LoginSwitch, "prefs.login", _state.LoginEnabled);
            ShowSwitch(StartTitle, StartSwitch, "prefs.start", _main.StartWithSession);
            ShowSwitch(KeysTitle, KeysSwitch, "prefs.keys", _state.ShortcutsActive);
            LoginSwitch.IsEnabled = !_state.Busy && _state.LoginRead && _state.LoginSupported;
            LoginHint.Text = T("prefs.unsupported");
            LoginHint.IsVisible = !_state.Busy && !_state.LoginSupported;
            KeysHint.Text = _main.GlobalShortcutsEnabled && !_state.ShortcutsActive && !_state.Busy
                ? T("prefs.keysError") : _state.ShortcutHint;
            KeysSwitch.IsEnabled = Configure.IsEnabled = !_state.Busy;
            Configure.IsVisible = _state.CanConfigure;
            Configure.Content = T("prefs.configure");
            QuickOptions.IsVisible = _state.NativeMenuBar || !OperatingSystem.IsMacOS();
            QuickTitle.Text = T(_state.NativeMenuBar ? "prefs.alt" : "prefs.quick");
            Menu.Content = T("prefs.menu");
            Toggle.Content = T("prefs.toggle");
            Extend.Content = T("panel.extend");
            Menu.Classes.Set("current", _main.QuickAction == "menu");
            Toggle.Classes.Set("current", _main.QuickAction == "toggle");
            Extend.Classes.Set("current", _main.QuickAction == "extend");
        }
        finally
        {
            _refreshing = false;
        }
    }

    private static void ShowSwitch(TextBlock label, ToggleSwitch toggle, string key, bool value)
    {
        label.Text = T(key);
        AutomationProperties.SetName(toggle, label.Text);
        toggle.IsChecked = value;
    }
}
