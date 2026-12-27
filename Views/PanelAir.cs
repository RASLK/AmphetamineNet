using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Rendering.SceneGraph;

namespace AmphetamineNet.Views;

/// <summary>Ambient accents occupy two small strips beside the controls. The session panel owns the clock.</summary>
internal sealed class PanelAir : Panel
{
    private const double SampleInterval = .075;
    private readonly MarginAccent _left = new(false);
    private readonly MarginAccent _right = new(true);
    private string? _theme;
    private double _seconds;

    public PanelAir()
    {
        Children.Add(_left);
        Children.Add(_right);
    }

    internal void SetTheme(string theme)
    {
        if (_theme != theme)
        {
            _theme = theme;
            UpdateAccents();
        }
    }

    internal void Animate(double seconds)
    {
        // Sample only the small accents during a faster header or hover transition.
        if (seconds == _seconds || seconds > _seconds && seconds - _seconds < SampleInterval)
        {
            return;
        }
        _seconds = seconds;
        UpdateAccents();
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        // Keep the decorative movement between the full-size illustration and footer.
        const double header = 152;
        const double footer = 45;
        var width = Math.Min(PanelSurround.EdgeWidth, finalSize.Width / 2);
        var available = Math.Max(0, finalSize.Height - header - footer);
        var band = Math.Min(136, available * .56);
        _left.Arrange(new Rect(0, header + .14 * (available - band), width, band));
        _right.Arrange(new Rect(finalSize.Width - width, header + .76 * (available - band), width, band));
        return finalSize;
    }

    private void UpdateAccents()
    {
        var phase = _seconds % Landscape.AmbientPeriod / Landscape.AmbientPeriod;
        _left.SetFrame(_theme, phase);
        _right.SetFrame(_theme, phase);
    }

    private sealed class MarginAccent(bool right) : Control
    {
        private string? _theme;
        private double _phase;

        internal void SetFrame(string? theme, double phase)
        {
            if (_theme == theme && _phase == phase)
            {
                return;
            }
            _theme = theme;
            _phase = phase;
            InvalidateVisual();
        }

        public override void Render(DrawingContext context)
        {
            if (_theme is { } theme && Bounds.Width > 0 && Bounds.Height > 0)
            {
                context.Custom(new AccentFrame(theme, _phase, Bounds.Size, right));
            }
        }
    }

    // Each compositor operation is confined to its strip. Static paper and trim are separate visuals.
    private sealed class AccentFrame(string theme, double cycle, Size size, bool right) : ICustomDrawOperation
    {
        private const int ShadeCount = 16;
        private static readonly ImmutablePen Stalk = Stroke(0x887D8157);
        private static readonly ImmutablePen Star = Stroke(0x9CCFCAFF);
        private static readonly ImmutablePen Glass = Stroke(0xD4FFFFFF);
        private static readonly ImmutablePen Glint = Stroke(0x785F94C1);
        private static readonly ImmutablePen Heat = Stroke(0x8ABF7465);
        private static readonly ImmutablePen Water = Stroke(0xA29BDFDF);
        private static readonly ImmutablePen Sand = Stroke(0x86B98562);
        private static readonly ImmutablePen Orbit = Stroke(0x60C7A4F5);
        private static readonly ImmutablePen Pond = Stroke(0x935B9E91);
        private static readonly ImmutablePen Groove = Stroke(0xA5F69F9B);
        private static readonly ImmutablePen Mist = Stroke(0x8591B6DC);
        private static readonly ImmutablePen Ink = Stroke(0x89565F54);
        private static readonly ImmutableSolidColorBrush Flake = new(0xA9DCEAFE);
        private static readonly ImmutableSolidColorBrush Firefly = new(0xB8D7E892);
        private static readonly ImmutableSolidColorBrush Halo = new(0x20BCD688);
        private static readonly ImmutableSolidColorBrush Ribbon = new(0x426DDFB9);
        private static readonly ImmutableSolidColorBrush RibbonLight = new(0x8793E3CC);
        private static readonly ImmutableSolidColorBrush Petal = new(0xA7CB708F);
        private static readonly ImmutableSolidColorBrush Grain = new(0x93967551);
        private static readonly ImmutableSolidColorBrush Satellite = new(0xC0E9B5FF);
        private static readonly ImmutableSolidColorBrush Signal = new(0xADE3A46F);
        private static readonly ImmutableSolidColorBrush[] WindowLights = new ImmutableSolidColorBrush[ShadeCount + 1];
        private static readonly ImmutablePen[] Rain = new ImmutablePen[ShadeCount + 1];

        static AccentFrame()
        {
            // Cache the small opacity ramps. Motion only changes geometry and selects existing paint.
            for (var i = 0; i < Rain.Length; i++)
            {
                Rain[i] = Stroke((uint)(i * 8) << 24 | 0x98C4E4);
                WindowLights[i] = new ImmutableSolidColorBrush((uint)(24 + i * 9) << 24 | 0xFFCE8D);
            }
        }

        public Rect Bounds => new(size);
        public bool HitTest(Point point) => false;
        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
        public void Dispose() { }

        public void Render(ImmediateDrawingContext c)
        {
            using var clip = c.PushClip(Bounds);
            var count = theme is "newyear" or "rain" or "sakura" ? 4 : 3;
            var direction = right ? -1 : 1;
            for (var i = 0; i < count; i++)
            {
                var x = Across(i % 2 == 0 ? .43 : .65);
                var y = size.Height * (.21 + i * (.58 / (count - 1)));
                switch (theme)
                {
                    case "dark":
                        var star = Light(Angle(i, 2));
                        Line(c, Star, x, y, .65 + 1.65 * star, 0);
                        Line(c, Star, x, y, 0, .85 + 2.6 * star);
                        break;
                    case "sunset":
                        var heat = Math.Sin(Angle(i, 2));
                        Line(c, Heat, x, y + 2 * heat, 2.5 + 1.3 * heat, -.32);
                        Line(c, Heat, x - direction, y + 3 - 1.6 * heat, 1.1 + .6 * heat, 0);
                        break;
                    case "forest":
                        var flight = Angle(i, 2 + i % 2);
                        var glow = Light(Angle(i, 3));
                        var firefly = new Point(x + 1.55 * Math.Cos(flight), y + 3.9 * Math.Sin(flight));
                        c.DrawEllipse(Halo, null, firefly, 1.1 + 1.75 * glow, 1.1 + 1.75 * glow);
                        c.DrawEllipse(Firefly, null, firefly, .5 + .72 * glow, .5 + .72 * glow);
                        break;
                    case "newyear":
                        var (snowY, snowFade) = Drift(i, 2 + i % 2);
                        var snowX = x + 1.65 * Math.Sin(Angle(i, 3));
                        var snowRadius = snowFade * (.68 + i % 3 * .32);
                        c.DrawEllipse(Flake, null, new Point(snowX, snowY), snowRadius, snowRadius);
                        break;
                    case "glass":
                        var (bubbleY, bubbleFade) = Drift(i, -1 - i % 2);
                        if (bubbleFade > 0)
                        {
                            using var bubble = c.PushPreTransform(Matrix.CreateScale(bubbleFade, bubbleFade)
                                * Matrix.CreateTranslation(x + .65 * Math.Sin(Angle(i, 2)), bubbleY));
                            c.DrawEllipse(null, Glint, default, 1.3, 2.15);
                            Line(c, Glass, -.55 * direction, -1, .45, -.31);
                        }
                        break;
                    case "aurora":
                        var curtain = Math.Sin(Angle(i, 1));
                        var ribbon = new Point(x + 1.65 * curtain, y + 3.1 * curtain);
                        c.DrawEllipse(Ribbon, null, ribbon, 1.5 + .45 * curtain, 4.7 + 1.8 * curtain);
                        c.DrawEllipse(RibbonLight, null, new Point(ribbon.X - .5 * direction, ribbon.Y + 1),
                            .55, 3.4 + 1.9 * curtain);
                        break;
                    case "ocean":
                        var crest = Math.Sin(Angle(i, 2));
                        var wave = x + 1.4 * crest;
                        var tip = y - 1.5 * crest;
                        c.DrawLine(Water, new Point(wave - 2.7 * direction, y + 1), new Point(wave, tip));
                        c.DrawLine(Water, new Point(wave, tip), new Point(wave + 2.8 * direction, y + .55));
                        Line(c, Water, wave + .35 * direction, y + 2.5, 1.35 - .52 * crest, 0);
                        break;
                    case "sakura":
                        var (petalY, petalFade) = Drift(i, 1 + i % 2);
                        var tumble = Angle(i, 2 + i % 2);
                        var petalX = x + 2.05 * Math.Sin(tumble);
                        using (c.PushPreTransform(Matrix.CreateRotation(tumble)
                            * Matrix.CreateTranslation(petalX, petalY)))
                        {
                            c.DrawEllipse(Petal, null, default, petalFade * 2.0,
                                petalFade * (.65 + .45 * Math.Abs(Math.Cos(tumble))));
                        }
                        break;
                    case "dunes":
                        var wind = Math.Sin(Angle(i, 2));
                        Line(c, Sand, x + direction * wind, y, 2.05 + wind, -.48 * direction);
                        Line(c, Sand, x + direction * (1.2 + 1.65 * wind), y + 2.55, .91 + .56 * wind, 0);
                        break;
                    case "cosmos":
                        var spin = Angle(i, 1 + i % 2);
                        c.DrawEllipse(null, Orbit, new Point(x, y), 2.6, 3.8);
                        c.DrawEllipse(Satellite, null,
                            new Point(x + 2.6 * Math.Cos(spin), y + 3.8 * Math.Sin(spin)), .88, .88);
                        break;
                    case "city":
                        var light = Shade(Light(Angle(i, 1 + i % 2)));
                        var neighbor = Shade(Light(Angle(i, 1) + 1.2));
                        c.FillRectangle(WindowLights[light], new Rect(Across(.27) - 1.15, y, 2.3, 1.8));
                        c.FillRectangle(WindowLights[neighbor], new Rect(Across(.57) - .95, y + 2.7, 1.9, 1.45));
                        break;
                    case "rain":
                        var (rainY, rainFade) = Drift(i, 4 + i % 2);
                        Line(c, Rain[Shade(rainFade)], x - 1.1 * direction, rainY,
                            rainFade * .72, rainFade * -(2.7 + i % 2));
                        break;
                    case "koi":
                        var ring = Light(Angle(i, 2));
                        var pond = new Point(x, y);
                        c.DrawEllipse(null, Pond, pond, 1.6 + 2.35 * ring, .55 + 1.05 * ring);
                        c.DrawEllipse(null, Pond, pond, .66 + 1.45 * ring, .3 + .46 * ring);
                        break;
                    case "vinyl":
                        var reflection = Math.Sin(Angle(i, 2));
                        var groove = x + .85 * direction * reflection;
                        var offset = 2.8 * reflection;
                        Line(c, Groove, groove - direction, y + offset, 1.4, 2.25 * direction);
                        Line(c, Groove, groove + direction * 1.05, y + offset - 1.6,
                            1.25 + .45 * reflection, 2.15 * direction);
                        break;
                    case "rail":
                        var (signalY, signalFade) = Drift(i, 2);
                        var signalWidth = (2.9 + .5 * (i % 2)) * signalFade;
                        c.FillRectangle(Signal,
                            new Rect(x - signalWidth / 2, signalY, signalWidth, 1.28 * signalFade));
                        c.FillRectangle(Signal,
                            new Rect(x - signalWidth / 3, signalY + 2.45, signalWidth * .66, .72 * signalFade));
                        break;
                    case "balloon":
                        var breeze = Math.Sin(Angle(i, 1 + i % 2));
                        var cloud = x + 2.2 * breeze;
                        Line(c, Mist, cloud, y - .65 * breeze, 2.3 + .8 * breeze, 0);
                        Line(c, Mist, cloud - direction * .65, y + 1.75, 1.6 + .5 * breeze, 0);
                        break;
                    case "ink":
                        var lean = direction * (1.35 + 1.2 * Math.Sin(Angle(i, 2)));
                        c.DrawLine(Ink, new Point(x, y + 3.2), new Point(x + lean, y - 2.9));
                        c.DrawLine(Ink, new Point(x + lean * .35, y + .8), new Point(x - direction * 1.8, y - .65));
                        c.DrawLine(Ink, new Point(x + lean * .65, y - .9), new Point(x + lean + direction * 1.2, y - 3.6));
                        break;
                    default:
                        var sway = direction * 1.5 * Math.Sin(Angle(i, 2));
                        c.DrawLine(Stalk, new Point(x, y + 3.8), new Point(x + sway, y - 2));
                        c.DrawEllipse(Grain, null, new Point(x + sway - .65, y - 2), 1.15, .66);
                        c.DrawEllipse(Grain, null, new Point(x + sway + .5, y - 3.45), .87, .71);
                        break;
                }
            }
        }

        private double Across(double fraction) => size.Width * (right ? 1 - fraction : fraction);

        private double Angle(int i, int passes) => Math.Tau * (cycle * passes + i * .381 + (right ? .14 : 0));

        private (double Y, double Fade) Drift(int i, int passes)
        {
            var position = i * .382 + (right ? .17 : .08) + cycle * passes;
            position -= Math.Floor(position);
            // The travel reaches zero size (and rain reaches zero alpha) before it wraps.
            var fade = Math.Clamp(Math.Min(position, 1 - position) / .16, 0, 1);
            return (size.Height * (.06 + .88 * position), fade * fade * (3 - 2 * fade));
        }

        private static double Light(double angle) => .5 + .5 * Math.Sin(angle);

        private static int Shade(double light) => (int)Math.Round(light * ShadeCount);

        private static ImmutablePen Stroke(uint color) => new(color, .86, lineCap: PenLineCap.Round);

        private static void Line(ImmediateDrawingContext context, ImmutablePen pen, double x, double y, double dx, double dy) =>
            context.DrawLine(pen, new Point(x - dx, y - dy), new Point(x + dx, y + dy));
    }
}
