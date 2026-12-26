using AmphetamineNet.Services;

namespace AmphetamineNet.ViewModels;

public sealed partial class MainViewModel
{
    internal AgentSessions? Agents { get; private set; }
    internal bool HasAgentJobs => Agents is { Jobs.Count: > 0 };

    internal string AgentProtectionText
    {
        get
        {
            var status = TrayVisual;
            return status.Mark is TrayMark.Timed or TrayMark.Process or TrayMark.Unlimited
                ? FormatOptions(status.Display, status.Lid) : AgentSummary;
        }
    }

    internal void AttachAgents(SharedPowerRequests power, Action<Action> post)
    {
        Agents = new AgentSessions(power, _session, () => Profiles, _clock, post, ReadPower, SessionSources.ReadProcessStart);
        Agents.Changed += OnAgentChanged;
        Agents.PowerObserved += OnPowerObserved;
        Agents.TimeChanged += OnAgentTimeChanged;
    }

    // Recheck on the UI thread. A queued call may have arrived just before the user disabled MCP.
    internal Task<McpReply> HandleAgentCallAsync(AgentCall call, CancellationToken token) =>
        EnableMcp && !StartupBlocked && !_session.IsClosing && Agents is { } agents
            ? agents.HandleAsync(call, token)
            : Task.FromResult(McpReply.Error("unavailable", "Check Settings and sleep recovery in the desktop app."));

    private void OnAgentChanged() => MenuChanged?.Invoke();
    private void OnAgentTimeChanged(AwakeSession changed)
    {
        // An option can have a countdown even when the computer is protected indefinitely.
        var overview = SharedProtection;
        if (changed == overview.Computer.Timer || changed == overview.Display.Timer || changed == overview.Lid.Timer)
        {
            CountdownChanged?.Invoke();
        }
    }

    internal void ReportCleanupFailure()
    {
        _settingsWarning = "message.restore";
        Refresh();
    }

    internal string AgentSummary
    {
        get
        {
            var active = 0;
            var jobs = Agents!.Jobs;
            for (var i = 0; i < jobs.Count; i++)
            {
                if (jobs[i].Session.IsActive)
                {
                    active++;
                }
            }
            return string.Format(Localization.T("agents.summary"), active, jobs.Count);
        }
    }

    // The three requests can end independently. Resolve the last confirmed owner of
    // each capability without allocating collections or maintaining another timer.
    internal readonly record struct ProtectionPeriod(AwakeSession? Timer, int Processes, bool Unlimited)
    {
        internal bool Active => Timer is not null || Processes > 0 || Unlimited;

        internal ProtectionPeriod Include(AwakeSession session, bool process)
        {
            if (Unlimited)
            {
                return this;
            }
            if (!session.EndsAt.HasValue)
            {
                return process ? this with { Processes = Processes + 1 } : new(null, 0, true);
            }
            return Timer is null || session.EndsAt > Timer.EndsAt ? this with { Timer = session } : this;
        }

        internal string Text => Unlimited ? Localization.FormatDuration(0)
            : Processes > 0 ? Localization.T(Timer is not null ? "shared.jobs"
                : Processes > 1 ? "shared.processes" : "mode.process_end")
            : Timer?.Remaining is { } time ? Localization.FormatRemaining(time) : "";

        // Each option is a subset of the computer owners. Equal process counts
        // therefore mean the very same owners, even with multiple independent jobs.
        internal bool EndsWithComputer(ProtectionPeriod computer) => Unlimited == computer.Unlimited &&
            Processes == computer.Processes && Timer?.EndsAt == computer.Timer?.EndsAt;
    }

    internal readonly record struct ProtectionOverview(TrayVisual Visual, ProtectionPeriod Computer,
        ProtectionPeriod Display, ProtectionPeriod Lid)
    {
        internal bool Active => Visual.Mark is TrayMark.Timed or TrayMark.Unlimited or TrayMark.Process;
        internal string Status => Localization.T(Visual.Mark switch
        {
            TrayMark.Paused => "mode.paused",
            TrayMark.Recovery => "status.restore",
            TrayMark.Failed => "status.failed",
            TrayMark.Pending => "status.updating",
            _ when Visual.Partial => "status.partial",
            _ => "shared.total",
        });

        // A short option must not inherit the lifetime of a longer computer request.
        internal string Detail
        {
            get
            {
                var joint = Display.Active && Display.EndsWithComputer(Computer);
                var text = Localization.T(joint ? "detail.display" :
                    Display.Active || Lid.Active ? "shared.computer" : "detail.system");
                if (Display.Active && !joint)
                {
                    text += $" · {Localization.T("shared.screen")} {Display.Text}";
                }
                if (Lid.Active)
                {
                    text += " · " + Localization.T("shared.lid");
                    if (!Lid.EndsWithComputer(Computer))
                    {
                        text += " " + Lid.Text;
                    }
                }
                return text;
            }
        }
    }

    internal ProtectionOverview SharedProtection
    {
        get
        {
            var manual = ManualTrayVisual;
            if (manual.Mark == TrayMark.Recovery)
            {
                return new(manual, default, default, default);
            }
            var computer = default(ProtectionPeriod);
            var screen = default(ProtectionPeriod);
            var lid = default(ProtectionPeriod);
            var pending = IsBusy;
            var partial = IsPartial || manual.Mark == TrayMark.Failed;
            if (IsSessionActive)
            {
                computer = computer.Include(_session, IsProcessSession);
                screen = EffectiveDisplay ? computer : default;
                lid = EffectiveLid ? computer : default;
            }

            var jobs = Agents!.Jobs;
            for (var i = 0; i < jobs.Count; i++)
            {
                var job = jobs[i];
                var session = job.Session;
                if (session.Phase == SessionPhase.Recovery)
                {
                    return new(new(TrayMark.Recovery), default, default, default);
                }
                pending |= session.Busy;
                if (!session.IsActive)
                {
                    continue;
                }
                var process = job.Current.Mode == "process";
                partial |= session.Partial;
                computer = computer.Include(session, process);
                if (job.Display)
                {
                    screen = screen.Include(session, process);
                }
                if (job.Lid)
                {
                    lid = lid.Include(session, process);
                }
            }

            if (!computer.Active)
            {
                var inactive = pending ? TrayMark.Pending : partial ? TrayMark.Failed : TrayMark.Paused;
                return new(new(inactive), default, default, default);
            }
            var mark = computer.Unlimited ? TrayMark.Unlimited : computer.Processes > 0 ? TrayMark.Process : TrayMark.Timed;
            return new(new(mark, screen.Active, lid.Active, partial), computer, screen, lid);
        }
    }

    internal string PersonalTitle
    {
        get
        {
            if (IsPaused)
            {
                var cause = Localization.T(_session.AwaitingPowerStatus ? "prefs.unknown" : "mode.resume");
                var left = RemainingText.Length == 0 ? "" : $" · {RemainingText}";
                return $"{Localization.T("shared.mine")}{left} · {cause}";
            }
            if (IsBusy || CanRetry && !IsSessionActive)
            {
                return $"{Localization.T("shared.mine")} · {StatusText}";
            }
            if (!HasSession)
            {
                return Localization.T("shared.next");
            }
            var name = ProfileName is { } profile ? $"{Localization.T("shared.mine")} · {profile}"
                : Localization.T(IsTimedSession ? "shared.timer" : "shared.mine");
            var time = IsTimedSession ? RemainingText : IsProcessSession ? ProcessLabel : Localization.FormatDuration(0);
            return $"{name} · {time}";
        }
    }

    private string? AgentWarning
    {
        get
        {
            if (Agents is not { Jobs: var jobs })
            {
                return null;
            }
            string? warning = null;
            for (var i = 0; i < jobs.Count; i++)
            {
                var job = jobs[i];
                if (job.Session.Phase == SessionPhase.Recovery)
                {
                    return Localization.T("message.restore");
                }
                if (warning is not null || !job.Session.Partial)
                {
                    continue;
                }
                var screen = job.Session.Options.PreventDisplaySleep && !job.Display;
                var lid = job.Session.Options.AllowClosedLid && !job.Lid;
                if (screen || lid)
                {
                    warning = string.Format(Localization.T(screen && lid ? "shared.no_both" :
                        screen ? "shared.no_screen" : "shared.no_lid"), job.Number);
                }
                else if (job.Display && !job.Session.Options.PreventDisplaySleep)
                {
                    warning = Localization.T("message.display_release");
                }
            }
            return warning;
        }
    }

    internal double? TrayProgress => !HasAgentJobs ? SessionProgress :
        SharedProtection is { Visual.Mark: TrayMark.Timed } overview ? overview.Computer.Timer?.Progress : null;

    private string SharedTrayTimer => SharedProtection is { Visual.Mark: TrayMark.Timed } overview
        ? overview.Computer.Text : "";

    internal bool TrayMains
    {
        get
        {
            if (IsSessionActive && !OnlyOnMains)
            {
                return false;
            }
            var active = IsSessionActive;
            if (Agents is { Jobs: var jobs })
            {
                for (var i = 0; i < jobs.Count; i++)
                {
                    if (jobs[i].Session.IsActive)
                    {
                        if (!jobs[i].OnMains)
                        {
                            return false;
                        }
                        active = true;
                    }
                }
            }
            return active;
        }
    }
}
