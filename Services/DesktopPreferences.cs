using System.Diagnostics;
using AmphetamineNet.ViewModels;

namespace AmphetamineNet.Services;

/// <summary>One UI-thread owner, independent of the lifetime of a particular flyout.</summary>
internal sealed class DesktopPreferences(MainViewModel main, MacKeepAwakeService? mac,
    bool nativeMenuBar, Action showPanel, LoginStartup? loginStartup = null) : IAsyncDisposable
{
    private readonly CancellationTokenSource _lifetime = new();
    private Task _operation = Task.CompletedTask;
    private LoginStartup? _login = loginStartup;
    private GlobalShortcuts? _shortcuts;
    private LinuxShortcuts? _portal;
    internal event Action? Changed;
    internal Task Operation => _operation;
    internal bool Busy { get; private set; }
    internal bool LoginRead { get; private set; }
    internal bool LoginEnabled { get; private set; }
    internal bool LoginSupported => _login?.IsSupported == true;
    internal bool NativeMenuBar => nativeMenuBar;
    internal bool ShortcutsActive => _shortcuts != null || _portal?.IsActive == true;
    internal bool CanConfigure => _portal?.CanConfigure == true;
    internal string? Error { get; private set; }
    internal string? Motion { get; private set; }
    internal Version? Update { get; private set; }
    internal bool Checked { get; private set; }
    internal MacSleepRecoveryStatus Recovery { get; private set; }
    internal string ShortcutHint => OperatingSystem.IsLinux()
        ? _portal is { IsActive: true } p
            ? string.Format(Localization.T("prefs.bindings"), p.ToggleTrigger ?? "—", p.ExtendTrigger ?? "—")
            : Localization.T("prefs.portal")
        : string.Format(Localization.T("prefs.bindings"),
            OperatingSystem.IsMacOS() ? "⌘⌥⇧ A" : "Ctrl+Alt+Shift+A",
            OperatingSystem.IsMacOS() ? "⌘⌥⇧ E" : "Ctrl+Alt+Shift+E");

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

    internal Task SetShortcutsAsync(bool enabled) => ExecuteAsync(async () =>
    {
        Unregister();
        if (enabled)
        {
            await RegisterAsync(false);
        }
        main.GlobalShortcutsEnabled = ShortcutsActive;
    }, "prefs.keysError");

    private async Task RegisterAsync(bool existing)
    {
        if (OperatingSystem.IsLinux())
        {
            _portal = await LinuxShortcuts.TryRegisterAsync(() => Run(false), () => Run(true),
                _lifetime.Token, existing, Localization.T("prefs.toggle"), Localization.T("prefs.extend"));
            if (_portal != null)
            {
                _portal.Changed += OnBindingsChanged;
            }
        }
        else
        {
            _shortcuts = GlobalShortcuts.TryRegister(() => Run(false), () => Run(true));
        }
        if (!ShortcutsActive)
        {
            Error = "prefs.keysError";
        }
    }

    private void OnBindingsChanged(object? sender, EventArgs e)
    {
        if (sender == _portal)
        {
            if (!ShortcutsActive)
            {
                Unregister();
                Error = "prefs.keysError";
            }
            Changed?.Invoke();
        }
    }

    internal Task ConfigureAsync() => ExecuteAsync(async () =>
    {
        if (_portal == null || !await _portal.TryConfigureAsync(_lifetime.Token))
        {
            Error = "prefs.keysError";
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

    internal Task ReadPowerAsync() => ExecuteAsync(async () =>
    {
        var power = await Task.Run(main.ReadPower, _lifetime.Token);
        Motion = !main.MotionEnabled ? "prefs.still"
            : power is false ? "prefs.saver" : power is true ? "prefs.mains" : "prefs.unknown";
    }, "prefs.unknown");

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
        Changed?.Invoke();
        try
        {
            await action();
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        catch (Exception)
        {
            Error = error;
        }
        finally
        {
            Busy = false;
            Changed?.Invoke();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _lifetime.CancelAsync();
        await _operation;
        Unregister();
        _lifetime.Dispose();
    }
}
