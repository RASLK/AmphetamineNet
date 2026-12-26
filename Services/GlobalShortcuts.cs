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
    ShortcutRegistrationFailure? Register(GlobalShortcut shortcut);
}

internal sealed record ShortcutRegistrationFailure(string Operation, int? Code = null, bool Conflict = false,
    GlobalShortcut? Shortcut = null)
{
    internal string Detail => Code is { } code ? $"{Operation} ({code})" : Operation;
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

    internal static GlobalShortcuts? TryRegister(Action toggle, Action extend, out ShortcutRegistrationFailure? failure,
        Func<Action<GlobalShortcut>, IGlobalShortcutRegistration?>? createRegistration = null)
    {
        Dispatcher.UIThread.VerifyAccess();
        var shortcuts = new GlobalShortcuts(toggle, extend);
        try
        {
            createRegistration ??= CreateRegistration;
            shortcuts._registration = createRegistration(shortcuts.PostActivation);
            if (shortcuts._registration is not { } registration)
            {
                failure = new("Global shortcuts unsupported");
            }
            else if (registration.Register(GlobalShortcut.Toggle) is { } toggleFailure)
            {
                failure = toggleFailure with { Shortcut = GlobalShortcut.Toggle };
            }
            else if (registration.Register(GlobalShortcut.Extend) is { } extendFailure)
            {
                failure = extendFailure with { Shortcut = GlobalShortcut.Extend };
            }
            else
            {
                failure = null;
            }
            shortcuts._active = failure is null;
            return shortcuts._active ? shortcuts : null;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            failure = new(ex.GetType().Name);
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

    private static IGlobalShortcutRegistration? CreateRegistration(Action<GlobalShortcut> activated)
    {
        if (OperatingSystem.IsMacOS())
        {
            return new GlobalShortcutsMac(activated);
        }

        return OperatingSystem.IsWindows() ? new GlobalShortcutsWindows(activated) : null;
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
