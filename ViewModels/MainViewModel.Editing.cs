using System.Globalization;
using AmphetamineNet.Services;

namespace AmphetamineNet.ViewModels;

public sealed partial class MainViewModel
{
    private bool _manualOnlyOnMains;

    internal string RetryLabel
    {
        get
        {
            if (NeedsRecovery)
            {
                return Localization.T("panel.recover");
            }
            if (_session.CanRetryPowerEdit)
            {
                return Localization.T("mode.retry_power");
            }
            // After a failed start the switch describes the next quick start. Retry
            // retains the condition of the failed session, which can differ from it.
            if (_session.Phase == SessionPhase.Failed && _retryProfile is null &&
                _manualOnlyOnMains != _settings.OnlyOnMains)
            {
                return Localization.T(_manualOnlyOnMains ? "mode.retry_mains" : "mode.retry_battery");
            }
            return Localization.T("panel.retry");
        }
    }

    internal bool CanEditSessionTime => _session.Phase == SessionPhase.Active && !IsPartial && CanEditSessionPower;
    internal bool CanEditSessionPower => HasSession && _profile is null && _process is null &&
        !IsBusy && !_session.IsClosing && !(_session.Remaining <= TimeSpan.Zero);

    internal DateTimeOffset? LocalSessionEnd => _session.EndsAt is { } end
        ? TimeZoneInfo.ConvertTime(end, _clock.LocalTimeZone) : null;

    internal int? ActiveDurationMinutes => !IsDeadlineSession && _session.CaptureTiming().Length is { } length &&
        length.TotalMinutes is >= 1 and <= 1440 ? (int)length.TotalMinutes : null;

    internal static string FormatDeadlineInput(DateTimeOffset deadline)
    {
        var format = deadline.Ticks % TimeSpan.TicksPerSecond != 0 ? "HH:mm:ss.FFFFFFF"
            : deadline.Second != 0 ? "HH:mm:ss" : "HH:mm";
        return deadline.ToString(format, CultureInfo.InvariantCulture);
    }

    internal string FormatSessionEndInput(DateTimeOffset deadline) => IsDeadlineSession
        ? FormatDeadlineInput(deadline) : deadline.ToString("HH:mm", CultureInfo.InvariantCulture);

    internal string? ResolveEditedDeadline(DateOnly date, string? time, out DateTimeOffset deadline)
    {
        if (LocalSessionEnd is { } original && DateOnly.FromDateTime(original.Date) == date &&
            FormatSessionEndInput(original) == time?.Trim())
        {
            // Preserve the instant behind the displayed value, including any fractional seconds and offset.
            deadline = original;
            return original > _clock.GetUtcNow() ? null : "mode.invalid";
        }

        return ResolveDeadline(date, time, out deadline, allowSeconds: true);
    }

    internal bool TryEditDeadline(long expectedRevision, DateTimeOffset deadline)
    {
        if (!CanEditSessionTime || expectedRevision != _session.TimingRevision)
        {
            return false;
        }

        var previous = CaptureForUndo();
        if (!_session.TryEditTiming(expectedRevision, null, deadline))
        {
            return false;
        }

        OfferUndo(previous);
        return true;
    }
}
