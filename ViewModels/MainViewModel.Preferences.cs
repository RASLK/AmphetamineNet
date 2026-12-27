namespace AmphetamineNet.ViewModels;

public sealed partial class MainViewModel
{
    internal event Action? PreferencesChanged;
    internal event Action? McpPreferenceChanged;
    internal event Action? PowerObserved;
    internal bool StartupBlocked { get; private set; }

    internal (bool Observed, bool? OnMains) SessionPower
    {
        get
        {
            var observed = _session.ObservesPower;
            var reading = _session.PowerSample;
            if (Agents is { } agents)
            {
                foreach (var job in agents.Jobs)
                {
                    observed |= job.Session.ObservesPower;
                    if (job.Session.PowerSample is { } sample && (reading is null || sample.Timestamp > reading.Value.Timestamp))
                    {
                        reading = sample;
                    }
                }
            }
            return (observed, reading?.OnMains);
        }
    }

    private void OnPowerObserved() => PowerObserved?.Invoke();

    internal bool EnableMcp
    {
        get => _settings.EnableMcp;
        set
        {
            if (!_session.IsClosing && value != EnableMcp)
            {
                _settings.EnableMcp = value;
                PersistSettings();
                McpPreferenceChanged?.Invoke();
                PreferencesChanged?.Invoke();
            }
        }
    }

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
        if (extend)
        {
            if (IsBusy || !CanExtend)
            {
                return false;
            }
            ExtendSessionCommand.Execute(null);
        }
        else
        {
            var command = ToggleSessionCommand;
            if ((!CanStop && !CanStart) || !command.CanExecute(null))
            {
                return false;
            }
            command.Execute(null);
        }
        return true;
    }
}
