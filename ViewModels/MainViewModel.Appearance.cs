using AmphetamineNet.Services;

namespace AmphetamineNet.ViewModels;

public sealed partial class MainViewModel
{
    private readonly Action<Action> _post;
    private ITimer? _schedule;
    private string? _scheduledTheme;

    private void LoadAppearance()
    {
        _settings.Theme = Appearance.Normalize(_settings.Theme);
        if (_settings.ThemeIntensity is < 0 or > 2)
        {
            _settings.ThemeIntensity = 1;
        }
        if (_settings.FavoriteThemes is { Length: > 0 } saved)
        {
            // Restrict work and retained state to the built-in catalog.
            _settings.FavoriteThemes = saved.Where(key => Appearance.Normalize(key) != "system")
                .Distinct(StringComparer.Ordinal).Take(Appearance.Themes.Length - 1).ToArray();
        }
        if (AutomaticTheme)
        {
            ScheduleNextTheme();
        }
    }

    internal bool AutomaticTheme
    {
        get => _settings.AutomaticTheme;
        set
        {
            if (_session.IsClosing || value == AutomaticTheme)
            {
                return;
            }
            _settings.AutomaticTheme = value;
            if (value)
            {
                ScheduleNextTheme();
            }
            else
            {
                StopSchedule();
            }
            SaveAppearance();
        }
    }

    // One one-shot timer belongs to the view model and exists only in automatic
    // mode. Re-evaluate local time on the UI thread after a wake or a delayed tick.
    private void ScheduleNextTheme()
    {
        var (theme, delay) = Appearance.At(LocalNow);
        _scheduledTheme = theme;
        _schedule ??= _clock.CreateTimer(_ => _post(RefreshScheduledTheme), null,
            Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _schedule.Change(delay, Timeout.InfiniteTimeSpan);
    }

    internal void RefreshScheduledTheme()
    {
        if (_schedule is null || _session.IsClosing)
        {
            return;
        }
        var previous = Theme;
        ScheduleNextTheme();
        if (previous != Theme)
        {
            AppearanceChanged?.Invoke();
        }
    }

    private void StopSchedule()
    {
        _schedule?.Dispose();
        _schedule = null;
        _scheduledTheme = null;
    }

    internal int ThemeIntensity
    {
        get => _settings.ThemeIntensity;
        set
        {
            if (!_session.IsClosing && value is >= 0 and <= 2 && value != ThemeIntensity)
            {
                _settings.ThemeIntensity = value;
                SaveAppearance();
            }
        }
    }

    internal IReadOnlyList<string> FavoriteThemes => _settings.FavoriteThemes ?? [];

    internal void ToggleFavoriteTheme(string key)
    {
        if (_session.IsClosing || Appearance.Normalize(key) == "system")
        {
            return;
        }
        _settings.FavoriteThemes = FavoriteThemes.Contains(key)
            ? FavoriteThemes.Where(item => item != key).ToArray()
            : [.. FavoriteThemes, key];
        SaveAppearance();
    }

    internal bool HapticsEnabled
    {
        get => _settings.HapticsEnabled;
        set
        {
            if (!_session.IsClosing && value != HapticsEnabled)
            {
                _settings.HapticsEnabled = value;
                PersistSettings();
            }
        }
    }
}
