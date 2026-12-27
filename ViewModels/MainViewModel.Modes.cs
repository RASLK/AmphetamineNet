using System.Globalization;
using AmphetamineNet.Services;

namespace AmphetamineNet.ViewModels;

public sealed partial class MainViewModel
{
    // One session owns the requests. A profile is a one-off copy, never an autostart preference.
    private SessionProfile? _profile;
    private SessionProfile? _retryProfile;
    private ProcessChoice? _process;
    private DateTimeOffset? _deadline;

    internal Func<bool?> ReadPower { get; init; } = SessionSources.IsOnMains;
    internal bool IsPaused => _session.Paused;
    internal bool IsDeadlineSession => _session.Deadline.HasValue && HasSession;
    internal bool IsProcessSession => _process is not null && (IsSessionActive || IsPaused);
    internal bool HasSession => IsSessionActive || IsPaused;
    internal string? ProcessLabel => _process?.Name;
    internal string? ProfileName => _profile?.Name;
    internal DateTimeOffset LocalNow => _clock.GetLocalNow();
    internal IReadOnlyList<SessionProfile> Profiles => _settings.Profiles ?? SessionProfile.Defaults();

    internal bool OnlyOnMains
    {
        get => _profile?.OnlyOnMains ?? (HasSession || _session.Busy ? _manualOnlyOnMains : _settings.OnlyOnMains);
        set
        {
            if (CanEditSessionPower && _manualOnlyOnMains != value)
            {
                _manualOnlyOnMains = value;
                _ = _session.EditPowerConditionAsync(value ? ReadPower : null);
            }
            else if (CanStart && _settings.OnlyOnMains != value)
            {
                _settings.OnlyOnMains = value;
                PersistSettings();
                Refresh();
            }
        }
    }

    internal bool ShowTrayTimer
    {
        get => _settings.ShowTrayTimer;
        set
        {
            if (!_session.IsClosing && _settings.ShowTrayTimer != value)
            {
                _settings.ShowTrayTimer = value;
                PersistSettings();
                MenuChanged?.Invoke();
            }
        }
    }

    internal string TrayTimer => !ShowTrayTimer ? "" : HasAgentJobs ? SharedTrayTimer
        : IsTimedSession ? RemainingText : "";

    internal void SaveProfiles(SessionProfile[] profiles)
    {
        if (!_session.IsClosing && profiles.All(profile => profile is { IsValid: true }))
        {
            _settings.Profiles = [.. profiles];
            PersistSettings();
        }
    }

    internal Task StartProfileAsync(SessionProfile profile) =>
        CanStart && profile.IsValid ? StartModeAsync(profile: profile) : Task.CompletedTask;

    internal Task StartProcessAsync(ProcessChoice process) =>
        CanStart ? StartModeAsync(process: process) : Task.CompletedTask;

    internal Task StartUntilAsync(DateTimeOffset deadline) =>
        CanStart && deadline > _clock.GetUtcNow() ? StartModeAsync(deadline: deadline) : Task.CompletedTask;

    /// <summary>Bind the date when opening the editor. Midnight must not silently add another day.</summary>
    internal string? ResolveDeadline(DateOnly date, string? time, out DateTimeOffset deadline,
        bool allowSeconds = false)
    {
        deadline = default;
        string[] formats = allowSeconds ? ["H:mm", "HH:mm", "H:mm:ss", "HH:mm:ss", "H:mm:ss.FFFFFFF", "HH:mm:ss.FFFFFFF"]
            : ["H:mm", "HH:mm"];
        if (!TimeOnly.TryParseExact(time?.Trim(), formats, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var end))
        {
            return "mode.invalid";
        }

        var wallTime = date.ToDateTime(end);
        var zone = _clock.LocalTimeZone;
        if (zone.IsInvalidTime(wallTime) || zone.IsAmbiguousTime(wallTime))
        {
            return "mode.ambiguous";
        }
        deadline = new DateTimeOffset(wallTime, zone.GetUtcOffset(wallTime));
        return deadline > _clock.GetUtcNow() ? null : "mode.invalid";
    }

    private Task StartModeAsync(SessionProfile? profile = null, ProcessChoice? process = null,
        DateTimeOffset? deadline = null, bool? onlyOnMains = null)
    {
        if (!CanChangeOptions)
        {
            return Task.CompletedTask;
        }
        _profile = profile;
        _retryProfile = null;
        _process = process;
        _deadline = deadline;
        _manualOnlyOnMains = onlyOnMains ?? _settings.OnlyOnMains;
        var minutes = profile?.Minutes ?? SelectedDurationMinutes;
        var duration = minutes == 0 || process is not null || deadline.HasValue
            ? (TimeSpan?)null : TimeSpan.FromMinutes(minutes);
        return _session.StartConditionalAsync(Requested, duration, deadline,
            process is null ? null : process.IsAlive, (profile?.OnlyOnMains ?? _manualOnlyOnMains) ? ReadPower : null);
    }
}
