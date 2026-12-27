using System.Diagnostics;
using Avalonia.Threading;
using AmphetamineNet.ViewModels;

namespace AmphetamineNet.Services;

/// <summary>One UI-thread owner, independent of the lifetime of a particular flyout.</summary>
internal sealed class DesktopPreferences(MainViewModel main, MacKeepAwakeService? mac,
    bool nativeMenuBar, Action showPanel, LoginStartup? loginStartup = null,
    Func<Action<GlobalShortcut>, IGlobalShortcutRegistration?>? shortcutRegistration = null) : IAsyncDisposable
{
    private static readonly TimeSpan PowerInterval = TimeSpan.FromSeconds(1);
    private readonly CancellationTokenSource _lifetime = new();
    private Task _operation = Task.CompletedTask;
    private LoginStartup? _login = loginStartup;
    private GlobalShortcuts? _shortcuts;
    private LinuxShortcuts? _portal;
    private IDisposable? _shortcutFeedbackTimeout;
    private GlobalShortcut? _shortcutConflict;
    private DispatcherTimer? _powerTimer;
    private Task<bool?>? _powerRead;
    private int _powerRevision;
    private bool _monitorPower;
    internal event Action? Changed;
    internal event Action? PowerChanged;
    internal event Action? ShortcutFeedbackChanged;
    internal event Action<string>? ShortcutSucceeded;
    internal Task Operation => _operation;
    internal bool Busy { get; private set; }
    internal bool LoginRead { get; private set; }
    internal bool LoginEnabled { get; private set; }
    internal bool LoginSupported => _login?.IsSupported == true;
    internal bool NativeMenuBar => nativeMenuBar;
    internal bool ShortcutsActive => _shortcuts != null || _portal?.IsActive == true;
    internal bool CanConfigure => _portal?.CanConfigure == true;
    internal string? Error { get; private set; }
    internal string? ShortcutError { get; private set; }
    internal string? ShortcutErrorDetail { get; private set; }
    internal string? ShortcutConflictBinding => _shortcutConflict is { } shortcut ? FormatNativeShortcut(shortcut) : null;
    internal string? ShortcutFeedback { get; private set; }
    internal bool? OnMains { get; private set; }
    internal Version? Update { get; private set; }
    internal bool Checked { get; private set; }
    internal MacSleepRecoveryStatus Recovery { get; private set; }
    internal string ShortcutHint => OperatingSystem.IsLinux()
        ? _portal is { IsActive: true } p
            ? string.Format(Localization.T("prefs.bindings"), p.ToggleTrigger ?? "—", p.ExtendTrigger ?? "—")
            : Localization.T("prefs.portal")
        : string.Format(Localization.T("prefs.bindings"),
            FormatNativeShortcut(GlobalShortcut.Toggle), FormatNativeShortcut(GlobalShortcut.Extend));

    private static string FormatNativeShortcut(GlobalShortcut shortcut)
    {
        // The symbols have neutral direction and reverse in an RTL paragraph.
        var prefix = !OperatingSystem.IsMacOS() ? "Ctrl+Alt+Shift+"
            : Localization.CurrentLanguage is "ar" or "he" ? "Cmd+Opt+Shift+" : "⌘⌥⇧ ";
        bool russian = Localization.CurrentLanguage == "ru";
        string key = shortcut switch
        {
            GlobalShortcut.Toggle => russian ? "A/Ф" : "A",
            GlobalShortcut.Extend => russian ? "E/У" : "E",
            _ => throw new ArgumentOutOfRangeException(nameof(shortcut))
        };
        return prefix + key;
    }

    internal Task InitializeAsync(Task<MacSleepRecoveryStatus>? initial = null) => mac == null ? Task.CompletedTask
        : ExecuteAsync(() => ReadRecoveryAsync(null, initial), "recovery.unavailable");

    internal Task RestoreShortcutsAsync() => main.GlobalShortcutsEnabled
        ? ExecuteAsync(() => RegisterAsync(true), "prefs.keysError")
        : Task.CompletedTask;

    private async Task ReadRecoveryAsync(bool? restore, Task<MacSleepRecoveryStatus>? initial = null)
    {
        Recovery = MacSleepRecoveryStatus.Unavailable;
        try
        {
            var token = _lifetime.Token;
            Recovery = await (initial ?? Task.Run(() => restore.HasValue
                ? mac!.ResolveSleepRecovery(restore.Value, token)
                : mac!.CheckSleepRecovery(token), token));
        }
        finally
        {
            main.BlockStartup(Recovery != MacSleepRecoveryStatus.None);
        }
    }

    internal Task RecoverAsync(bool? restore) =>
        mac != null && Recovery != MacSleepRecoveryStatus.None
            ? ExecuteAsync(() => ReadRecoveryAsync(restore), "recovery.unavailable")
            : Task.CompletedTask;

    internal Task ReadLoginAsync() => ExecuteAsync(async () =>
    {
        _login ??= await Task.Run(() => new LoginStartup(), _lifetime.Token);
        LoginEnabled = await Task.Run(_login.IsEnabled, _lifetime.Token);
        LoginRead = true;
    }, "prefs.loginError");

    internal Task SetLoginAsync(bool enabled) => ExecuteAsync(async () =>
    {
        if (_login is not { IsSupported: true } login)
        {
            return;
        }
        LoginEnabled = await Task.Run(() =>
        {
            login.SetEnabled(enabled);
            return login.IsEnabled();
        }, _lifetime.Token);
        if (LoginEnabled != enabled)
        {
            Error = "prefs.loginError";
        }
    }, "prefs.loginError");

    internal void RunQuickAction() => Run(main.QuickAction == "extend");

    private void Run(bool extend)
    {
        if (!_lifetime.IsCancellationRequested && !main.RunShortcut(extend))
        {
            showPanel();
        }
    }

    private void RunGlobalShortcut(GlobalShortcut shortcut)
    {
        if (_lifetime.IsCancellationRequested)
        {
            return;
        }

        if (shortcut == GlobalShortcut.Toggle)
        {
            _ = ToggleShortcutAsync();
            return;
        }

        var endsAt = main.Session.EndsAt;
        if (main.RunShortcut(true) && main.Session.EndsAt > endsAt)
        {
            SetShortcutFeedback("prefs.shortcutExtended");
            ShortcutSucceeded?.Invoke("prefs.shortcutExtended");
            return;
        }

        ShowShortcutFailure(main switch
        {
            { IsBusy: true } or { NeedsRecovery: true } or { IsPaused: true } or { Session.IsClosing: true } =>
                "prefs.shortcutUnavailable",
            { IsDeadlineSession: true } => "prefs.shortcutFixedDeadline",
            { IsProcessSession: true } => "prefs.shortcutProcess",
            { IsTimedSession: true } => "prefs.shortcutUnavailable",
            { IsSessionActive: true } => "prefs.shortcutUnlimited",
            _ => "prefs.shortcutNoTimer"
        });
    }

    private async Task ToggleShortcutAsync()
    {
        var command = main.ToggleSessionCommand;
        bool stopping = main.CanStop;
        if ((!stopping && !main.CanStart) || !command.CanExecute(null))
        {
            ShowShortcutFailure("prefs.shortcutUnavailable");
            return;
        }

        SetShortcutFeedback(null);
        Task completion;
        try
        {
            completion = command.ExecuteAsync(null);
            await completion;
        }
        catch (Exception ex)
        {
            AppLog.Write($"Global shortcut toggle failed ({ex.GetType().Name}).");
            if (!_lifetime.IsCancellationRequested && !main.Session.IsClosing)
            {
                ShowShortcutFailure("prefs.shortcutUnavailable");
            }
            return;
        }

        if (_lifetime.IsCancellationRequested || main.Session.IsClosing || command.ExecutionTask != completion)
        {
            return;
        }

        string? success = (stopping, main.Session.Phase) switch
        {
            (true, SessionPhase.Ended) => "prefs.shortcutStopped",
            (false, SessionPhase.Paused) => "mode.paused",
            (false, SessionPhase.Active) when !main.IsPartial && !main.PendingLidRestore => "prefs.shortcutStarted",
            _ => null
        };
        if (success is null)
        {
            ShowShortcutFailure("prefs.shortcutUnavailable");
            return;
        }

        ShortcutSucceeded?.Invoke(success);
    }

    private void ShowShortcutFailure(string feedback)
    {
        SetShortcutFeedback(feedback);
        showPanel();
    }

    private void SetShortcutFeedback(string? feedback)
    {
        if (feedback is null && ShortcutFeedback is null)
        {
            return;
        }

        _shortcutFeedbackTimeout?.Dispose();
        _shortcutFeedbackTimeout = feedback is null ? null : DispatcherTimer.RunOnce(
            () => SetShortcutFeedback(null), TimeSpan.FromSeconds(8));
        ShortcutFeedback = feedback;
        ShortcutFeedbackChanged?.Invoke();
        Changed?.Invoke();
    }

    internal Task SetShortcutsAsync(bool enabled) => ExecuteAsync(async () =>
    {
        if (enabled)
        {
            await RegisterAsync(false);
        }
        else
        {
            Unregister();
            SetShortcutFeedback(null);
        }
        main.GlobalShortcutsEnabled = ShortcutsActive;
    }, "prefs.keysError");

    private async Task RegisterAsync(bool existing)
    {
        if (ShortcutsActive)
        {
            return;
        }

        Unregister();
        if (OperatingSystem.IsLinux() && shortcutRegistration is null)
        {
            _portal = await LinuxShortcuts.TryRegisterAsync(
                () => RunGlobalShortcut(GlobalShortcut.Toggle), () => RunGlobalShortcut(GlobalShortcut.Extend),
                _lifetime.Token, existing, Localization.T("prefs.toggle"), Localization.T("prefs.extend"));
            if (_portal != null)
            {
                _portal.Changed += OnBindingsChanged;
            }
        }
        else
        {
            _shortcuts = GlobalShortcuts.TryRegister(
                () => RunGlobalShortcut(GlobalShortcut.Toggle), () => RunGlobalShortcut(GlobalShortcut.Extend),
                out var failure, shortcutRegistration);
            if (failure is not null)
            {
                ShortcutError = failure.Conflict ? "prefs.keysConflict" : "prefs.keysError";
                ShortcutErrorDetail = failure.Detail;
                _shortcutConflict = failure.Conflict ? failure.Shortcut : null;
                AppLog.Write($"Could not register global shortcuts. {failure.Detail}.");
            }
        }
        if (!ShortcutsActive)
        {
            Unregister();
            ShortcutError ??= "prefs.keysError";
        }
    }

    private void OnBindingsChanged(object? sender, EventArgs e)
    {
        if (sender == _portal)
        {
            if (!ShortcutsActive)
            {
                Unregister();
                ShortcutError = "prefs.keysError";
            }
            Changed?.Invoke();
        }
    }

    internal Task ConfigureAsync() => ExecuteAsync(async () =>
    {
        if (_portal == null || !await _portal.TryConfigureAsync(_lifetime.Token))
        {
            ShortcutError = "prefs.keysError";
        }
    }, "prefs.keysError");

    private void Unregister()
    {
        _shortcuts?.Dispose();
        _shortcuts = null;
        if (_portal != null)
        {
            _portal.Changed -= OnBindingsChanged;
            _portal.Dispose();
            _portal = null;
        }
    }

    internal void MonitorPower(bool enabled)
    {
        if (enabled == _monitorPower)
        {
            return;
        }
        _monitorPower = enabled;
        if (enabled)
        {
            main.MenuChanged += UpdatePowerSampling;
            main.PowerObserved += UpdatePowerSampling;
            UpdatePowerSampling();
        }
        else
        {
            main.MenuChanged -= UpdatePowerSampling;
            main.PowerObserved -= UpdatePowerSampling;
            StopPowerPoll();
            OnMains = null;
        }
    }

    private void UpdatePowerSampling()
    {
        if (!_monitorPower)
        {
            return;
        }
        var (observed, onMains) = main.SessionPower;
        if (observed)
        {
            StopPowerPoll();
            PublishPower(onMains);
        }
        else if (_powerTimer?.IsEnabled != true)
        {
            if (_powerTimer is null)
            {
                _powerTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = PowerInterval };
                _powerTimer.Tick += PollPower;
            }
            _powerTimer.Start();
            PollPower(null, EventArgs.Empty);
        }
    }

    private void StopPowerPoll()
    {
        if (_powerTimer?.IsEnabled == true)
        {
            _powerTimer.Stop();
            // A pre-session read may complete after a session publishes a newer result.
            _powerRevision++;
        }
    }

    private async void PollPower(object? sender, EventArgs args)
    {
        // A timed-out OS call retains its slot until the worker returns.
        if (_powerTimer?.IsEnabled != true || _powerRead is { IsCompleted: false })
        {
            return;
        }
        var revision = _powerRevision;
        var token = _lifetime.Token;
        var read = _powerRead = Task.Run(ReadPower, token);
        bool? result = null;
        try
        {
            result = await read.WaitAsync(PowerInterval, token);
        }
        catch (TimeoutException) { }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return;
        }
        if (revision == _powerRevision && read == _powerRead)
        {
            PublishPower(result);
        }
    }

    private bool? ReadPower()
    {
        try
        {
            return main.ReadPower();
        }
        catch (Exception ex)
        {
            AppLog.Write($"Desktop power status unavailable ({ex.GetType().Name}).");
            return null;
        }
    }

    private void PublishPower(bool? value)
    {
        if (value != OnMains)
        {
            OnMains = value;
            PowerChanged?.Invoke();
        }
    }

    internal Task CheckAsync() => ExecuteAsync(async () =>
    {
        Checked = false;
        Update = await ReleaseCheck.LatestAsync(_lifetime.Token);
        Checked = true;
    }, "prefs.updateError");

    internal Task OpenReleaseAsync() => ExecuteAsync(() =>
    {
        if (Update != null)
        {
            Process.Start(new ProcessStartInfo(ReleaseCheck.ReleasesUrl) { UseShellExecute = true })?.Dispose();
        }
        return Task.CompletedTask;
    }, "prefs.updateError");

    // Starting another system operation while a portal prompt is pending would race its result.
    private Task ExecuteAsync(Func<Task> action, string error)
    {
        if (!Busy && !_lifetime.IsCancellationRequested)
        {
            _operation = RunAsync(action, error);
        }
        return _operation;
    }

    private async Task RunAsync(Func<Task> action, string error)
    {
        Busy = true;
        Error = null;
        bool shortcutOperation = error == "prefs.keysError";
        if (shortcutOperation)
        {
            ShortcutError = null;
            ShortcutErrorDetail = null;
            _shortcutConflict = null;
        }
        Changed?.Invoke();
        try
        {
            await action();
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (shortcutOperation)
            {
                ShortcutError = error;
                ShortcutErrorDetail = ex.GetType().Name;
            }
            else
            {
                Error = error;
            }
        }
        finally
        {
            Busy = false;
            Changed?.Invoke();
        }
    }

    public async ValueTask DisposeAsync()
    {
        MonitorPower(false);
        await _lifetime.CancelAsync();
        await _operation;
        _shortcutFeedbackTimeout?.Dispose();
        Unregister();
        _lifetime.Dispose();
    }
}
