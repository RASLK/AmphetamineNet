using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Media;
using AmphetamineNet.Services;

namespace AmphetamineNet.Views;

internal sealed partial class SessionPanel
{
    private enum StartMode { Duration, Custom, Deadline, Process, Profiles }

    private StartMode _mode;
    private bool _restart;
    private DateOnly _editorDate;
    private bool _tomorrow;
    private CancellationTokenSource? _processRequest;
    private IReadOnlyList<ProcessChoice> _processes = [];

    private bool CanChooseDuration => _main.CanStart || (_restart && _main.CanEditSessionTime &&
        _editingRevision == _main.Session.TimingRevision);

    internal Func<CancellationToken, IReadOnlyList<ProcessChoice>> ListProcesses { get; init; } = SessionSources.GetProcesses;

    private void InitializeModes()
    {
        RestartTimer.Click += (_, _) => ToggleRestart();
        SwitchDuration.Command = _main.StartWithDurationCommand;
        DurationMode.Click += (_, _) => SelectMode(StartMode.Duration);
        DeadlineMode.Click += (_, _) => SelectMode(StartMode.Deadline);
        ProfilesMode.Click += (_, _) => SelectMode(StartMode.Profiles);
        ProcessMode.Click += (_, _) => SelectMode(StartMode.Process);
        TimePrompt.Target = TimeInput;
        TimeInput.TextChanging += (_, _) => ClearTimeError();
        Today.Click += (_, _) => SelectDay(false);
        Tomorrow.Click += (_, _) => SelectDay(true);
        StartTime.Click += (_, _) => SubmitTime();
        TimeInput.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                SubmitTime();
            }
        };
        PowerLabel.Target = PowerSwitch;
        PowerSwitch.IsCheckedChanged += (_, _) =>
        {
            var value = PowerSwitch.IsChecked == true;
            if (value != _main.OnlyOnMains)
            {
                ExpectConfirmation(PowerSwitch);
                _main.OnlyOnMains = value;
            }
        };
        TrayTimerLabel.Target = TrayTimerSwitch;
        TrayTimerSwitch.IsCheckedChanged += (_, _) => _main.ShowTrayTimer = TrayTimerSwitch.IsChecked == true;
        ProcessList.ItemTemplate = new FuncDataTemplate<ProcessChoice>((process, _) => new TextBlock
        {
            Text = process is null ? "" : $"{process.Name}   ·   {process.Id}",
            TextTrimming = TextTrimming.CharacterEllipsis,
            FontSize = 13,
        });
        ProcessList.SelectionChanged += (_, _) => StartProcess.IsEnabled = ProcessList.SelectedItem is ProcessChoice;
        ProcessList.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && ProcessList.SelectedItem is ProcessChoice process)
            {
                e.Handled = true;
                _ = _main.StartProcessAsync(process);
            }
        };
        ProcessSearch.TextChanging += (_, _) => FilterProcesses();
        RefreshProcesses.Click += (_, _) => LoadProcesses();
        StartProcess.Click += (_, _) =>
        {
            if (ProcessList.SelectedItem is ProcessChoice process)
            {
                _ = _main.StartProcessAsync(process);
            }
        };
    }

    private void TranslateModes()
    {
        CloseEditorLabel.Text = Localization.T("panel.cancel");
        foreach (var (button, text, key) in new[]
        {
            (DurationMode, DurationTitle, "mode.duration"), (DeadlineMode, DeadlineTitle, "mode.until"),
            (ProcessMode, ProcessTitle, "mode.process"), (ProfilesMode, ProfilesTitle, "mode.profiles"),
        })
        {
            text.Text = Localization.T(key);
            AutomationProperties.SetName(button, text.Text);
        }
        PowerText.Text = Localization.T("profile.only_mains");
        TrayTimerText.Text = Localization.T("mode.timer_label");
        TrayTimerHint.Text = Localization.T("mode.timer_hint");
        AutomationProperties.SetName(PowerSwitch, PowerText.Text);
        AutomationProperties.SetName(TrayTimerSwitch, TrayTimerText.Text);
        AutomationProperties.SetHelpText(ProcessList, Localization.T("mode.process_hint"));
        ProcessSearch.PlaceholderText = Localization.T("mode.search");
        AutomationProperties.SetName(ProcessSearch, ProcessSearch.PlaceholderText);
        AutomationProperties.SetName(ProcessList, ProcessTitle.Text);
        AutomationProperties.SetName(RefreshProcesses, Localization.T("mode.refresh"));
        ToolTip.SetTip(RefreshProcesses, Localization.T("mode.refresh"));
        StartProcess.Content = Localization.T("menu.start");
        StartTime.Content = Localization.T(_restart ? "mode.save_time" : "menu.start");
        UpdateTimeLabels();
    }

    private void ToggleRestart()
    {
        if (_restart)
        {
            CloseSessionEditor();
        }
        else if (_main.CanEditSessionTime)
        {
            ResetMode();
            _restart = true;
            _editingRevision = _main.Session.TimingRevision;
            if (_main.IsDeadlineSession)
            {
                SelectMode(StartMode.Deadline);
                return;
            }
        }
        RefreshState();
        StartTransition(PanelBody);
    }

    private void SelectMode(StartMode mode)
    {
        if (_mode == mode)
        {
            return;
        }
        var direction = mode > _mode ? 1 : -1;
        ResetMode();
        Surface.Offset = default;
        _mode = mode;
        if (mode == StartMode.Profiles)
        {
            ProfileHost.Content = new ProfilePicker(_main.Profiles, _main.SupportsClosedLid,
                profile => _ = _main.StartProfileAsync(profile), _main.SaveProfiles);
        }
        else if (mode is StartMode.Deadline or StartMode.Custom)
        {
            PrefillTimeEditor(mode);
        }
        RefreshState();
        if (mode == StartMode.Process)
        {
            LoadProcesses();
            ProcessSearch.Focus();
        }
        else if (mode is StartMode.Deadline or StartMode.Custom)
        {
            TimeInput.Focus();
            TimeInput.SelectAll();
        }
        // Keep the tabs and the switches under the pointer while the new content slides in.
        StartTransition(mode switch
        {
            StartMode.Duration => QuickActions,
            StartMode.Deadline or StartMode.Custom => TimeEditor,
            StartMode.Process => ProcessPage,
            StartMode.Profiles => ProfileHost,
            _ => throw new ArgumentOutOfRangeException(nameof(mode)),
        }, FlowDirection == Avalonia.Media.FlowDirection.RightToLeft ? -direction : direction);
    }

    private void ResetMode()
    {
        _mode = StartMode.Duration;
        ProfileHost.Content = null;
        _processRequest?.Cancel();
        _processRequest = null;
        _processes = [];
        ProcessSearch.Text = "";
        ProcessList.ItemsSource = null;
    }

    private void RefreshModes()
    {
        var showModes = !AppearancePage.IsVisible && !PreferencesHost.IsVisible;
        var choose = _main.CanStart && showModes;
        var edit = _restart && showModes;
        ModeBar.IsVisible = choose || edit;
        ProcessMode.IsVisible = ProfilesMode.IsVisible = choose;
        DurationMode.Classes.Set("current", _mode is StartMode.Duration or StartMode.Custom);
        DeadlineMode.Classes.Set("current", _mode == StartMode.Deadline);
        ProcessMode.Classes.Set("current", _mode == StartMode.Process);
        ProfilesMode.Classes.Set("current", _mode == StartMode.Profiles);
        RestartTimer.IsVisible = _main.CanEditSessionTime && !_compact && showModes;
        RestartTimer.Classes.Set("quiet", _restart);
        EditTimeIcon.IsVisible = !_restart;
        CloseEditorLabel.IsVisible = _restart;
        var editLabel = Localization.T(_restart ? "panel.cancel" : "mode.edit_time");
        AutomationProperties.SetName(RestartTimer, editLabel);
        ToolTip.SetTip(RestartTimer, editLabel);
        SwitchDuration.IsVisible = RestartTimer.IsVisible && !_restart;
        if (SwitchDuration.IsVisible)
        {
            var nextMinutes = _main.IsTimedSession ? 0 : _main.LastTimerMinutes;
            var duration = Localization.FormatDuration(nextMinutes);
            SwitchDuration.CommandParameter = nextMinutes;
            SwitchInfinity.IsVisible = nextMinutes == 0;
            SwitchDurationText.IsVisible = !SwitchInfinity.IsVisible;
            SwitchDurationText.Text = duration;
            var label = $"{Localization.T("menu.start")} · {duration}";
            ToolTip.SetTip(SwitchDuration, label);
            AutomationProperties.SetName(SwitchDuration, label);
        }
        var showTimer = choose || edit;
        QuickActions.IsVisible = showTimer && _mode == StartMode.Duration;
        TimeEditor.IsVisible = showTimer && _mode is StartMode.Deadline or StartMode.Custom;
        StartTime.Content = Localization.T(_restart ? "mode.save_time" : "menu.start");
        ProcessPage.IsVisible = choose && _mode == StartMode.Process;
        ProfileHost.IsVisible = choose && _mode == StartMode.Profiles;
        PowerRow.IsVisible = choose || _main.CanEditSessionPower || (_main.IsSessionActive && _main.OnlyOnMains);
        PowerSwitch.IsEnabled = choose || _main.CanEditSessionPower;
        PowerSwitch.IsChecked = _main.OnlyOnMains;
        PowerHint.Text = Localization.T(_main.IsPaused
            ? (_main.Session.AwaitingPowerStatus ? "mode.unknown" : "mode.await_ac")
            : choose || !_main.OnlyOnMains ? "mode.mains_hint" : "mode.mains_active");
        AutomationProperties.SetHelpText(PowerSwitch, PowerHint.Text);
        TrayTimerSwitch.IsChecked = _main.ShowTrayTimer;
    }

    private void SelectDay(bool tomorrow)
    {
        _tomorrow = tomorrow;
        Today.Classes.Set("primary", !tomorrow);
        Tomorrow.Classes.Set("primary", tomorrow);
        ClearTimeError();
    }

    private void UpdateTimeLabels()
    {
        var custom = _mode == StartMode.Custom;
        DayChoice.IsVisible = !custom;
        TimePrompt.Content = Localization.T(custom ? "custom.prompt" : "mode.time");
        AutomationProperties.SetName(TimeInput, (string)TimePrompt.Content);
        if (_mode == StartMode.Deadline)
        {
            Today.Content = DayLabel(_editorDate);
            Tomorrow.Content = DayLabel(_editorDate.AddDays(1));
        }
    }

    private void ClearTimeError()
    {
        TimeError.IsVisible = false;
        AutomationProperties.SetHelpText(TimeInput, "");
    }

    private void SubmitTime()
    {
        if (!CanChooseDuration || _mode is not (StartMode.Custom or StartMode.Deadline))
        {
            return;
        }

        string? error;
        if (_mode == StartMode.Custom)
        {
            if (int.TryParse(TimeInput.Text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var minutes)
                && minutes is >= 1 and <= 1440)
            {
                _ = _main.SetCustomDurationAndStartAsync(minutes);
                return;
            }
            error = "custom.invalid";
        }
        else
        {
            var date = _editorDate.AddDays(_tomorrow ? 1 : 0);
            error = _restart ? _main.ResolveEditedDeadline(date, TimeInput.Text, out var end)
                : _main.ResolveDeadline(date, TimeInput.Text, out end);
            if (error is null)
            {
                if (_editingRevision is { } revision && _restart)
                {
                    if (_main.TryEditDeadline(revision, end) && _restart)
                    {
                        CloseSessionEditor();
                        RefreshState();
                    }
                }
                else
                {
                    _ = _main.StartUntilAsync(end);
                }
                return;
            }
        }
        TimeError.Text = Localization.T(error);
        TimeError.IsVisible = true;
        AutomationProperties.SetHelpText(TimeInput, TimeError.Text);
        TimeInput.Focus();
    }

    private async void LoadProcesses()
    {
        _processRequest?.Cancel();
        using var request = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        _processRequest = request;
        ProcessMessage.Text = Localization.T("mode.loading");
        ProcessMessage.IsVisible = true;
        ProcessList.IsVisible = StartProcess.IsEnabled = RefreshProcesses.IsEnabled = false;
        _processes = [];
        ProcessList.ItemsSource = null;
        try
        {
            var read = ListProcesses;
            var token = request.Token;
            var processes = await Task.Run(() => read(token), token).WaitAsync(token);
            if (request == _processRequest)
            {
                _processes = processes;
                _processRequest = null;
                FilterProcesses();
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or UnauthorizedAccessException
            or InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException
            or EntryPointNotFoundException or DllNotFoundException)
        {
            if (request == _processRequest)
            {
                ProcessMessage.Text = Localization.T("mode.error");
            }
        }
        finally
        {
            if (request == _processRequest || _processRequest is null)
            {
                _processRequest = null;
                RefreshProcesses.IsEnabled = true;
            }
        }
    }

    private void FilterProcesses()
    {
        if (_mode != StartMode.Process || _processRequest is not null)
        {
            return;
        }
        var filter = ProcessSearch.Text?.Trim() ?? "";
        var rows = _processes.Where(p => p.Id != Environment.ProcessId &&
            (p.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
             p.Id.ToString(CultureInfo.InvariantCulture).Contains(filter, StringComparison.Ordinal))).ToArray();
        ProcessList.SelectedItem = null;
        ProcessList.ItemsSource = rows;
        ProcessList.IsVisible = rows.Length > 0;
        ProcessMessage.Text = Localization.T("mode.empty");
        ProcessMessage.IsVisible = rows.Length == 0;
    }
}
