using AmphetamineNet.Services;
using CommunityToolkit.Mvvm.Input;

namespace AmphetamineNet.ViewModels;

/// <summary>Session commands and the small, observable projection shared by the tray and the panel.</summary>
public sealed partial class MainViewModel : ViewModelBase, IDisposable
{
    public static readonly int[] PresetDurations = [0, 5, 15, 30, 60, 120, 300, 480];
    private readonly AppSettings _settings;
    private readonly AwakeSession _session;
    private readonly TimeProvider _clock;
    private Task _settingsWrite = Task.CompletedTask;
    private string? _settingsWarning;
    private DateTime _displayDate;
    private bool _disposed;

    public MainViewModel(IKeepAwakeProvider provider, AppSettings settings, TimeProvider? timeProvider = null)
        : this(provider, settings, timeProvider ?? TimeProvider.System, UiDispatch.Post) { }

    internal MainViewModel(IKeepAwakeProvider provider, AppSettings settings, TimeProvider clock, Action<Action> post)
    {
        _settings = settings;
        _clock = clock;
        _post = post;
        _session = new AwakeSession(provider, clock, post);
        LoadAppearance();
        _session.Changed += Refresh;
        _session.TimeChanged += RefreshCountdown;
        _session.PowerObserved += OnPowerObserved;

        // Hydrate the complete snapshot without firing change handlers or saving partial defaults.
        Localization.SetLanguage(settings.Language);
        if (settings.CustomDurationMinutes is not (>= 1 and <= 1440))
        {
            settings.CustomDurationMinutes = null;
        }
        if (!PresetDurations.Contains(settings.DurationMinutes) && settings.DurationMinutes != settings.CustomDurationMinutes)
        {
            settings.DurationMinutes = 0;
            settings.StartWithSession = false;
            _settingsWarning = "message.load";
        }
        if (settings.DurationMinutes > 0)
        {
            LastTimerMinutes = settings.DurationMinutes;
        }
        if (settings.LoadFailed)
        {
            _settingsWarning = "message.load";
        }
    }

    internal event Action? MenuChanged;
    internal event Action? CountdownChanged;
    internal event Action? AppearanceChanged;
    internal Task SettingsWritten => _settingsWrite;
    internal AwakeSession Session => _session;
    public int SelectedDurationMinutes => _settings.DurationMinutes;
    // Shared by successive flyouts, including platforms which dispose the window on dismissal.
    internal int LastTimerMinutes { get; private set; } = 60;
    public int? CustomDurationMinutes => _settings.CustomDurationMinutes;
    internal string Theme
    {
        get => _scheduledTheme ?? _settings.Theme;
        set
        {
            var next = Appearance.Normalize(value);
            if (!_session.IsClosing && (AutomaticTheme || next != _settings.Theme))
            {
                _settings.AutomaticTheme = false;
                StopSchedule();
                _settings.Theme = next;
                SaveAppearance();
            }
        }
    }

    internal bool AnimationsEnabled
    {
        get => _settings.AnimationsEnabled;
        set
        {
            if (!_session.IsClosing && value != _settings.AnimationsEnabled)
            {
                _settings.AnimationsEnabled = value;
                SaveAppearance();
            }
        }
    }

    private bool _reduceMotion;
    internal bool MotionEnabled => AnimationsEnabled && !_reduceMotion;

    internal void SetReducedMotion(bool reduced)
    {
        if (_reduceMotion != reduced)
        {
            _reduceMotion = reduced;
            AppearanceChanged?.Invoke();
        }
    }

    private void SaveAppearance()
    {
        PersistSettings();
        AppearanceChanged?.Invoke();
    }
    public bool IsSessionActive => _session.IsActive;
    public bool IsTimedSession => IsSessionActive && _session.EndsAt.HasValue;
    public bool IsBusy => _session.Busy || StartupBlocked;
    public bool IsPartial => _session.Partial;
    internal bool PendingLidRestore => _session.PendingLidRestore;
    public bool CanCancel => _session.Phase is SessionPhase.Starting or SessionPhase.Updating &&
        !_session.EditingPower && !_session.Cancelling;
    internal string CancelText => Localization.T(IsSessionActive ? "panel.stop_pending" : "panel.cancel");
    public bool NeedsRecovery => _session.Phase == SessionPhase.Recovery;
    public bool CanRetry => !IsBusy && (IsPartial || NeedsRecovery || _session.Phase == SessionPhase.Failed);
    public bool CanStart => !_session.IsClosing && !IsBusy && !NeedsRecovery && !HasSession;
    internal bool CanStop => !_session.IsClosing && !StartupBlocked && !_session.Cancelling &&
        (_session.Phase is SessionPhase.Active or SessionPhase.Paused ||
            _session.EditingPower && _session.Phase is SessionPhase.Starting or SessionPhase.Updating);
    public bool CanExtend => _session.CanExtend;
    public bool SupportsClosedLid => _session.SupportsClosedLid;
    public bool EffectiveDisplay => IsSessionActive && _session.Applied.DisplayAwake && !(_session.Lost && !SupportsClosedLid);
    public bool EffectiveLid => IsSessionActive && _session.Applied.ClosedLid && !_session.Lost;
    internal bool DisplayChecked => IsSessionActive ? EffectiveDisplay : PreventDisplaySleep;
    internal bool LidChecked => IsSessionActive ? EffectiveLid : AllowClosedLid;
    internal TrayVisual TrayVisual => HasAgentJobs ? SharedProtection.Visual : ManualTrayVisual;
    private TrayVisual ManualTrayVisual => _session.Phase switch
    {
        _ when StartupBlocked => new(TrayMark.Recovery),
        SessionPhase.Starting or SessionPhase.Stopping or SessionPhase.Updating => new(TrayMark.Pending),
        SessionPhase.Recovery => new(TrayMark.Recovery),
        SessionPhase.Failed => new(TrayMark.Failed),
        SessionPhase.Paused => new(TrayMark.Paused),
        SessionPhase.Active when IsProcessSession => new(TrayMark.Process, EffectiveDisplay, EffectiveLid, IsPartial),
        SessionPhase.Active => new(IsTimedSession ? TrayMark.Timed : TrayMark.Unlimited, EffectiveDisplay, EffectiveLid, IsPartial),
        _ => new(TrayMark.Idle),
    };
    public double? SessionProgress => _session.Progress;
    public string RemainingText { get; private set; } = string.Empty;

    public string StatusText => Localization.T(StartupBlocked ? "status.restore" : _session.Cancelling ? "status.cancelling" : _session.Phase switch
    {
        SessionPhase.Starting => "status.starting",
        SessionPhase.Updating => "status.updating",
        SessionPhase.Active when IsPartial => "status.partial",
        SessionPhase.Active => "status.active",
        SessionPhase.Stopping => "status.stopping",
        SessionPhase.Ended => "status.ended",
        SessionPhase.Failed => "status.failed",
        SessionPhase.Paused => "mode.paused",
        SessionPhase.Recovery => "status.restore",
        _ => "status.inactive",
    });

    public string? ErrorText
    {
        get
        {
            var power = PowerWarning;
            if (AgentWarning is { } warning && power != warning)
            {
                power = power is null ? warning : $"{power} {warning}";
            }
            if (Agents?.LastFailedJob is { } number)
            {
                var failed = string.Format(Localization.T("agents.failed"), number);
                power = power is null ? failed : $"{power} {failed}";
            }
            if (_settingsWarning is null)
            {
                return power;
            }
            var settings = Localization.T(_settingsWarning);
            return power is null ? settings : $"{power} {settings}";
        }
    }

    private string? PowerWarning
    {
        get
        {
            if (PendingLidRestore && (IsSessionActive || HasAgentJobs))
            {
                return Localization.T("recovery.pending");
            }
            if (NeedsRecovery)
            {
                return Localization.T("message.restore");
            }
            if (_session.Phase == SessionPhase.Failed)
            {
                return Localization.T("message.failed");
            }
            if (IsPartial)
            {
                var parts = new List<string>();
                if (AllowClosedLid && !EffectiveLid)
                {
                    parts.Add(Localization.T("message.lid"));
                }
                if (PreventDisplaySleep && !EffectiveDisplay)
                {
                    parts.Add(Localization.T("message.display"));
                }
                if (!PreventDisplaySleep && EffectiveDisplay)
                {
                    parts.Add(Localization.T("message.display_release"));
                }
                return parts.Count > 0 ? string.Join(" ", parts) : Localization.T("message.options");
            }
            return null;
        }
    }

    public string DetailText
    {
        get
        {
            if (IsPaused)
            {
                var reason = Localization.T(_session.AwaitingPowerStatus ? "mode.unknown" : "mode.await_ac");
                return _session.Deadline is { } deadline
                    ? $"{string.Format(Localization.T("mode.deadline"), TimeZoneInfo.ConvertTime(deadline, _clock.LocalTimeZone).ToString("g"))} · {reason}"
                    : reason;
            }
            if (!IsSessionActive)
            {
                return Localization.T(IsBusy ? "status.await" : _session.ProcessEnded ? "mode.exited" : _session.Phase == SessionPhase.Ended
                    ? "detail.restored" : "panel.choose_duration");
            }
            var parts = new List<string>();
            if (_profile is not null)
            {
                parts.Add(_profile.Name);
            }
            if (_process is not null)
            {
                parts.Add($"{Localization.T("mode.process_end")} · {_process.Name}");
            }
            else if (_session.EndsAt is { } end)
            {
                var local = TimeZoneInfo.ConvertTime(end, _clock.LocalTimeZone);
                var days = (local.Date - _clock.GetLocalNow().Date).Days;
                parts.Add(_session.Deadline.HasValue
                    ? string.Format(Localization.T("mode.deadline"), local.ToString("g", System.Globalization.CultureInfo.CurrentUICulture))
                    : days > 1 ? local.ToString("g") :
                    string.Format(Localization.T(days == 1 ? "detail.tomorrow" : "detail.until"), local.ToString("t")));
            }
            else
            {
                parts.Add(Localization.T("duration.indefinitely"));
            }
            parts.Add(ActiveOptionsText);
            if (OnlyOnMains)
            {
                parts.Add(Localization.T("profile.only_mains"));
            }
            return string.Join(" · ", parts);
        }
    }

    public string ActiveOptionsText =>
        FormatOptions(EffectiveDisplay, EffectiveLid);

    internal string NextOptionsText => FormatOptions(PreventDisplaySleep, AllowClosedLid) +
        (OnlyOnMains ? " · " + Localization.T("profile.only_mains") : "");

    private static string FormatOptions(bool display, bool lid) =>
        Localization.T(display ? "detail.display" : "detail.system") +
        (lid ? " ·\u00A0" + Localization.T("detail.lid") : "");

    /// <summary>A switch represents the confirmed result during a session. Retrying preserves its deadline.</summary>
    internal void ToggleOption(bool display)
    {
        if (!CanChangeOptions)
        {
            return;
        }
        if (IsPartial && (display ? PreventDisplaySleep != EffectiveDisplay : AllowClosedLid != EffectiveLid))
        {
            RetryCommand.Execute(null);
        }
        else if (display)
        {
            PreventDisplaySleep = !PreventDisplaySleep;
        }
        else
        {
            AllowClosedLid = !AllowClosedLid;
        }
    }

    public bool AllowClosedLid
    {
        get => SupportsClosedLid && (_profile?.Lid ?? _settings.AllowClosedLid);
        set
        {
            if (SupportsClosedLid && AllowClosedLid != value && CanChangeOptions)
            {
                if (_profile is not null)
                {
                    _profile = _profile with { Lid = value };
                }
                else
                {
                    _settings.AllowClosedLid = value;
                }
                ApplyOptions();
            }
        }
    }

    public bool PreventDisplaySleep
    {
        get => _profile?.Display ?? _settings.PreventDisplaySleep;
        set
        {
            if (PreventDisplaySleep != value && CanChangeOptions)
            {
                if (_profile is not null)
                {
                    _profile = _profile with { Display = value };
                }
                else
                {
                    _settings.PreventDisplaySleep = value;
                }
                ApplyOptions();
            }
        }
    }

    public string Language
    {
        get => Localization.CurrentLanguage;
        set
        {
            var language = Localization.Normalize(value);
            if (_session.IsClosing || language == Language)
            {
                return;
            }
            _settings.Language = language;
            Localization.SetLanguage(language);
            PersistSettings();
            OnPropertyChanged();
            Refresh();
        }
    }

    private bool CanChangeOptions => !IsBusy && !IsPaused && !NeedsRecovery && !_session.IsClosing;
    private AwakeOptions Requested => new(AllowClosedLid, PreventDisplaySleep);

    private void ApplyOptions()
    {
        if (_profile is null)
        {
            PersistSettings();
        }
        if (IsSessionActive)
        {
            _ = _session.UpdateAsync(Requested);
        }
        else
        {
            Refresh();
        }
    }

    public Task StartConfiguredSessionAsync() => _settings.StartWithSession && CanStart ? StartAsync() : Task.CompletedTask;

    public Task SetCustomDurationAndStartAsync(int minutes) =>
        minutes is >= 1 and <= 1440 ? SelectAndStartAsync(minutes, fromEditor: true) : Task.CompletedTask;

    [RelayCommand]
    private Task StartWithDurationAsync(int minutes) => SelectAndStartAsync(minutes, fromEditor: false);

    private Task SelectAndStartAsync(int minutes, bool fromEditor)
    {
        if (minutes is < 0 or > 1440 || (!CanStart && !CanEditSessionTime))
        {
            return Task.CompletedTask;
        }
        var editing = HasSession;
        var previous = CaptureForUndo();
        if (editing && !_session.ChangeDuration(minutes))
        {
            return Task.CompletedTask;
        }
        if (minutes > 0)
        {
            LastTimerMinutes = minutes;
        }
        var remember = (fromEditor || !PresetDurations.Contains(minutes)) && _settings.CustomDurationMinutes != minutes;
        if (remember)
        {
            _settings.CustomDurationMinutes = minutes;
        }
        if (remember || _settings.DurationMinutes != minutes)
        {
            _settings.DurationMinutes = minutes;
            PersistSettings();
            OnPropertyChanged(nameof(SelectedDurationMinutes));
            OnPropertyChanged(nameof(CustomDurationMinutes));
        }
        if (editing)
        {
            OfferUndo(previous);
            return Task.CompletedTask;
        }
        return StartAsync();
    }

    private Task StartAsync() => StartModeAsync();

    [RelayCommand]
    private Task ToggleSessionAsync() => CanStop ? StopSessionAsync() : CanStart ? StartAsync() : Task.CompletedTask;

    [RelayCommand]
    private Task StopSessionAsync() => CanStop ? _session.StopAsync() : Task.CompletedTask;

    [RelayCommand]
    private void Cancel() => _session.Cancel();

    [RelayCommand]
    private void ExtendSession()
    {
        var previous = CaptureForUndo();
        _session.Extend();
        OfferUndo(previous);
    }

    [RelayCommand]
    private Task KeepAppliedAsync()
    {
        if (!IsPartial || !CanChangeOptions || PendingLidRestore)
        {
            return Task.CompletedTask;
        }
        if (_profile is not null)
        {
            _profile = _profile with { Display = EffectiveDisplay, Lid = EffectiveLid };
            return _session.UpdateAsync(Requested);
        }
        _settings.PreventDisplaySleep = EffectiveDisplay;
        if (SupportsClosedLid)
        {
            _settings.AllowClosedLid = EffectiveLid;
        }
        PersistSettings();
        return _session.UpdateAsync(Requested);
    }

    [RelayCommand]
    private Task RetryAsync()
    {
        if (!CanRetry)
        {
            return Task.CompletedTask;
        }
        if (NeedsRecovery)
        {
            return _session.StopAsync();
        }
        if (_session.CanRetryPowerEdit)
        {
            return _session.RetryPowerEditAsync(Requested);
        }
        return IsPartial ? _session.UpdateAsync(Requested) : StartModeAsync(_retryProfile, _process, _deadline, _manualOnlyOnMains);
    }

    private void Refresh()
    {
        if (_session.Phase is SessionPhase.Active or SessionPhase.Paused)
        {
            _deadline = _session.Deadline;
        }
        if (_session.Phase == SessionPhase.Failed && _profile is not null)
        {
            // Retry belongs to the failed profile, but ordinary quick starts use the user's defaults.
            _retryProfile = _profile;
            _profile = null;
        }
        if (_session.Phase == SessionPhase.Ended)
        {
            _profile = null;
            _retryProfile = null;
            _process = null;
            _deadline = null;
        }
        _displayDate = _clock.GetLocalNow().Date;
        RemainingText = FormatRemaining();
        OnPropertyChanged(nameof(AllowClosedLid));
        OnPropertyChanged(nameof(PreventDisplaySleep));
        OnPropertyChanged(nameof(EffectiveDisplay));
        OnPropertyChanged(nameof(EffectiveLid));
        OnPropertyChanged(nameof(IsSessionActive));
        OnPropertyChanged(nameof(IsTimedSession));
        OnPropertyChanged(nameof(IsBusy));
        OnPropertyChanged(nameof(IsPartial));
        OnPropertyChanged(nameof(CanCancel));
        OnPropertyChanged(nameof(CanRetry));
        OnPropertyChanged(nameof(NeedsRecovery));
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanStop));
        OnPropertyChanged(nameof(CanExtend));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(DetailText));
        OnPropertyChanged(nameof(ActiveOptionsText));
        OnPropertyChanged(nameof(ErrorText));
        OnPropertyChanged(nameof(RemainingText));
        OnPropertyChanged(nameof(SessionProgress));
        MenuChanged?.Invoke();
    }

    private string FormatRemaining() => _session.Remaining is { } remaining ? Localization.FormatRemaining(remaining) : "";

    private void RefreshCountdown()
    {
        if (_displayDate != _clock.GetLocalNow().Date)
        {
            Refresh();
            return;
        }
        var next = FormatRemaining();
        if (RemainingText == next)
        {
            return;
        }

        RemainingText = next;
        OnPropertyChanged(nameof(RemainingText));
        OnPropertyChanged(nameof(SessionProgress));
        CountdownChanged?.Invoke();
    }

    private void PersistSettings()
    {
        _settingsWrite = SaveAsync(_settingsWrite, _settings.Snapshot());
    }

    /// <summary>Serialize snapshots in user action order without blocking the dispatcher on disk I/O.</summary>
    private async Task SaveAsync(Task previous, AppSettings snapshot)
    {
        await previous;
        var success = await Task.Run(snapshot.TrySave);
        var warning = success ? null : "message.settings";
        if (_settingsWarning != warning && !_disposed)
        {
            _settingsWarning = warning;
            OnPropertyChanged(nameof(ErrorText));
            MenuChanged?.Invoke();
        }
    }

    public async Task<bool> CloseAsync()
    {
        StopSchedule();
        var released = await _session.CloseAsync();
        if (!released && AutomaticTheme && !_disposed)
        {
            // A failed restore returns control to the still-running menu.
            ScheduleNextTheme();
            AppearanceChanged?.Invoke();
        }
        await _settingsWrite;
        return released;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        StopSchedule();
        _session.Changed -= Refresh;
        _session.TimeChanged -= RefreshCountdown;
        _session.PowerObserved -= OnPowerObserved;
        if (Agents is { } agents)
        {
            agents.PowerObserved -= OnPowerObserved;
        }
        _session.Dispose();
        _disposed = true;
    }
}
