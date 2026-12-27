using AmphetamineNet.Native;
using AmphetamineNet.Services;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace AmphetamineNet.Views;

internal sealed partial class SessionPanel
{
    private static readonly Cursor EditCursor = new(StandardCursorType.Hand);
    private (ToggleSwitch Control, bool Value, bool InSession)? _awaitingConfirmation;
    private IDisposable? _undoExpiry;
    internal Action ConfirmAction { get; init; } = MacStatusItem.ConfirmAction;

    private void InitializeConfirmation()
    {
        SessionHeading.Tapped += (_, e) =>
        {
            if (CanTapHeading)
            {
                ToggleRestart();
                e.Handled = true;
            }
        };
        UndoTime.Click += (_, _) =>
        {
            if (_main.UndoTiming())
            {
                Feedback();
            }
            RefreshConfirmation();
            FocusAfterUndo();
        };
    }

    // The total for multiple owners is read-only. Only the pencil edits the personal time there.
    private bool CanTapHeading => !_main.HasAgentJobs && RestartTimer.IsVisible;

    private void ExpectConfirmation(ToggleSwitch toggle)
    {
        if (_main.HapticsEnabled && IsVisible && toggle.IsEffectivelyVisible && toggle.IsEffectivelyEnabled)
        {
            _awaitingConfirmation = (toggle, toggle.IsChecked == true, _main.HasSession);
        }
    }

    private void Feedback()
    {
        if (_main.HapticsEnabled && !_main.Session.IsClosing && IsVisible &&
            !PreferencesHost.IsVisible && !AppearancePage.IsVisible)
        {
            ConfirmAction();
        }
    }

    private bool IsSwitchConfirmed(ToggleSwitch toggle, bool value)
    {
        if (toggle == PowerSwitch)
        {
            return _main.OnlyOnMains == value;
        }

        if (toggle == DisplaySwitch)
        {
            // On macOS, loss of lid protection does not invalidate the display request.
            return !_main.IsPaused && _main.DisplayChecked == value &&
                (!_main.IsSessionActive || _main.SupportsClosedLid || !_main.Session.Lost);
        }

        return !_main.IsPaused && _main.LidChecked == value && (!_main.IsSessionActive || !_main.PendingLidRestore);
    }

    private void OnTimingEdited()
    {
        _undoExpiry?.Dispose();
        _undoExpiry = null;
        RefreshRecentDuration();
        RefreshActions();
        RefreshConfirmation();
        Feedback();
    }

    private void RefreshConfirmation()
    {
        if (_awaitingConfirmation is { } pending && !_main.IsBusy)
        {
            _awaitingConfirmation = null;
            // After cancellation or expiry a matching default is not an applied change.
            if (pending.InSession == _main.HasSession && IsSwitchConfirmed(pending.Control, pending.Value))
            {
                Feedback();
            }
        }

        SessionHeading.Cursor = CanTapHeading ? EditCursor : null;
        var hint = CanTapHeading ? Localization.T(_restart ? "panel.cancel" : "panel.icon_edit") : null;
        ToolTip.SetTip(SessionHeading, hint);
        AutomationProperties.SetHelpText(SessionHeading, hint ?? "");
        var delay = _main.UndoRemaining;
        var show = delay > TimeSpan.Zero && SessionTools.IsVisible;
        if (show && _undoExpiry is null)
        {
            _undoExpiry = DispatcherTimer.RunOnce(ExpireUndo, delay);
        }
        else if (!show)
        {
            _undoExpiry?.Dispose();
            _undoExpiry = null;
        }
        UndoBar.IsVisible = show;
        CompactText.IsVisible = !show;
        Grid.SetColumn(Compact, show ? 1 : 0);
    }

    private void ExpireUndo()
    {
        _undoExpiry = null;
        var focused = UndoTime.IsFocused;
        RefreshLayout();
        RefreshConfirmation();
        if (focused && !UndoBar.IsVisible)
        {
            FocusAfterUndo();
        }
    }

    private void FocusAfterUndo()
    {
        if (RestartTimer.IsEffectivelyVisible)
        {
            RestartTimer.Focus(NavigationMethod.Tab);
        }
    }

    private void CancelConfirmation()
    {
        _awaitingConfirmation = null;
        _undoExpiry?.Dispose();
        _undoExpiry = null;
        UndoBar.IsVisible = false;
    }
}
