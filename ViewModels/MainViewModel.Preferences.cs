namespace AmphetamineNet.ViewModels;

public sealed partial class MainViewModel
{
    internal event Action? PreferencesChanged;
    internal bool StartupBlocked { get; private set; }

    internal void BlockStartup(bool blocked)
    {
        if (StartupBlocked == blocked)
        {
            return;
        }
        StartupBlocked = blocked;
        Refresh();
    }

    internal bool StartWithSession
    {
        get => _settings.StartWithSession;
        set
        {
            if (!_session.IsClosing && value != StartWithSession)
            {
                _settings.StartWithSession = value;
                PersistSettings();
                PreferencesChanged?.Invoke();
            }
        }
    }

    internal bool GlobalShortcutsEnabled
    {
        get => _settings.GlobalShortcutsEnabled;
        set
        {
            if (!_session.IsClosing && value != GlobalShortcutsEnabled)
            {
                _settings.GlobalShortcutsEnabled = value;
                PersistSettings();
                PreferencesChanged?.Invoke();
            }
        }
    }

    internal string QuickAction
    {
        get => _settings.QuickAction is "toggle" or "extend" ? _settings.QuickAction : "menu";
        set
        {
            if (!_session.IsClosing && value is "menu" or "toggle" or "extend" && value != QuickAction)
            {
                _settings.QuickAction = value;
                PersistSettings();
                PreferencesChanged?.Invoke();
            }
        }
    }

    /// <summary>Re-use the primary commands and their cancellation and deadline rules.</summary>
    internal bool RunShortcut(bool extend)
    {
        if (_session.IsClosing || IsBusy || NeedsRecovery || (extend ? !CanExtend : !HasSession && !CanStart))
        {
            return false;
        }
        if (extend)
        {
            ExtendSessionCommand.Execute(null);
        }
        else
        {
            ToggleSessionCommand.Execute(null);
        }
        return true;
    }
}
