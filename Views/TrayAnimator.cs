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
        return TrayFrame.Create(main.TrayVisual, theme, main.SessionProgress, main.IsSessionActive && main.OnlyOnMains);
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
        var updating = _confirmed.HasValue && _main.Session.Phase == SessionPhase.Updating && !_main.Session.Cancelling;
        var stateChanged = _native ? !updating && next.Visual.Mark != previous.Visual.Mark : next.Visual != _still.Visual;
        if (stateChanged || next.Theme != _still.Theme)
        {
            _phaseStart = now;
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
            if (_native && next.Running && _confirmed.HasValue && !stateChanged && _main.MotionEnabled)
            {
                if (previous.Visual.Lid != next.Visual.Lid)
                {
                    _lid = PoseTransition.Start(Current?.LidPose ?? -1, next.Visual.Lid, now, .44);
                }
                if (previous.Visual.Display != next.Visual.Display)
                {
                    _light = PoseTransition.Start(Current?.LightPose ?? -1, next.Visual.Display, now, .26);
                }
            }
            else
            {
                _lid = _light = null;
            }
            _confirmed = _native && next.Running ? next : null;
            _updatingSince = null;
        }
        _still = next;
        Paint();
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
            // Preserve the active image for quick confirmations while retaining feedback for a slow request.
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
            frame = frame with { LidPose = ReadPose(ref _lid, now), LightPose = ReadPose(ref _light, now) };
        }
        else
        {
            _lid = _light = null;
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
            _extension.HasValue || waitingForPending;
        // The visible panel shares these frames. Keep full motion there, on hover,
        // and while providing feedback for a change to the session.
        IsSavingPower = motion && basis.Pulses && basis.Visual.Mark != TrayMark.Pending &&
            !transitioning && !_inside && FrameChanged is null && _power.IsOnBattery(now);
        if (waitingForPending || (motion && (basis.Pulses || transitioning)))
        {
            var interval = motion ? NextTick(basis, phase, transitioning, _lid.HasValue, IsSavingPower)
                : TimeSpan.FromSeconds(Math.Max(.001, pendingDelay));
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
        // Only a turning lid needs the extra samples around the edge-on pose.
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
            return TimeSpan.FromSeconds(basis.LoopDuration / TrayFrame.SceneFrames * (savePower ? 2 : 1));
        }
        var phase = seconds % TrayFrame.Period;
        if (!pending && phase >= TrayFrame.Breath)
        {
            // Sleep through the quiet part of the loop. State changes and pointer events wake us directly.
            // Wake inside the first (still dark) frame. Rounding down to the loop boundary
            // can otherwise cause repeated sub-millisecond dispatches.
            return TimeSpan.FromSeconds(TrayFrame.Period - phase + .05);
        }
        // Portable hosts re-encode or publish each frame.
        return TimeSpan.FromMilliseconds(savePower ? 750 : 500);
    }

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
