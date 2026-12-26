namespace AmphetamineNet.Services;

/// <summary>Dispatcher-owned jobs. Only the local UI can revoke a job without its originating bridge and handle.</summary>
internal sealed class AgentSessions(SharedPowerRequests power, AwakeSession manual, Func<IReadOnlyList<SessionProfile>> profiles,
    TimeProvider clock, Action<Action> post, Func<bool?> readPower, Func<int, long?> readStart)
{
    internal sealed class Job(Guid client, int number, AgentArguments request, AwakeSession session)
    {
        internal readonly Guid Client = client;
        internal readonly Guid Id = Guid.NewGuid();
        internal readonly int Number = number;
        internal readonly AwakeSession Session = session;
        internal readonly AgentArguments Request = request;
        internal AgentArguments Current = request;
        internal bool OnMains;
        internal HashSet<Guid>? Extensions;
        internal Dictionary<Guid, AgentArguments>? Replacements;

        internal bool Display => Session.IsActive && Session.Applied.DisplayAwake &&
            !(Session.Lost && !Session.SupportsClosedLid);
        internal bool Lid => Session.IsActive && Session.Applied.ClosedLid && !Session.Lost;
    }

    private readonly List<Job> _jobs = [];
    // Remember completed acquisitions as well. A delayed retry must not start a second session.
    private readonly Queue<(Guid Request, Guid Client, Guid Lease, SessionPhase Phase)> _ended = new();
    private int _sequence;
    internal IReadOnlyList<Job> Jobs => _jobs;
    internal AppliedAwakeOptions? LastConfirmed => power.LastConfirmed;
    internal int? LastFailedJob { get; private set; }
    internal event Action? Changed;
    internal event Action? PowerObserved;
    internal event Action<AwakeSession>? TimeChanged;

    internal async Task<McpReply> HandleAsync(AgentCall call, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var args = AgentArguments.Parse(call);
        if (args is null)
        {
            return McpReply.Error("invalid_arguments", "Use the declared fields for one mode and nonempty UUIDs.");
        }
        if (call.Tool == "awake_profiles")
        {
            var choices = profiles().Where(p => p.IsValid).Select(p => new
            {
                name = p.Name, minutes = p.Minutes, display = p.Display, lid = p.Lid, onlyOnMains = p.OnlyOnMains
            });
            return McpReply.Success(new { profiles = choices });
        }
        if (call.Tool == "awake_acquire")
        {
            return await StartAsync(call.Client, args, token);
        }
        if (args.LeaseId is null)
        {
            return McpReply.Success(new
            {
                pendingJobs = _jobs.Count,
                activeJobs = _jobs.Count(j => j.Session.IsActive),
                manualActive = manual.IsActive,
                supportsLid = manual.SupportsClosedLid,
                recovery = manual.Phase == SessionPhase.Recovery || _jobs.Any(j => j.Session.Phase == SessionPhase.Recovery)
            });
        }

        var job = _jobs.Find(j => j.Client == call.Client && j.Id == args.LeaseId);
        if (job is null)
        {
            foreach (var old in _ended)
            {
                if (old.Client == call.Client && old.Lease == args.LeaseId && call.Tool is "awake_release" or "awake_status")
                {
                    return Finished(old.Phase);
                }
            }
            return McpReply.Error("unknown_lease", "Use your own leaseId on the original connection.");
        }
        var session = job.Session;
        switch (call.Tool)
        {
            case "awake_release":
                await RevokeAsync(job);
                break;
            case "awake_update":
                if (args.RequestId is { } replacement && job.Replacements?.TryGetValue(replacement, out var previous) == true)
                {
                    return previous == args ? Describe(job) : Conflict();
                }
                if (session.Phase is not (SessionPhase.Active or SessionPhase.Paused))
                {
                    return McpReply.Error("not_ready", "Check the job state before updating.");
                }
                if (args.Mode is not null)
                {
                    return await StartAsync(call.Client, args, token, job);
                }
                var options = new AwakeOptions(args.Lid ?? session.Options.AllowClosedLid,
                    args.Display ?? session.Options.PreventDisplaySleep);
                if (options.AllowClosedLid && !session.SupportsClosedLid)
                {
                    return UnsupportedLid();
                }
                job.OnMains = args.OnlyOnMains ?? job.OnMains;
                await session.UpdateConditionsAsync(options, job.OnMains ? readPower : null);
                break;
            case "awake_extend":
                var request = args.RequestId!.Value;
                if (job.Extensions?.Contains(request) == true)
                {
                    break;
                }
                if (!session.CanExtend || job.Extensions?.Count >= 256)
                {
                    return McpReply.Error("cannot_extend", "Only a running duration timer can be extended, up to 256 times.");
                }
                (job.Extensions ??= []).Add(request);
                session.Extend();
                break;
        }
        return Describe(job);
    }

    private async Task<McpReply> StartAsync(Guid client, AgentArguments args, CancellationToken token, Job? replace = null)
    {
        var request = args.RequestId!.Value;
        foreach (var existing in _jobs)
        {
            if (existing.Request.RequestId == request)
            {
                return replace is null && existing.Client == client && existing.Request == args ? Describe(existing) : Conflict();
            }
        }
        foreach (var old in _ended)
        {
            if (old.Request == request)
            {
                return replace is null && old.Client == client ? Finished(old.Phase) : Conflict();
            }
        }
        if ((replace is null && _jobs.Count >= 32) || manual.IsClosing || manual.Phase == SessionPhase.Recovery ||
            _jobs.Any(j => j.Session.Phase == SessionPhase.Recovery))
        {
            return McpReply.Error("not_ready", "Check the desktop for pending restoration or the 32-job limit.");
        }
        if (replace?.Replacements?.Count >= 256)
        {
            return McpReply.Error("change_limit", "This job has reached 256 mode changes.");
        }

        SessionProfile? profile = null;
        if (args.Profile is not null)
        {
            foreach (var candidate in profiles())
            {
                if (!candidate.IsValid || candidate.Name != args.Profile)
                {
                    continue;
                }
                if (profile is not null)
                {
                    return McpReply.Error("ambiguous_profile", "Rename duplicate profiles in the app.");
                }
                profile = candidate;
            }
            if (profile is null)
            {
                return McpReply.Error("unknown_profile", "Select an exact name from awake_profiles.");
            }
        }
        var options = new AwakeOptions(profile?.Lid ?? args.Lid ?? replace?.Session.Options.AllowClosedLid ?? false,
            profile?.Display ?? args.Display ?? replace?.Session.Options.PreventDisplaySleep ?? false);
        if (options.AllowClosedLid && !manual.SupportsClosedLid)
        {
            return UnsupportedLid();
        }
        var deadline = args.Deadline;
        if (deadline <= clock.GetUtcNow())
        {
            return McpReply.Error("expired", "Choose a future date and time with a UTC offset.");
        }
        var minutes = profile?.Minutes ?? args.Minutes ?? 0;
        var session = replace?.Session ?? new AwakeSession(power.CreateClient(allowAuthorization: false), clock, post);
        var job = replace ?? new Job(client, ++_sequence, args, session);
        job.OnMains = profile?.OnlyOnMains ?? args.OnlyOnMains ?? job.OnMains;
        if (replace is null)
        {
            LastFailedJob = null;
            _jobs.Add(job);
            session.Changed += () => OnChanged(job);
            session.PowerObserved += () => PowerObserved?.Invoke();
            session.TimeChanged += () => TimeChanged?.Invoke(session);
        }
        else
        {
            (job.Replacements ??= []).Add(request, args);
            job.Current = args;
        }
        // Pin process identity on its first worker sample. A recycled PID must never extend the job.
        long? started = null;
        bool Alive()
        {
            var observed = readStart(args.Pid!.Value);
            started ??= observed;
            return started is > 0 && started == observed;
        }

        var operation = session.StartConditionalAsync(options, minutes > 0 ? TimeSpan.FromMinutes(minutes) : null,
            deadline, args.Pid.HasValue ? Alive : null, job.OnMains ? readPower : null, replace: replace is not null);
        // Only a cancelled in-flight acquisition is rolled back. Timeout or EOF after
        // acknowledgement cannot imply that the user's work has finished.
        using var registration = token.Register(() => post(() =>
        {
            if (replace is null && !operation.IsCompleted && session.Phase == SessionPhase.Starting)
            {
                session.Cancel();
            }
        }));
        await operation;
        return Describe(job);
    }

    private void OnChanged(Job job)
    {
        if (job.Session.Phase is SessionPhase.Ended or SessionPhase.Failed && _jobs.Remove(job))
        {
            if (job.Session.Phase == SessionPhase.Failed)
            {
                LastFailedJob = job.Number;
            }
            if (_ended.Count == 256)
            {
                _ended.Dequeue();
            }
            _ended.Enqueue((job.Request.RequestId!.Value, job.Client, job.Id, job.Session.Phase));
            job.Session.Dispose();
        }
        Changed?.Invoke();
    }

    internal Task RevokeAsync(Job job) => _jobs.Contains(job) ? job.Session.StopAsync() : Task.CompletedTask;

    private McpReply Describe(Job job)
    {
        var session = job.Session;
        if (session.Phase is SessionPhase.Ended or SessionPhase.Failed)
        {
            return Finished(session.Phase);
        }
        var state = session.Partial ? "partial" : session.Phase.ToString().ToLowerInvariant();
        if (session.Phase == SessionPhase.Recovery)
        {
            var actual = power.LastConfirmed;
            return McpReply.Success(new
            {
                leaseId = job.Id, state, code = "release_unconfirmed", mode = job.Current.Mode,
                active = (bool?)null, display = actual?.DisplayAwake, lid = actual?.ClosedLid,
                message = "Release unconfirmed. Flags describe all OS requests if known. Retry awake_release.",
                pendingLidRestore = session.PendingLidRestore
            }) with { IsError = true };
        }
        return McpReply.Success(new
        {
            leaseId = job.Id, state, mode = job.Current.Mode,
            active = session.IsActive, display = job.Display, lid = job.Lid,
            onlyOnMains = job.OnMains, awaitingPowerStatus = session.AwaitingPowerStatus,
            remainingSeconds = session.Remaining is { } time ? (long?)Math.Ceiling(time.TotalSeconds) : null,
            endsAt = session.EndsAt, canExtend = session.CanExtend,
            pendingLidRestore = session.PendingLidRestore
        });
    }

    private static McpReply Finished(SessionPhase phase) => phase == SessionPhase.Failed
        ? McpReply.Error("apply_failed", "The OS did not accept the request. This job is inactive.")
        : McpReply.Success(new { state = "ended", active = false });

    private static McpReply Conflict() => McpReply.Error("request_conflict", "Use a fresh requestId for each independent job.");
    private static McpReply UnsupportedLid() => McpReply.Error("unsupported_lid", "This platform does not support closed-lid mode.");
}
