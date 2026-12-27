using AmphetamineNet.Services;

namespace AmphetamineNet.ViewModels;

public sealed partial class MainViewModel
{
    private readonly record struct PreviousTiming(AwakeSession.TimingSnapshot Timing, long Revision,
        int Duration, int? Custom, int LastTimer);

    private PreviousTiming? _undo;
    private long _editedAt;
    internal static readonly TimeSpan UndoWindow = TimeSpan.FromSeconds(8);
    internal event Action? TimingEdited;

    private PreviousTiming? CaptureForUndo() => CanEditSessionTime
        ? new(_session.CaptureTiming(), _session.TimingRevision, SelectedDurationMinutes, CustomDurationMinutes, LastTimerMinutes)
        : null;

    private void OfferUndo(PreviousTiming? previous)
    {
        if (previous is not { } before || before.Revision + 1 != _session.TimingRevision || !CanEditSessionTime)
        {
            return;
        }
        _undo = before;
        _editedAt = _clock.GetTimestamp();
        TimingEdited?.Invoke();
    }

    internal TimeSpan UndoRemaining
    {
        get
        {
            if (_undo is not { } before || before.Revision + 1 != _session.TimingRevision || !CanEditSessionTime)
            {
                return TimeSpan.Zero;
            }
            var window = UndoWindow - _clock.GetElapsedTime(_editedAt);
            if ((before.Timing.Deadline ?? before.Timing.DurationEnd) is { } end)
            {
                var untilEnd = end - _clock.GetUtcNow();
                if (untilEnd < window)
                {
                    window = untilEnd;
                }
            }
            return window > TimeSpan.Zero ? window : TimeSpan.Zero;
        }
    }

    // Restore the original absolute end, including any elapsed seconds. Never
    // resurrect a stopped session or overwrite options edited since the change.
    internal bool UndoTiming()
    {
        if (_undo is not { } before || UndoRemaining <= TimeSpan.Zero ||
            !_session.TryRestoreTiming(before.Revision + 1, before.Timing))
        {
            return false;
        }
        _undo = null;
        LastTimerMinutes = before.LastTimer;
        if (before.Duration != SelectedDurationMinutes || before.Custom != CustomDurationMinutes)
        {
            _settings.DurationMinutes = before.Duration;
            _settings.CustomDurationMinutes = before.Custom;
            PersistSettings();
            OnPropertyChanged(nameof(SelectedDurationMinutes));
            OnPropertyChanged(nameof(CustomDurationMinutes));
            MenuChanged?.Invoke();
        }
        return true;
    }
}
