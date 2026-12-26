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
        private static readonly ImmutablePen Cloud = Stroke(0x779B9DDA);
        private static readonly ImmutablePen Star = Stroke(0xA8CFCAFF);
        private static readonly ImmutablePen Glass = Stroke(0xBAFFFFFF);
        private static readonly ImmutablePen Heat = Stroke(0x8ABF7465);
        private static readonly ImmutablePen Water = Stroke(0x929BDFDF);
        private static readonly ImmutablePen Sand = Stroke(0x82B98562);
        private static readonly ImmutablePen Constellation = Stroke(0xA9E9B5FF);
        private static readonly ImmutablePen Rain = Stroke(0x8798C4E4);
        private static readonly ImmutablePen Koi = Stroke(0x885B9E91);
        private static readonly ImmutablePen Groove = Stroke(0xA5F69F9B);
        private static readonly ImmutablePen Rail = Stroke(0xA2E3A46F);
        private static readonly ImmutablePen Mist = Stroke(0x7991B6DC);
        private static readonly ImmutablePen Ink = Stroke(0x81565F54);
        private static readonly ImmutableSolidColorBrush Flake = new(0xA9DCEAFE);
        private static readonly ImmutableSolidColorBrush Firefly = new(0xB8D7E892);
        private static readonly ImmutableSolidColorBrush Halo = new(0x23BCD688);
        private static readonly ImmutableSolidColorBrush Aurora = new(0x826DDFB9);
        private static readonly ImmutableSolidColorBrush Petal = new(0x9CCB708F);
        private static readonly ImmutableSolidColorBrush Window = new(0xABCFA479);

        public Rect Bounds => new(size);
        public bool HitTest(Point point) => false;
        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
        public void Dispose() { }

        public void Render(ImmediateDrawingContext c)
        {
            using var clip = c.PushClip(Bounds);
            var count = theme is "newyear" or "rain" or "sakura" ? 5 : 3;
            for (var i = 0; i < count; i++)
            {
                var phase = Math.Tau * cycle * (i % 3 + 2) + i * 2.4 + (right ? .8 : 0);
                var light = .5 + .5 * Math.Sin(phase);
                var x = size.Width * .49 + Math.Cos(phase) * 1.65;
                var y = size.Height * (.19 + i * (.62 / (count - 1))) + Math.Sin(phase) * 4;
                var direction = right ? -1 : 1;
                switch (theme)
                {
                    case "newyear":
                        var (snowY, snowSize) = Drift(i, 2 + i % 2, right ? .11 : 0);
                        var snowRadius = snowSize * (.64 + i % 3 * .28);
                        c.DrawEllipse(Flake, null, new Point(x, snowY), snowRadius, snowRadius);
                        break;
                    case "forest":
                        c.DrawEllipse(Halo, null, new Point(x, y), 1.2 + 2.3 * light, 1.2 + 2.3 * light);
                        c.DrawEllipse(Firefly, null, new Point(x, y), .55 + .64 * light, .55 + .64 * light);
                        break;
                    case "dark":
                        Line(c, Star, x, y, .5 + 2.1 * light, 0);
                        Line(c, Star, x, y, 0, .6 + 2.9 * light);
                        break;
                    case "glass":
                        c.DrawEllipse(null, Glass, new Point(x, y), 1.5 + .72 * light, 2.25 + .8 * light);
                        Line(c, Glass, x - direction * .65, y - 1, .52, .48);
                        break;
                    case "sunset":
                        Line(c, Heat, x, y, 2.9 + 1.3 * light, 0);
                        Line(c, Heat, x - direction, y + 2.4, 1.1 + .85 * light, 0);
                        break;
                    case "aurora":
                        c.DrawEllipse(Aurora, null, new Point(x, y), .6 + .23 * light, 3.4 + 2.7 * light);
                        break;
                    case "ocean":
                        c.DrawEllipse(null, Water, new Point(x, y), 1.5 + 2.2 * light, .6 + .54 * light);
                        break;
                    case "sakura":
                        var (petalY, petalSize) = Drift(i, 1 + i % 2, right ? .18 : 0);
                        using (c.PushPreTransform(Matrix.CreateRotation(phase) * Matrix.CreateTranslation(x, petalY)))
                        {
                            c.DrawEllipse(Petal, null, default, petalSize * 2.25, petalSize * 1.0);
                        }
                        break;
                    case "dunes":
                        Line(c, Sand, x, y, 1.1 + 2.8 * light, -.32 * direction);
                        Line(c, Sand, x + direction * 2.5, y + 2, .4 + light, 0);
                        break;
                    case "cosmos":
                        c.DrawEllipse(null, Constellation, new Point(x, y), 1.15 + .85 * light, 1.15 + .85 * light);
                        Line(c, Constellation, x, y, 2.45 + .62 * light, -.85 * direction);
                        break;
                    case "city":
                        var level = Math.Round(size.Height * (.25 + i * .24) / 5) * 5;
                        c.FillRectangle(Window, new Rect((i % 2 + 1) * size.Width / 3 - 1.2, level,
                            2.3, .7 + 1.3 * light));
                        break;
                    case "rain":
                        var (rainY, rainSize) = Drift(i, 6 + i % 2, right ? .26 : 0);
                        if (rainSize > .03)
                        {
                            Line(c, Rain, x, rainY, rainSize * .55, rainSize * -3.1);
                        }
                        break;
                    case "koi":
                        c.DrawEllipse(null, Koi, new Point(x, y), 1.3 + 2.4 * light, .5 + 1.05 * light);
                        c.DrawEllipse(null, Koi, new Point(x, y), .9 + .85 * light, .36 + .42 * light);
                        break;
                    case "vinyl":
                        Line(c, Groove, x, y, 1.0 + 1.6 * light, direction * 1.9);
                        Line(c, Groove, x + direction * 2.3, y - 1.2, 1.0 + 1.5 * light, direction * 1.9);
                        break;
                    case "rail":
                        Line(c, Rail, size.Width * .5, y, 2.55 + .58 * light, 0);
                        break;
                    case "balloon":
                        Line(c, Mist, x, y, 2.8 + .5 * light, 0);
                        Line(c, Mist, x + direction * .5, y + 1.8, 1.7 + .7 * light, 0);
                        break;
                    case "ink":
                        Line(c, Ink, x, y, direction * (1.3 + light), -2.2);
                        Line(c, Ink, x - direction, y + 2.6, direction * (1 + light), -.9);
                        break;
                    default:
                        Line(c, Cloud, x, y, 2.4 + .95 * light, 0);
                        Line(c, Cloud, x - direction * .8, y + 2, 1.15 + light, 0);
                        break;
                }
            }
        }

        private (double Y, double Size) Drift(int i, int passes, double offset)
        {
            var position = (i * .618 + cycle * passes + offset) % 1;
            // Fade each edge of the travel before re-entry, so wrapping has no visible jump.
            var fade = Math.Clamp(Math.Min(position, 1 - position) / .16, 0, 1);
            return (size.Height * (.06 + .88 * position), fade * fade * (3 - 2 * fade));
        }

        private static ImmutablePen Stroke(uint color) => new(color, .86, lineCap: PenLineCap.Round);

        private static void Line(ImmediateDrawingContext context, ImmutablePen pen, double x, double y, double dx, double dy) =>
            context.DrawLine(pen, new Point(x - dx, y - dy), new Point(x + dx, y + dy));
    }
}
