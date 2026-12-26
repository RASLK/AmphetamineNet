using Avalonia.Threading;
using AmphetamineNet.Native;

namespace AmphetamineNet.Services;

internal enum GlobalShortcut
{
    Toggle,
    Extend
}

internal interface IGlobalShortcutRegistration : IDisposable
{
    bool TryRegister(GlobalShortcut shortcut);
}

/// <summary>Owns both global shortcuts. Register and dispose on the UI thread.</summary>
internal sealed class GlobalShortcuts : IDisposable
{
    private Action? _toggle;
    private Action? _extend;
    private IGlobalShortcutRegistration? _registration;
    private bool _active;

    private GlobalShortcuts(Action toggle, Action extend)
    {
        _toggle = toggle;
        _extend = extend;
    }

    internal static GlobalShortcuts? TryRegister(Action toggle, Action extend) =>
        TryRegister(toggle, extend, static activated =>
        {
            if (OperatingSystem.IsMacOS())
            {
                return new GlobalShortcutsMac(activated);
            }

            return OperatingSystem.IsWindows() ? new GlobalShortcutsWindows(activated) : null;
        });

    internal static GlobalShortcuts? TryRegister(Action toggle, Action extend,
        Func<Action<GlobalShortcut>, IGlobalShortcutRegistration?> createRegistration)
    {
        Dispatcher.UIThread.VerifyAccess();
        var shortcuts = new GlobalShortcuts(toggle, extend);
        try
        {
            shortcuts._registration = createRegistration(shortcuts.PostActivation);
            shortcuts._active = shortcuts._registration is { } registration
                && registration.TryRegister(GlobalShortcut.Toggle)
                && registration.TryRegister(GlobalShortcut.Extend);
            return shortcuts._active ? shortcuts : null;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            return null;
        }
        finally
        {
            if (!shortcuts._active)
            {
                shortcuts.Dispose();
            }
        }
    }

    private void PostActivation(GlobalShortcut shortcut)
    {
        // Leave the native event handler before calling application code.
        Dispatcher.UIThread.Post(() =>
        {
            if (!_active)
            {
                return;
            }

            switch (shortcut)
            {
                case GlobalShortcut.Toggle:
                    _toggle?.Invoke();
                    break;
                case GlobalShortcut.Extend:
                    _extend?.Invoke();
                    break;
            }
        });
    }

    public void Dispose()
    {
        Dispatcher.UIThread.VerifyAccess();
        _active = false;
        _toggle = null;
        _extend = null;
        var registration = _registration;
        _registration = null;
        registration?.Dispose();
    }
}
