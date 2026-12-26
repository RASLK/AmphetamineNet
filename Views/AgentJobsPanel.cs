using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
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

    internal AgentJobsPanel(MainViewModel main, Action<Control> transition)
    {
        _main = main;
        _agents = main.Agents!;
        _transition = transition;
        InitializeComponent();
        ShowJobs.Click += (_, _) =>
        {
            SetExpanded(!Details.IsVisible);
        };
        Previous.Click += (_, _) => Move(-1);
        Next.Click += (_, _) => Move(1);
        Revoke.Click += async (_, _) =>
        {
            if (_selected is { } job)
            {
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
        SetExpanded(false);
        ShowJobs.Focus();
    }

    private void Move(int by)
    {
        var jobs = _agents.Jobs;
        if (jobs.Count > 1)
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
        ShowJobs.Focus();
    }

    internal void Refresh()
    {
        var jobs = _agents.Jobs;
        if (jobs.Count == 0)
        {
            return;
        }
        var index = IndexOfSelection();
        if (index < 0 && _selected is not null)
        {
            // Do not turn a pending click for an expired job into a revocation of its neighbour.
            Details.IsVisible = false;
            ShowJobs.Focus();
        }
        index = Math.Max(index, 0);
        _selected = jobs[index];
        var label = _selected.Request.Label ?? _selected.Current.Profile;
        Summary.Text = !Expanded && jobs.Count == 1 && _selected.Session.IsActive && !string.IsNullOrEmpty(label)
            ? $"{T("agents.more")} · {label}" : _main.AgentSummary;
        AutomationProperties.SetName(ShowJobs, $"{Summary.Text} · {T(Expanded ? "shared.collapse" : "shared.expand")}");
        Disclosure.RenderTransform = Expanded ? ExpandedArrow : null;
        SummaryTime.IsVisible = !Expanded && jobs.Count == 1 && _main.HasSession &&
            _selected.Session.IsActive && _selected.Session.EndsAt.HasValue;
        RefreshTime();
        if (!Details.IsVisible)
        {
            return;
        }
        QuitHint.Text = T("agents.exit");
        var session = _selected.Session;
        var name = label ?? T("agents.more");
        JobName.Text = $"#{_selected.Number} · {name}";
        Previous.IsVisible = Next.IsVisible = jobs.Count > 1;
        AutomationProperties.SetName(Previous, $"{T("agents.more")} {(index + jobs.Count - 1) % jobs.Count + 1}/{jobs.Count}");
        AutomationProperties.SetName(Next, $"{T("agents.more")} {(index + 1) % jobs.Count + 1}/{jobs.Count}");
        State.Text = T(session.Phase switch
        {
            SessionPhase.Starting => "status.starting",
            SessionPhase.Updating => "status.updating",
            SessionPhase.Stopping => "status.stopping",
            SessionPhase.Paused => session.AwaitingPowerStatus ? "prefs.unknown" : "mode.resume",
            SessionPhase.Recovery => "message.restore",
            _ when session.Partial => "status.partial",
            _ => "status.active"
        });
        if (session.IsActive)
        {
            var prefix = session is { Phase: SessionPhase.Active, Partial: false } ? "" : State.Text + " · ";
            State.Text = prefix + T(_selected.Display ? "detail.display" : _selected.Lid ? "shared.computer" : "detail.system") +
                (_selected.Lid ? " · " + T("shared.lid") : "");
        }
        else if (session.Phase == SessionPhase.Recovery)
        {
            if (_agents.LastConfirmed is { } actual)
            {
                State.Text = string.Format(T("agents.unconfirmed"), T(actual.DisplayAwake ? "detail.display" : "detail.system") +
                    (actual.ClosedLid ? " · " + T("detail.lid") : ""));
            }
            else
            {
                State.Text = string.Format(T("agents.unconfirmed"), T(session.Options.PreventDisplaySleep
                    ? "detail.display" : "detail.system") + (session.Options.AllowClosedLid ? " · " + T("detail.lid") : ""));
            }
        }
        RevokeText.Text = T(session.Phase == SessionPhase.Recovery ? "panel.retry" : "agents.stop");
        AutomationProperties.SetName(Revoke, $"{RevokeText.Text} · {JobName.Text}");
        Revoke.IsEnabled = !session.Cancelling && session.Phase != SessionPhase.Stopping;
    }

    internal void RefreshTime(AwakeSession? changed = null)
    {
        if (_selected is not { } job || changed is not null && job.Session != changed)
        {
            return;
        }
        var session = job.Session;
        if (SummaryTime.IsVisible && session.Remaining is { } remaining)
        {
            SummaryTime.Text = FormatRemaining(remaining);
        }
        if (Details.IsVisible)
        {
            Timing.IsVisible = session.IsActive || session.Paused;
            Timing.Text = (job.Current.Mode == "process" ? T("mode.process_end")
                : session.Remaining is { } left ? FormatRemaining(left) : FormatDuration(0)) +
                (job.OnMains ? " · " + T("profile.only_mains") : "");
        }
    }
}
