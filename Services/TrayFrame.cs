namespace AmphetamineNet.Services;

internal readonly record struct TrayBlend(TrayMark From, int Step);

/// <summary>A bounded set of drawing inputs. Motion never changes the reported time or options.</summary>
internal readonly record struct TrayFrame(TrayVisual Visual, string Theme, int Level, bool Mains,
    int Glow = 0, int Hover = 0, int Scene = -1, bool Compact = false, int LidPose = -1, int LightPose = -1,
    int MainsPose = -1, TrayBlend? Blend = null)
{
    // Native scenes move in one direction, even beside a countdown. Only
    // portable icons (Scene = -1) use the back-and-forth glow animation.
    internal const int SceneFrames = 48;
    internal const double ScenePeriod = 4.0;
    internal const int PoseSteps = 24;
    internal const int Steps = 16;
    internal const int Peak = 12;
    internal const int Lift = 6;
    internal const double Period = 3.6;
    internal const double Breath = 2.4;

    internal bool Running => Visual.Mark is TrayMark.Timed or TrayMark.Unlimited or TrayMark.Process;
    internal bool Pulses => Running || Visual.Mark is TrayMark.Idle or TrayMark.Pending;
    internal double LoopDuration => Visual.Mark switch
    {
        TrayMark.Idle => 6,
        TrayMark.Pending => Period,
        _ => ScenePeriod,
    };

    internal static TrayFrame Create(TrayVisual visual, string theme, double? progress, bool mains)
    {
        var fraction = visual.Mark == TrayMark.Timed && progress is { } p && double.IsFinite(p)
            ? Math.Clamp(p, 0, 1) : 1;
        return new(visual, theme, (int)Math.Ceiling(fraction * Steps), mains);
    }

    internal TrayFrame Animate(double seconds, double hover)
    {
        var scene = Scene;
        if (scene >= 0 && Pulses)
        {
            var duration = LoopDuration;
            // Dispatcher timers can fire a fraction of a millisecond before a pose.
            // Sample the nearest pose so an early tick does not repeat the last frame.
            scene = (int)Math.Round(seconds % duration * SceneFrames / duration) % SceneFrames;
            seconds = scene * Period / SceneFrames;
        }
        var phase = Visual.Mark == TrayMark.Pending ? seconds / 1.2 : Math.Min(seconds % Period / Breath, 1);
        var wave = Pulses ? .5 - .5 * Math.Cos(phase * Math.Tau) : 0;
        var t = Math.Clamp(hover, 0, 1);
        return this with
        {
            Scene = scene,
            Glow = (int)Math.Round(wave * Peak),
            Hover = (int)Math.Round(t * t * (3 - 2 * t) * Lift),
        };
    }
}
