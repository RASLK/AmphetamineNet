using Avalonia;
using Avalonia.Styling;
using Avalonia.Threading;
using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;

namespace AmphetamineNet.Views;

/// <summary>Updates only the tray image. Menu commands, accessibility text and countdown have their own events.</summary>
internal sealed class TrayAnimator : IDisposable
{
    private readonly MainViewModel _main;
    private readonly Application? _application = Application.Current;
    private readonly Action<TrayFrame> _show;
    private readonly bool _native;
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Background);
    private readonly TimeProvider _clock;
    private readonly long _started;
    private double Elapsed => _clock.GetElapsedTime(_started).TotalSeconds;
    private readonly TrayPower _power;
    private TrayFrame _still;
    private double _hover;
    private double _lastTick;
    private double _phaseStart;
    private (int Level, double Start)? _extension;
    private TrayFrame? _confirmed;
    private double? _updatingSince;
    private PoseTransition? _lid;
    private PoseTransition? _light;
    private PoseTransition? _mains;
    private PoseTransition? _mark;
    private TrayMark _fromMark;
    private bool _inside;
    private bool _disposed;

    internal TrayFrame? Current { get; private set; }
    internal bool IsSavingPower { get; private set; }
    internal event Action<TrayFrame>? FrameChanged;

    internal TrayAnimator(MainViewModel main, Action<TrayFrame> show, bool native, TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
        _started = _clock.GetTimestamp();
        _main = main;
        _show = show;
        _native = native;
        _power = new(main.ReadPower);
        _timer.Tick += Tick;
        _main.MenuChanged += Refresh;
        _main.CountdownChanged += Refresh;
        _main.AppearanceChanged += Refresh;
        if (_application is not null)
        {
            _application.ActualThemeVariantChanged += ThemeChanged;
        }
        Refresh();
    }

    internal static string SystemTheme => Application.Current?.ActualThemeVariant == ThemeVariant.Dark ? "dark" : "light";

    internal static TrayFrame Snapshot(MainViewModel main)
    {
        var theme = main.Theme == "system" ? SystemTheme : main.Theme;
        return TrayFrame.Create(main.TrayVisual, theme, main.TrayProgress, main.TrayMains);
    }

    private void ThemeChanged(object? sender, EventArgs args) => Refresh();

    private void Refresh()
    {
        var next = Snapshot(_main);
        var now = Elapsed;
        if (_native)
        {
            // Only visible digits take space away from the landscape.
            next = next with { Scene = 0, Compact = _main.TrayTimer.Length != 0 };
        }
        var previous = _confirmed ?? _still;
        // Release and reapply both pass through Pending.
        // Keep the last confirmed geometry until a result or the feedback deadline.
        var updating = _confirmed.HasValue && next.Visual.Mark == TrayMark.Pending && !_main.Session.Cancelling;
        var stateChanged = _native ? !updating && next.Visual.Mark != previous.Visual.Mark : next.Visual != _still.Visual;
        if (stateChanged || next.Theme != _still.Theme)
        {
            // Preserve the weather's position across changing loop speeds.
            _phaseStart = _native && Current is { Scene: >= 0 } last && next.Theme == last.Theme
                ? now - last.Scene * next.LoopDuration / TrayFrame.SceneFrames : now;
            _extension = null;
        }
        else if (next.Visual.Mark == TrayMark.Timed && next.Level > previous.Level && Current is { } current)
        {
            // Ease only the artwork. AppKit can replace the countdown immediately.
            _extension = (current.Level, now);
        }
        if (updating)
        {
            _updatingSince ??= now;
        }
        else
        {
            var stable = next.Running || next.Visual.Mark is TrayMark.Idle or TrayMark.Paused;
            if (_native && stable && _confirmed.HasValue && _main.MotionEnabled && Current is { } visible)
            {
                Retarget(previous, next, visible, now);
            }
            else
            {
                _lid = _light = _mains = _mark = null;
            }
            _confirmed = _native && stable ? next : null;
            _updatingSince = null;
        }
        _still = next;
        Paint();
    }

    private void Retarget(TrayFrame previous, TrayFrame next, TrayFrame visible, double now)
    {
        var from = previous.Visual;
        var to = next.Visual;
        var fadeOpenScreen = to.Mark == TrayMark.Idle && !from.Lid && from.Display &&
            visible is { Blend: null, LidPose: -1 };
        var dimming = from.Display && !to.Display;
        var resting = to.Mark is TrayMark.Paused or TrayMark.Idle;

        // Both requests arrive together on start/resume. Light the outside of
        // the settled lid. On battery, dim the cover before opening it again.
        if (from.Lid != to.Lid)
        {
            var lit = visible.LightPose < 0 ? 1 : visible.LightPose / (double)TrayFrame.PoseSteps;
            var start = now + (resting && dimming ? .22 * lit : 0);
            _lid = PoseTransition.Start(visible.LidPose, to.Lid, start, .44);
        }
        // A second click may cancel the turn or re-enable the light mid-turn.
        var waitingForLid = _light is { } light && light.Since > now;
        if (from.Display != to.Display || waitingForLid && from.Lid != to.Lid)
        {
            var start = to.Lid && to.Display && _lid is { } turn ? Math.Max(now, turn.Since + turn.Duration) : now;
            // The flat, open display fades into Idle with the whole button.
            // Never fade a closing lid this way: it leaves two silhouettes.
            _light = fadeOpenScreen ? null
                : PoseTransition.Start(visible.LightPose, to.Display, start, .26);
        }
        if (previous.Mains != next.Mains)
        {
            _mains = fadeOpenScreen ? null : PoseTransition.Start(visible.MainsPose, next.Mains, now, .32);
        }
        if (from.Mark != to.Mark)
        {
            var step = visible.Blend is { } blend && blend.From == to.Mark
                ? TrayFrame.PoseSteps - blend.Step : 0;
            // For a third command before the midpoint, fade out the dominant
            // glyph instead of flashing a barely visible intermediate command.
            _fromMark = visible.Blend is { Step: < TrayFrame.PoseSteps / 2 } early && early.From != to.Mark
                ? early.From : visible.Visual.Mark;
            var duration = from.Mark == TrayMark.Paused || to.Mark == TrayMark.Paused ? .52 : .38;
            _mark = fadeOpenScreen ? null : PoseTransition.Start(step, true, now, duration);
        }
    }

    internal void SetHovered(bool inside)
    {
        if (_inside != inside && !_disposed)
        {
            _inside = inside;
            _lastTick = Elapsed;
            Paint();
        }
    }

    private void Tick(object? sender, EventArgs args) => Paint();

    private void Paint()
    {
        if (_disposed)
        {
            return;
        }

        var now = Elapsed;
        var motion = _main.MotionEnabled;
        var delta = (now - _lastTick) / .20;
        _lastTick = now;
        _hover = !motion ? 0 : Math.Clamp(_hover + (_inside ? delta : -delta), 0, 1);
        var basis = _still;
        var phase = now - _phaseStart;
        var pendingDelay = 0d;
        if (_updatingSince is { } start && _confirmed is { } active)
        {
            // Preserve the last image for quick confirmations while retaining feedback for a slow request.
            pendingDelay = .10 - (now - start);
            var deferPending = pendingDelay > 0;
            basis = basis with { Visual = deferPending ? active.Visual : active.Visual with { Mark = TrayMark.Pending },
                Level = active.Level, Mains = active.Mains };
            if (!deferPending)
            {
                phase = now - start;
            }
        }
        var frame = motion ? basis.Animate(phase, _hover) : basis;
        if (motion)
        {
            var step = ReadPose(ref _mark, now);
            frame = frame with
            {
                LidPose = ReadPose(ref _lid, now),
                LightPose = ReadPose(ref _light, now),
                MainsPose = ReadPose(ref _mains, now),
                Blend = step >= 0 && frame.Visual.Mark != TrayMark.Pending ? new TrayBlend(_fromMark, step) : null,
                Scene = _native && basis.Visual.Mark == TrayMark.Paused
                    ? Current?.Scene ?? 0 : frame.Scene,
            };
        }
        else
        {
            _lid = _light = _mains = _mark = null;
        }
        if (_extension is { } fill)
        {
            var left = 1 - (now - fill.Start) / .28;
            if (motion && left > 0 && fill.Level < frame.Level)
            {
                frame = frame with { Level = frame.Level - (int)Math.Round((frame.Level - fill.Level) * left * left) };
            }
            else
            {
                _extension = null;
            }
        }
        var waitingForPending = pendingDelay > 0;
        var transitioning = _hover != (_inside ? 1 : 0) || _lid.HasValue || _light.HasValue ||
            _mains.HasValue || _mark.HasValue || _extension.HasValue || waitingForPending;
        // The visible panel shares these frames. Keep full motion there, on hover,
        // and while providing feedback for a change to the session.
        IsSavingPower = motion && basis.Pulses && basis.Visual.Mark != TrayMark.Pending &&
            !transitioning && !_inside && FrameChanged is null && _power.IsOnBattery(now);
        if (waitingForPending || (motion && (basis.Pulses || transitioning)))
        {
            var interval = motion ? NextTick(basis, phase, transitioning, _lid.HasValue || _mark.HasValue, IsSavingPower)
                : TimeSpan.FromSeconds(Math.Max(.001, pendingDelay));
            if (IsSavingPower && frame is { Scene: < 0, Visual.Mark: TrayMark.Idle, Glow: 0 })
            {
                var loopPhase = phase % TrayFrame.Period;
                if (loopPhase >= TrayFrame.Breath / 2 && loopPhase < TrayFrame.Breath)
                {
                    // The descending glow has already rounded to zero. Skip the duplicate dark sample
                    // when the power reading will stay valid through the next loop boundary.
                    var quiet = QuietInterval(loopPhase);
                    if (_power.IsCachedThrough(now + quiet.TotalSeconds))
                    {
                        interval = quiet;
                    }
                }
            }
            if (_timer.Interval != interval)
            {
                _timer.Interval = interval;
            }
            if (!_timer.IsEnabled)
            {
                _timer.Start();
            }
        }
        else
        {
            _timer.Stop();
        }

        if (frame != Current)
        {
            Current = frame;
            _show(frame);
            FrameChanged?.Invoke(frame);
        }
    }

    private static int ReadPose(ref PoseTransition? pose, double now)
    {
        if (pose is { } transition && now - transition.Since < transition.Duration)
        {
            var fraction = Math.Clamp((now - transition.Since) / transition.Duration, 0, 1);
            return (int)Math.Round(transition.From + (transition.To - transition.From) * fraction);
        }
        pose = null;
        return -1;
    }

    internal static TimeSpan NextTick(TrayFrame basis, double seconds, bool transitioning, bool lidTurning, bool battery)
    {
        // Sample the hinge and session glyph closely during short state changes.
        if (lidTurning)
        {
            return TimeSpan.FromMilliseconds(16);
        }
        if (transitioning)
        {
            return TimeSpan.FromMilliseconds(basis.Scene >= 0 ? 22 : 25);
        }
        var pending = basis.Visual.Mark == TrayMark.Pending;
        var savePower = battery && !pending;
        if (basis.Scene >= 0)
        {
            // Stay on the animation clock after a delayed render. A missed pose is
            // skipped, never queued for catch-up. Wait at least half a frame.
            var interval = basis.LoopDuration / TrayFrame.SceneFrames * (savePower ? 2 : 1);
            var drift = seconds - Math.Round(seconds / interval) * interval;
            return TimeSpan.FromSeconds(interval - drift);
        }
        var phase = seconds % TrayFrame.Period;
        if (!pending && phase >= TrayFrame.Breath)
        {
            // Sleep through the quiet part of the loop. State changes and pointer events wake us directly.
            return QuietInterval(phase);
        }
        // Portable hosts re-encode or publish each frame.
        return TimeSpan.FromMilliseconds(savePower ? 750 : 500);
    }

    // Wake inside the first (still dark) frame. Rounding down to the loop boundary
    // can otherwise cause repeated sub-millisecond dispatches.
    private static TimeSpan QuietInterval(double phase) => TimeSpan.FromSeconds(TrayFrame.Period - phase + .05);

    public void Dispose()
    {
        _disposed = true;
        IsSavingPower = false;
        FrameChanged = null;
        _timer.Stop();
        _timer.Tick -= Tick;
        _main.MenuChanged -= Refresh;
        _main.CountdownChanged -= Refresh;
        _main.AppearanceChanged -= Refresh;
        if (_application is not null)
        {
            _application.ActualThemeVariantChanged -= ThemeChanged;
        }
    }

    private readonly record struct PoseTransition(int From, int To, double Since, double Duration)
    {
        internal static PoseTransition? Start(int pose, bool enabled, double now, double duration)
        {
            var to = enabled ? TrayFrame.PoseSteps : 0;
            var from = pose >= 0 ? pose : TrayFrame.PoseSteps - to;
            return from == to ? null : new(from, to, now, duration * Math.Abs(to - from) / TrayFrame.PoseSteps);
        }
    }
}
