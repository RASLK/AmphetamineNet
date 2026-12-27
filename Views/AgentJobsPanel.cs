using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using static AmphetamineNet.Services.Localization;

namespace AmphetamineNet.Views;

/// <summary>One stable selection, even when a different agent finishes during a click.</summary>
internal sealed partial class AgentJobsPanel : UserControl
{
    private static readonly RotateTransform ExpandedArrow = new(180);
    private readonly MainViewModel _main;
    private readonly AgentSessions _agents;
    private readonly Action<Control> _transition;
    private AgentSessions.Job? _selected;
    internal bool Expanded => Details.IsVisible;
    internal bool ContainsFocus => TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Control focused &&
        this.IsVisualAncestorOf(focused);

    internal AgentJobsPanel(MainViewModel main, Action<Control> transition)
    {
        _main = main;
        _agents = main.Agents!;
        _transition = transition;
        InitializeComponent();
        ShowJobs.Click += (_, _) =>
        {
            if (Expanded)
            {
                Collapse();
            }
            else
            {
                SetExpanded(true);
            }
        };
        Previous.Click += (_, _) => Move(-1);
        Next.Click += (_, _) => Move(1);
        Details.KeyDown += OnDetailsKeyDown;
        Revoke.Click += async (_, _) =>
        {
            if (Expanded && Revoke.IsEnabled && _selected is { } job)
            {
                if (Revoke.IsFocused)
                {
                    ShowJobs.Focus(NavigationMethod.Tab);
                }
                await _agents.RevokeAsync(job);
            }
        };
    }

    private void SetExpanded(bool expanded)
    {
        Details.IsVisible = expanded;
        Refresh();
        _transition(expanded ? Details : ShowJobs);
    }

    internal void Collapse()
    {
        QuitHint.IsVisible = false;
        ShowJobs.Focus(NavigationMethod.Tab);
        SetExpanded(false);
    }

    private void OnDetailsKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None || !Previous.IsFocused && !Next.IsFocused)
        {
            return;
        }
        var rtl = FlowDirection == FlowDirection.RightToLeft;
        if (e.Key == (rtl ? Key.Right : Key.Left))
        {
            Move(-1);
            e.Handled = true;
        }
        else if (e.Key == (rtl ? Key.Left : Key.Right))
        {
            Move(1);
            e.Handled = true;
        }
    }

    private void Move(int by)
    {
        var jobs = _agents.Jobs;
        if (jobs.Count > 1 && !Revoke.IsPressed)
        {
            var index = IndexOfSelection();
            _selected = jobs[(index + jobs.Count + by) % jobs.Count];
            Refresh();
        }
    }

    private int IndexOfSelection()
    {
        var jobs = _agents.Jobs;
        for (var i = 0; i < jobs.Count; i++)
        {
            if (jobs[i] == _selected)
            {
                return i;
            }
        }
        return -1;
    }

    internal void ShowForExit()
    {
        Details.IsVisible = QuitHint.IsVisible = true;
        Refresh();
        ShowJobs.Focus(NavigationMethod.Tab);
    }

    internal void Refresh()
    {
        var jobs = _agents.Jobs;
        if (jobs.Count == 0)
        {
            return;
        }
        var index = IndexOfSelection();
        if (index < 0 && _selected is { } previous)
        {
            if (Expanded)
            {
                // Disarm a release for the old selection even if Stopping already cleared its focus.
                if (ContainsFocus)
                {
                    ShowJobs.Focus(NavigationMethod.Tab);
                }
                Details.IsVisible = false;
            }
            index = 0;
            while (index < jobs.Count - 1 && jobs[index].Number < previous.Number)
            {
                index++;
            }
        }
        index = Math.Max(index, 0);
        _selected = jobs[index];
        var label = _selected.Request.Label ?? _selected.Current.Profile;
        Summary.Text = _main.AgentSummary;
        AutomationProperties.SetName(ShowJobs, $"{Summary.Text} · {T(Expanded ? "shared.collapse" : "shared.expand")}");
        Disclosure.RenderTransform = Expanded ? ExpandedArrow : null;
        var pausedSummary = _main.AgentPauseSummary;
        PausedSummary.Text = pausedSummary;
        PausedSummary.IsVisible = pausedSummary.Length != 0;
        AutomationProperties.SetHelpText(ShowJobs, pausedSummary);
        if (!Expanded)
        {
            return;
        }
        QuitHint.Text = T("agents.exit");
        var session = _selected.Session;
        JobName.Text = label is null ? string.Format(T("agents.job"), _selected.Number) : $"#{_selected.Number} · {label}";
        if (jobs.Count == 1 && (Previous.IsFocused || Next.IsFocused))
        {
            ShowJobs.Focus(NavigationMethod.Tab);
        }
        Previous.IsVisible = Next.IsVisible = jobs.Count > 1;
        Position.IsVisible = jobs.Count > 1;
        Position.Text = $"{index + 1} / {jobs.Count}";
        AutomationProperties.SetName(Previous, T("agents.previous"));
        AutomationProperties.SetName(Next, T("agents.next"));
        AutomationProperties.SetName(JobSelection, Position.IsVisible ? $"{JobName.Text} · {Position.Text}" : JobName.Text);
        State.Text = session.Phase switch
        {
            SessionPhase.Starting => T("status.starting"),
            SessionPhase.Updating => T("status.updating"),
            SessionPhase.Stopping => T("status.stopping"),
            SessionPhase.Paused => $"{T("mode.paused")} · {T(session.AwaitingPowerStatus ? "prefs.unknown" : "mode.resume")}",
            SessionPhase.Recovery => T("message.restore"),
            _ when session.Partial => T("status.partial"),
            _ => T("status.active")
        };
        if (session.IsActive)
        {
            if (_agents.LastConfirmed is null)
            {
                State.Text = T("status.await");
            }
            else
            {
                var actual = MainViewModel.FormatProtectionScope(_selected.Display, _selected.Lid);
                State.Text = session is { Phase: SessionPhase.Active, Partial: false } ? actual : $"{State.Text} · {actual}";
                if (MainViewModel.AgentJobWarning(_selected) is { } reason)
                {
                    State.Text += "\n" + reason;
                }
            }
        }
        else if (session.Phase == SessionPhase.Recovery && _agents.LastConfirmed is { } confirmed)
        {
            State.Text = string.Format(T("agents.unconfirmed"),
                MainViewModel.FormatProtectionScope(confirmed.DisplayAwake, confirmed.ClosedLid));
        }
        RevokeText.Text = T(session.Phase == SessionPhase.Recovery ? "panel.retry" : "agents.stop");
        AutomationProperties.SetName(Revoke, $"{RevokeText.Text} · {JobName.Text}");
        var help = T(session.Phase == SessionPhase.Recovery ? "message.restore" : "agents.release_hint");
        ToolTip.SetTip(Revoke, help);
        AutomationProperties.SetHelpText(Revoke, help);
        var canRevoke = !session.Cancelling && session.Phase != SessionPhase.Stopping;
        if (!canRevoke && Revoke.IsFocused)
        {
            ShowJobs.Focus(NavigationMethod.Tab);
        }
        Revoke.IsEnabled = canRevoke;
        RefreshTime();
    }

    internal void RefreshTime(AwakeSession? changed = null)
    {
        if (!Expanded || _selected is not { } job || changed is not null && job.Session != changed)
        {
            return;
        }
        var session = job.Session;
        var titleHasTiming = session.IsActive && _agents.Jobs.Count == 1 && !_main.IsSessionActive &&
            !_main.NeedsRecovery && _agents.LastConfirmed.HasValue;
        var timing = (session.IsActive || session.Paused) && !titleHasTiming
            ? job.Current.Mode == "process" ? T("mode.process_end")
              : session.Remaining is { } left ? FormatRemaining(left) : FormatDuration(0)
            : null;
        var mains = job.OnMains && session.IsActive ? T("profile.only_mains") : null;
        Timing.IsVisible = timing is not null || mains is not null;
        Timing.Text = timing is not null && mains is not null ? $"{timing} · {mains}" : timing ?? mains;
    }
}
