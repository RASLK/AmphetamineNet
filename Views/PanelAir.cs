using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Rendering.SceneGraph;

namespace AmphetamineNet.Views;

/// <summary>Small ambient details in the margins. The session panel owns the only clock.</summary>
internal sealed class PanelAir : Control
{
    private static readonly IImmutableBrush Snow = new ImmutableSolidColorBrush(0xB5E1EEFF);
    private static readonly IImmutableBrush Star = new ImmutableSolidColorBrush(0xBDCDC6FF);
    private static readonly IImmutableBrush Firefly = new ImmutableSolidColorBrush(0xC0E5F5A5);
    private static readonly IImmutableBrush Glow = new ImmutableSolidColorBrush(0x2CCEFA99);
    private static readonly IImmutableBrush Petal = new ImmutableSolidColorBrush(0x85D36A73);
    private static readonly IImmutableBrush Daylight = new ImmutableSolidColorBrush(0x836E78BA);
    private static readonly ImmutablePen Bubble = new ImmutablePen(0xD6FFFFFF, 1.15);
    private static readonly IImmutableBrush AuroraGlow = new ImmutableSolidColorBrush(0x2989DDCA);
    private static readonly IImmutableBrush AuroraStar = new ImmutableSolidColorBrush(0xAF99EFD8);
    private static readonly ImmutablePen OceanRipples = new ImmutablePen(0x9186CFCE, .85, lineCap: PenLineCap.Round);
    private static readonly IImmutableBrush OceanFoam = new ImmutableSolidColorBrush(0xCFF1FFF9);
    private static readonly IImmutableBrush SakuraPetal = new ImmutableSolidColorBrush(0x9DE393AA);
    private static readonly IImmutableBrush Sand = new ImmutableSolidColorBrush(0x97C88858);
    private static readonly IImmutableBrush CosmosStar = new ImmutableSolidColorBrush(0xBEE4B5FF);
    private static readonly IImmutableBrush WindowGlow = new ImmutableSolidColorBrush(0xADF0B775);
    private static readonly IImmutableBrush WindowDim = new ImmutableSolidColorBrush(0x8E6B849C);
    private static readonly ImmutablePen Rain = new(0x9E9CCFED, 1.1, lineCap: PenLineCap.Round);
    private static readonly ImmutablePen Pond = new(0x7854A598, .85);
    private static readonly IImmutableBrush Koi = new ImmutableSolidColorBrush(0xA8CF6B54);
    private static readonly IImmutableBrush Beat = new ImmutableSolidColorBrush(0xBFFF9991);
    private static readonly ImmutablePen Sleeper = new(0x789F9579, 1.25);
    private static readonly IImmutableBrush Cloud = new ImmutableSolidColorBrush(0x9BA4CBF3);
    private static readonly ImmutablePen Leaf = new(0x87656857, 1.2, lineCap: PenLineCap.Round);
    private static readonly IImmutableBrush Ink = new ImmutableSolidColorBrush(0x94565F54);
    private string? _theme;
    private double _seconds;

    internal void SetTheme(string theme)
    {
        if (_theme != theme)
        {
            _theme = theme;
            InvalidateVisual();
        }
    }

    internal void Animate(double seconds)
    {
        // Keep rain and falling petals continuous. More slowly changing accents can skip a sky frame.
        var interval = _theme is "rain" or "sakura" or "newyear" ? .032 : .075;
        if (seconds == _seconds || seconds > 0 && seconds - _seconds < interval)
        {
            return;
        }
        _seconds = seconds;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context) => context.Custom(new Particles(_theme, _seconds, Bounds.Size));

    // The compositor receives a single immutable snapshot instead of a drawing command per particle.
    private sealed class Particles(string? theme, double time, Size size) : ICustomDrawOperation
    {
        public Rect Bounds => new(size);
        public bool HitTest(Point point) => false;
        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
        public void Dispose() { }

        public void Render(ImmediateDrawingContext c)
        {
            var count = theme == "newyear" ? 36 : 14;
            for (var i = 0; i < count; i++)
            {
                var phase = i * 7.57 + time * (.75 + i % 4 * .14);
                var light = .5 + .5 * Math.Sin(phase);
                var x = 4 + i * 17 % 10 + Math.Sin(phase) * 2.6;
                if (i % 2 != 0)
                {
                    x = size.Width - x;
                }
                var fraction = (i * .618 + time * (.033 + i % 4 * .01)) % 1;
                var y = fraction * (size.Height + 20) - 10;
                var point = new Point(x, size.Height * ((i * .618) % 1) + Math.Cos(phase) * 6);
                switch (theme)
                {
                    case "newyear":
                        var r = .69 + .26 * (i % 4);
                        c.DrawEllipse(Snow, null, new Point(x, y), r, r);
                        break;
                    case "forest":
                        c.DrawEllipse(Glow, null, point, 2 + light * 3, 2 + light * 3);
                        c.DrawEllipse(Firefly, null, point, .6 + light, .6 + light);
                        break;
                    case "dark":
                        var d = .55 + light;
                        c.DrawEllipse(Star, null, point, d, d);
                        if (i % 3 == 0)
                        {
                            c.DrawEllipse(Star, null, point, .5, d * 2.8);
                            c.DrawEllipse(Star, null, point, d * 2, .5);
                        }
                        break;
                    case "glass":
                        var radius = 1.4 + (i % 3) * 2.7;
                        var cy = size.Height - y;
                        c.DrawEllipse(null, Bubble, new Point(x, cy), radius, radius);
                        c.DrawEllipse(Brushes.White, null, new Point(x - radius * .39, cy - radius * .48), .8, .8);
                        break;
                    case "sunset":
                        c.DrawEllipse(Petal, null, new Point(x, y), 1.7 + light, .65 + light * .5);
                        break;
                    case "aurora":
                        c.DrawEllipse(AuroraGlow, null, point, 2.3 + light * 2.3, .9 + light);
                        c.DrawEllipse(AuroraStar, null, point, .7 + light, .5 + light * .38);
                        break;
                    case "ocean":
                        var lower = size.Height - y;
                        c.DrawEllipse(null, OceanRipples, new Point(x, lower), 1.6 + 1.9 * light, .6 + .5 * light);
                        c.DrawEllipse(OceanFoam, null, new Point(x - .5, lower - 1), .78, .68);
                        break;
                    case "sakura":
                        var inclination = i * 2.39 + time * .6;
                        using (c.PushPreTransform(Matrix.CreateRotation(inclination) * Matrix.CreateTranslation(x, y)))
                        {
                            c.DrawEllipse(SakuraPetal, null, default, 2.1 + .6 * light, 1 + .4 * light);
                        }
                        break;
                    case "dunes":
                        c.DrawEllipse(Sand, null, point, 1.1 + 2.1 * light, .38 + .29 * light);
                        break;
                    case "cosmos":
                        var sparkle = .5 + 1.25 * light;
                        c.DrawEllipse(CosmosStar, null, point, sparkle, sparkle);
                        if (i % 4 == 0)
                        {
                            c.DrawEllipse(CosmosStar, null, point, .42, sparkle * 2.4);
                            c.DrawEllipse(CosmosStar, null, point, sparkle * 1.7, .42);
                        }
                        break;
                    case "city":
                        var storey = Math.Round(size.Height * (i * .618 % 1) / 5) * 5;
                        var column = i % 2 == 0 ? 5 + i % 3 * 3 : size.Width - 6 - i % 3 * 3;
                        var lamp = light > .34 ? WindowGlow : WindowDim;
                        c.FillRectangle(lamp, new Rect(column, storey, 2.2, .5 + light * 1.45));
                        break;
                    case "rain":
                        var drop = (i * .618 + time * (.21 + i % 5 * .023)) % 1;
                        var edge = i % 2 == 0 ? 1 : -1;
                        var spot = new Point(x, drop * (size.Height + 32) - 16);
                        c.DrawLine(Rain, spot, new Point(x + edge * 1.1, spot.Y + 4 + light * 7));
                        break;
                    case "koi":
                        var ripples = (time * .38 + i * .23) % 1;
                        var swell = Math.Sin(ripples * Math.PI);
                        if (swell > .05)
                        {
                            c.DrawEllipse(null, Pond, point, 4.2 * swell, 1.4 * swell);
                            c.DrawEllipse(Koi, null, point, 1.65 * swell, .7 * swell);
                        }
                        break;
                    case "vinyl":
                        var peak = .5 + .5 * Math.Sin(time * 4.6 + i * .9);
                        var meter = 1.1 + (2 + 5.2 * light) * peak;
                        var lane = i % 2 == 0 ? 5 : size.Width - 5 - meter;
                        c.FillRectangle(Beat, new Rect(lane, size.Height * (.48 + i / 2 * .013), meter, 1.7), .85f);
                        break;
                    case "rail":
                        var azimuth = (i * .618 + time * .073) % 1;
                        c.DrawLine(Sleeper, new Point(i % 2 == 0 ? 2 : size.Width - 13, azimuth * size.Height),
                            new Point(i % 2 == 0 ? 13 : size.Width - 2, azimuth * size.Height));
                        break;
                    case "balloon":
                        var height = size.Height - y;
                        c.DrawEllipse(Cloud, null, new Point(x, height), 3.4, 1.15);
                        c.DrawEllipse(Cloud, null, new Point(x + 1, height - 1), 1.85, 1.65);
                        break;
                    case "ink":
                        var breeze = Math.Sin(phase * 2);
                        var quill = new Point(x, y);
                        c.DrawLine(Leaf, quill, new Point(x + breeze * 4, y - 3.6));
                        c.DrawEllipse(Ink, null, quill, .72 + .4 * light, 1.05);
                        break;
                    default:
                        c.DrawEllipse(Daylight, null, point, .65 + light, .65 + light);
                        break;
                }
            }
        }
    }
}
