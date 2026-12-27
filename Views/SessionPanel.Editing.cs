using System.Globalization;
using AmphetamineNet.Services;

namespace AmphetamineNet.Views;

internal sealed partial class SessionPanel
{
    private long? _editingRevision;

    private void CloseSessionEditor()
    {
        _restart = false;
        _editingRevision = null;
        ResetMode();
    }

    private void RefreshSessionEditor()
    {
        // An option update keeps the draft. Ending or changing the schedule invalidates it.
        if (_restart && (_editingRevision != _main.Session.TimingRevision || !_main.IsSessionActive ||
            _compact || _main.IsPartial || _main.Session.Cancelling))
        {
            CloseSessionEditor();
        }
        else if (!_main.CanStart && !_restart && _mode != StartMode.Duration)
        {
            ResetMode();
        }
    }

    private void PrefillTimeEditor(StartMode mode)
    {
        ClearTimeError();
        var now = _main.LocalNow;
        var today = DateOnly.FromDateTime(now.Date);
        _editorDate = today;
        if (mode == StartMode.Custom)
        {
            var activeDuration = _restart ? _main.ActiveDurationMinutes : null;
            TimeInput.Text = (activeDuration ?? _main.CustomDurationMinutes ?? 45).ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            var end = _restart ? _main.LocalSessionEnd : null;
            var nextHour = now.AddHours(1);
            var endDate = DateOnly.FromDateTime((end ?? nextHour).Date);
            if (endDate > today.AddDays(1))
            {
                _editorDate = endDate;
            }
            SelectDay(endDate == today.AddDays(1));
            TimeInput.Text = end is { } exact ? _main.FormatSessionEndInput(exact)
                : nextHour.ToString("HH:mm", CultureInfo.InvariantCulture);
        }
        UpdateTimeLabels();
    }

    private string DayLabel(DateOnly date)
    {
        var days = date.DayNumber - DateOnly.FromDateTime(_main.LocalNow.Date).DayNumber;
        return days switch
        {
            0 => $"{Localization.T("mode.today")} · {date:dd.MM}",
            1 => $"{Localization.T("mode.tomorrow")} · {date:dd.MM}",
            _ => date.ToString("d", CultureInfo.CurrentUICulture),
        };
    }
}
