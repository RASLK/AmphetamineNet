using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.Imaging;
using Avalonia.Rendering.SceneGraph;

namespace AmphetamineNet.Views;

/// <summary>Paints the winter landscape in the session panel's header.</summary>
internal sealed class WinterScene : Panel
{
    private const double SceneWidth = 210;
    private const double SceneHeight = 148;
    private const double MoonOrbit = 14;
    private const double SnowEdge = 74;
    private const double FlightPeriod = 9;

    private static readonly Point Moon = new(175, 31);
    private static readonly Point TreeStar = new(129, 36);
    private static readonly IPen OrbitTrack = Stroke(0x43C5DBF7, 0.85);
    private static readonly IPen OrbitLight = Stroke(0xF5C2E0FF, 1.15);
    private static readonly IImmutableBrush[] FarSnow = MakeTints(217, 232, 252, 0, 142);
    private static readonly IImmutableBrush[] NearSnow = MakeTints(228, 239, 255, 0, 186);
    private static readonly IImmutableBrush[] IceLights = MakeTints(183, 217, 255);
    private static readonly IImmutableBrush[] SilverLights = MakeTints(239, 246, 255);
    private static readonly IImmutableBrush[] LightHalos = MakeTints(154, 198, 255, 10, 56);
    private static readonly IImmutableBrush[] ChimneyHaze = MakeTints(199, 219, 248, 0, 49);

    private static readonly Point[] GarlandLights =
    [
        new(123, 59), new(130, 62), new(137, 62),
        new(118, 75), new(125, 79), new(134, 81), new(143, 79),
        new(112, 90), new(121, 94), new(131, 98), new(141, 98), new(150, 94),
        new(103, 107), new(113, 111), new(124, 115), new(136, 117), new(147, 115), new(157, 111),
    ];

    private static readonly Point[] ExtraLights =
    [
        new(128, 69), new(139, 73), new(122, 86), new(139, 90), new(112, 101),
        new(133, 106), new(146, 106), new(120, 121), new(147, 122),
    ];

    private static readonly Flake[] FarFlakes = MakeSnowfall(42, near: false);
    private static readonly Flake[] NearFlakes = MakeSnowfall(28, near: true);
    private static readonly DrawingGroup Sky = PaintSky();
    private static readonly DrawingGroup Sleigh = PaintSleigh();
    private static readonly DrawingGroup Horizon = PaintHorizon();
    private static readonly DrawingGroup Village = PaintVillage();
    private static readonly DrawingGroup Ornaments = PaintOrnaments();
    private static readonly DrawingGroup AwakeGlow = PaintAwakeGlow();
    private static readonly DrawingGroup Snowbank = PaintSnowbank();
    private static readonly DrawingGroup RoofSnow = PaintRoofSnow();
    private static readonly IBrush BoughSnow = Ink(0xE0E2EFFF);
    private static readonly (double Anchor, StreamGeometry Shape)[] BranchSnow =
    [
        (58, StreamGeometry.Parse("M120,59 Q124,55 128,55 Q131,59 137,59 L140,62 Q134,65 130,61 Q125,61 120,61 Z")),
        (75, StreamGeometry.Parse("M113,75 Q118,68 123,70 Q132,75 140,73 Q143,72 147,76 Q142,80 136,80 Q130,81 125,76 Q119,74 113,76 Z")),
        (94, StreamGeometry.Parse("M105,94 Q112,86 120,88 C132,94 141,96 150,91 L155,95 Q144,101 132,99 Q126,98 120,94 Q113,92 105,96 Z")),
        (113, StreamGeometry.Parse("M102,112 Q111,105 117,106 Q127,113 136,113 Q147,114 152,110 L160,115 Q152,119 143,120 Q132,121 125,117 Q118,110 110,114 Z M105,120 Q112,119 117,119 L121,122 Q115,125 105,123 Z")),
    ];

    private readonly Planes _planes;
    private readonly Layer _snowBehind;
    private readonly Layer _village;
    private readonly Layer _snowInFront;
    private double _timeSeconds;
    private bool _isAwake;
    private double? _progress;
    private StreamGeometry? _progressArc;

    // The village has hundreds of vector paths. Keep them on a separate visual
    // so the UI thread only records the changing layers on a weather tick.
    public WinterScene() : this(new Planes())
    {
        DetachedFromVisualTree += (_, _) => _planes.Dispose();
    }

    // The full-size illustration owns the two fixed planes. Gallery slots
    // borrow them, even as the winter card changes position between pages.
    internal WinterScene CreatePreview() => new(_planes) { Width = SceneWidth, Height = SceneHeight };

    private WinterScene(Planes planes)
    {
        _planes = planes;
        ClipToBounds = true;
        _snowBehind = new Layer(DrawBackgroundSnow);
        _village = new Layer(DrawVillage);
        _snowInFront = new Layer(DrawForegroundSnow);
        Children.Add(new Layer(_planes.DrawSky));
        Children.Add(_snowBehind);
        Children.Add(_village);
        Children.Add(_snowInFront);
    }

    private sealed class Layer(Action<DrawingContext> draw) : Control
    {
        public override void Render(DrawingContext context) => draw(context);
    }

    private double Depth => (1 - _progress) ?? (_isAwake ? .22 : 0);

    private double Snowfall => !_isAwake ? .29 : _progress.HasValue
        ? .44 + Depth * .77
        : .50 + .09 * Math.Sin(_timeSeconds * .20);

    private void RefreshWeather()
    {
        _snowBehind.InvalidateVisual();
        _snowInFront.InvalidateVisual();
    }

    internal double TimeSeconds
    {
        get => _timeSeconds;
        set
        {
            var time = double.IsFinite(value) ? Math.Max(0, value) : 0;
            if (_timeSeconds == time)
            {
                return;
            }

            _timeSeconds = time;
            RefreshWeather();
        }
    }

    internal bool IsAwake
    {
        get => _isAwake;
        set
        {
            if (_isAwake == value)
            {
                return;
            }

            _isAwake = value;
            _village.InvalidateVisual();
            RefreshWeather();
        }
    }

    internal double? Progress
    {
        get => _progress;
        set
        {
            var progress = value is { } fraction && double.IsFinite(fraction)
                ? (double?)Math.Clamp(fraction, 0, 1)
                : null;
            if (_progress == progress)
            {
                return;
            }

            _progress = progress;
            _progressArc = progress is > 0 and < 1 ? MakeProgressArc(progress.Value) : null;
            _village.InvalidateVisual();
            RefreshWeather();
        }
    }

    // Keep the two fixed planes on opposite sides of the falling snow. A
    // DrawingGroup would replay every vector path for each moving flake.
    private sealed class Planes : IDisposable
    {
        private RenderTargetBitmap? _sky;
        private RenderTargetBitmap? _village;

        internal void DrawSky(DrawingContext context) => DrawPlane(context, ref _sky, Sky, Horizon);
        internal void DrawVillage(DrawingContext context) => DrawPlane(context, ref _village, Village);

        public void Dispose()
        {
            _sky?.Dispose();
            _village?.Dispose();
            _sky = _village = null;
        }
    }

    private static void DrawPlane(DrawingContext context, ref RenderTargetBitmap? image,
        DrawingGroup first, DrawingGroup? second = null)
    {
        // Source rectangles are in pixels in Avalonia 12.1. Use the same
        // Retina artwork at both menu sizes, including the small swatch.
        var bounds = new Rect(0, 0, SceneWidth, SceneHeight);
        if (image is null)
        {
            image = new RenderTargetBitmap(PixelSize.FromSize(bounds.Size, 2), new Vector(192, 192));
            using var paint = image.CreateDrawingContext();
            first.Draw(paint);
            second?.Draw(paint);
        }
        context.DrawImage(image, new Rect(0, 0, image.PixelSize.Width, image.PixelSize.Height), bounds);
    }

    private void DrawBackgroundSnow(DrawingContext context)
    {
        DrawSleigh(context);
        context.Custom(new WeatherFrame(_timeSeconds, Snowfall, _isAwake, foreground: false));
    }

    private void DrawVillage(DrawingContext context)
    {
        _planes.DrawVillage(context);
        if (Depth > 0)
        {
            DrawAccumulation(context, Depth);
        }
        Ornaments.Draw(context);
        if (_isAwake)
        {
            AwakeGlow.Draw(context);
        }
        if (_progress.HasValue)
        {
            context.DrawEllipse(null, OrbitTrack, Moon, MoonOrbit, MoonOrbit);
            if (_progressArc is { } arc)
            {
                context.DrawGeometry(null, OrbitLight, arc);
            }
            else if (_progress == 1)
            {
                context.DrawEllipse(null, OrbitLight, Moon, MoonOrbit, MoonOrbit);
            }
        }
    }

    private void DrawForegroundSnow(DrawingContext context) =>
        context.Custom(new WeatherFrame(_timeSeconds, Snowfall, _isAwake, foreground: true));

    // Keep the village between the two snow layers. Each render operation owns a
    // snapshot of the weather so the compositor can draw it independently of the UI clock.
    private sealed class WeatherFrame(double time, double snowfall, bool awake, bool foreground) : ICustomDrawOperation
    {
        public Rect Bounds => new(0, 0, SceneWidth, SceneHeight);
        public bool HitTest(Point point) => false;
        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
        public void Dispose() { }

        public void Render(ImmediateDrawingContext context)
        {
            var wind = Math.Sin(time * .55);
            if (!foreground)
            {
                DrawSnow(context, time, FarFlakes, FarSnow, snowfall, wind * 2.5);
                return;
            }

            DrawChimneyHaze(context, time);
            if (awake)
            {
                DrawLights(context, time, ExtraLights, phase: 2.8);
            }
            DrawLights(context, time, GarlandLights, phase: 0);
            DrawSnow(context, time, NearFlakes, NearSnow, snowfall, wind * 5);
        }
    }

    private static DrawingGroup PaintSky()
    {
        var scene = new DrawingGroup();
        using var context = scene.Open();
        context.DrawEllipse(Glow(0x4C739FEB, 0x254872B9), null, new Point(161, 52), 112, 69);
        context.DrawEllipse(Glow(0x514E75C8, 0x195687D2), null, new Point(166, 82), 91, 39);
        return scene;
    }

    private static DrawingGroup PaintSleigh()
    {
        var scene = new DrawingGroup();
        using var c = scene.Open();
        c.DrawEllipse(Glow(0x54B3C9FF, 0x264D70BF), null, new Point(14, 2), 41, 15);
        Line(c, 0x9CC3DAFC, .95, "M-32,8 Q-12,9 3,5 M-24,12 Q-11,12 -2,9 M-20,4 L-13,3");
        Spark(c, new Point(-10, 4), 2.2, 0xCAF2F7FF);
        Spark(c, new Point(-22, 7), 1.35, 0x9CD3E6FF);
        Line(c, 0xD6B9D2F6, .9, "M16,2 Q25,5 30,0 Q37,1 44,-3");
        for (var index = 0; index < 2; index++)
        {
            using var harness = c.PushTransform(Matrix.CreateTranslation(24 + index * 14, -2 - index * 4));
            Shape(c, 0xFFE0EEFF, "M0,3 Q3,-1 8,0 L11,-4 L14,-4 L15,-1 L12,0 L10,4 Q7,6 2,5 L-1,6 Z");
            Line(c, 0xFFD8E9FC, .8, "M1,5 L-2,9 H-4 M5,5 L9,8 L12,6 M11,-4 L10,-8 L8,-9 M11,-6 L13,-9 M9,-7 L7,-8");
        }
        Shape(c, 0xFFB34365, "M0,0 Q8,3 14,1 L18,-1 L17,4 Q11,8 3,6 Z M3,1 Q4,-5 7,-5 Q10,-4 11,0 Z");
        Line(c, 0xFFF4EEFC, 1.05, "M9,-2 Q8,-6 5,-5 M2,0 Q10,3 17,0 M4,6 L3,9 M14,6 L14,8 M0,9 Q10,11 19,7 L20,5");
        return scene;
    }

    private void DrawSleigh(DrawingContext c)
    {
        var flight = (_timeSeconds + FlightPeriod * .25) % FlightPeriod / FlightPeriod;
        // Both ends of the flight are transparent, so the return off-screen is invisible.
        var arc = Math.Sin(Math.PI * flight);
        var altitude = 28 - 15 * arc + 4 * flight;
        using var fade = c.PushOpacity(arc * arc);
        using var travel = c.PushTransform(Matrix.CreateRotation(.12 * (2 * flight - 1)) *
            Matrix.CreateTranslation(48 + 192 * flight, altitude));
        Sleigh.Draw(c);
    }

    private static DrawingGroup PaintHorizon()
    {
        var scene = new DrawingGroup();
        using var context = scene.Open();

        var starlight = Ink(0x9CD3E5FF);
        context.DrawEllipse(starlight, null, new Point(71, 34), 0.65, 0.65);
        context.DrawEllipse(starlight, null, new Point(91, 23), 0.5, 0.5);
        context.DrawEllipse(starlight, null, new Point(114, 13), 0.75, 0.75);
        context.DrawEllipse(starlight, null, new Point(146, 19), 0.6, 0.6);
        context.DrawEllipse(starlight, null, new Point(157, 32), 0.6, 0.6);
        context.DrawEllipse(starlight, null, new Point(194, 14), 0.5, 0.5);
        context.DrawEllipse(starlight, null, new Point(202, 36), 0.75, 0.75);
        context.DrawEllipse(starlight, null, new Point(87, 50), 0.6, 0.6);
        context.DrawEllipse(starlight, null, new Point(177, 56), 0.65, 0.65);
        Spark(context, new Point(103, 38), 2.5, 0xBDCDEAFF);
        Spark(context, new Point(195, 53), 2, 0x9DCDEAFF);

        context.DrawEllipse(Glow(0x77BCD9FF, 0x2698BFF7), null, Moon, 28, 27);
        context.DrawEllipse(Ink(0xFFF0F5FF), null, Moon, 9.2, 9.2);
        Shape(context, 0xFFB7C9E5, "M171,23 A9,9 0 0 0 179,39 C170,37 166,30 171,23 Z");
        context.DrawEllipse(Ink(0x486885B2), null, new Point(177.5, 28.5), 1.9, 1.2);
        context.DrawEllipse(Ink(0x306885B2), null, new Point(178.5, 34.6), 1.25, 0.9);
        context.DrawEllipse(Ink(0x32FFFFFF), null, new Point(173.6, 26.4), 1, 0.72);

        Shape(context, 0xF05D7DAB, "M4,133 L50,111 81,93 96,87 111,75 127,84 145,77 168,59 187,75 199,67 210,76 V148 H4 Z");
        Shape(context, 0xB4ACC6EB, "M139,82 L168,59 187,75 178,73 171,68 171,73 165,70 162,74 157,74 148,80 Z M186,78 L199,67 210,76 201,72 201,75 196,72 Z M96,88 L111,75 122,82 115,80 113,83 109,80 102,86 Z");
        Shape(context, 0xFF3D608F, "M12,148 L56,123 78,114 92,104 111,105 133,90 147,88 161,79 177,91 187,89 210,93 V148 Z");
        Shape(context, 0xA580A3CE, "M135,91 L161,79 175,90 167,88 160,84 158,87 150,87 146,92 Z M66,120 L92,104 105,106 94,108 91,112 85,111 Z");

        PaintForest(context, 36, 20, 10, 21, 104, 0xFF315685, 0x7087ADD9);
        PaintForest(context, 53, 14, 17, 26, 113, 0xFF234674, 0x717491BA);
        Shape(context, 0xFF6287B1, "M22,143 C64,121 94,109 136,112 C157,114 178,109 210,103 V148 H22 Z");
        Shape(context, 0xFF9AB4D5, "M28,143 C65,129 87,122 120,125 C159,129 181,118 210,118 V148 H28 Z");
        Shape(context, 0xFFD3E1F7, "M40,148 C80,132 102,132 134,136 C171,141 185,128 210,128 V148 Z");
        Shape(context, 0xFFAEC7E8, "M73,148 C99,139 112,141 132,144 C158,149 181,137 210,138 V148 Z");
        Line(context, 0x91EAF3FF, 1, "M70,131 Q91,123 111,125 M164,128 Q181,125 194,121 M85,143 Q108,138 125,141 M164,143 Q187,136 209,135");
        return scene;
    }

    private static DrawingGroup PaintVillage()
    {
        var scene = new DrawingGroup();
        using var context = scene.Open();
        var evergreens = Ink(0xFF203D68);
        context.DrawGeometry(evergreens, null, Fir(196, 123, 46, 26));
        context.DrawGeometry(evergreens, null, Fir(206, 132, 34, 20));
        context.DrawGeometry(Ink(0xFF315787), null, Fir(94, 129, 28, 16));
        Shape(context, 0xA59EBADD, "M196,77 L189,93 195,90 199,94 Z M196,95 Q200,100 203,102 L198,101 193,102 Z M194,111 Q190,115 185,117 L194,116 Z M206,98 L202,109 206,107 210,109 Z M94,101 L90,113 94,111 99,114 Z");

        context.DrawEllipse(Ink(0x425574A5), null, new Point(129, 132), 39, 5);
        context.DrawEllipse(Glow(0x5290C8FF, 0x199EBEFF), null, new Point(132, 132), 34, 8);
        Shape(context, 0xFF46454D, "M125,115 L134,115 135,130 Q131,132 124,130 Z");
        Line(context, 0xFF867787, 0.9, "M128,121 L127,128");

        var bough = new LinearGradientBrush
        {
            StartPoint = RelativePoint.TopLeft,
            EndPoint = RelativePoint.BottomRight,
            GradientStops =
            {
                new GradientStop(Color.FromUInt32(0xFF527CAB), 0),
                new GradientStop(Color.FromUInt32(0xFF2C527F), 0.46),
                new GradientStop(Color.FromUInt32(0xFF172F54), 1),
            },
        }.ToImmutable();

        Shape(context, bough, "M125,65 C120,84 110,101 95,114 Q101,116 110,114 Q105,118 101,122 Q109,125 118,121 Q123,127 130,124 Q137,129 143,123 Q153,126 159,122 Q157,119 153,116 Q163,119 170,116 C155,106 143,89 134,67 Z");
        Shape(context, 0xFF93ABC9, "M102,112 Q109,108 115,107 Q122,110 129,113 Q142,115 152,111 L158,115 Q144,120 132,117 Q127,117 120,114 Q115,111 110,113 Z M105,120 Q111,121 116,119 L120,122 Q113,124 105,123 Z M143,122 Q150,122 156,120 L159,122 Q152,125 143,123 Z");
        Shape(context, bough, "M128,51 C123,68 114,83 103,93 Q109,95 115,93 L109,99 Q119,101 124,97 Q131,102 138,98 Q144,102 150,99 L146,95 Q151,97 159,95 C146,83 138,68 132,52 Z");
        Shape(context, 0xFFA1B9D7, "M107,91 Q116,87 121,90 C131,95 141,96 150,92 L154,95 Q142,99 132,97 Q121,93 116,93 Q111,95 107,94 Z");
        Shape(context, bough, "M129,40 C126,51 122,60 111,75 Q117,77 122,74 L118,80 Q125,82 129,78 Q139,83 143,79 L139,75 Q145,78 150,75 C139,63 134,54 130,40 Z");
        Shape(context, 0xFFB6CCE7, "M114,73 Q118,69 124,72 Q133,77 141,74 L146,76 Q136,80 127,77 Q120,73 114,75 Z");
        Shape(context, bough, "M129,38 Q126,52 117,60 Q123,62 127,59 Q132,65 141,62 Q133,52 129,38 Z");
        Shape(context, 0xFFC6D9EE, "M129,41 Q126,50 121,55 Q126,53 129,54 Q132,57 135,58 Q132,52 129,41 Z");

        PaintCottage(context);
        PaintLantern(context, new Point(159, 130));
        return scene;
    }

    private static DrawingGroup PaintOrnaments()
    {
        var scene = new DrawingGroup();
        using var context = scene.Open();
        Line(context, 0xB19EBDEB, 0.65, "M120,57 Q127,64 138,62 M117,74 Q130,84 144,78 M111,88 Q130,104 151,93 M102,106 Q132,125 159,110");
        Bauble(context, new Point(127, 72), 2.4, 0xFFE05D7B, 0xFFFFB2C4);
        Bauble(context, new Point(136, 68), 1.6, 0xFFC3DDF8, 0xFFEFFBFF);
        Bauble(context, new Point(132, 88), 2.8, 0xFFD05474, 0xFFFFB2C4);
        Bauble(context, new Point(116, 87), 1.8, 0xFFC3DDF8, 0xFFEFFBFF);
        Bauble(context, new Point(144, 88), 2.3, 0xFFA3C8F6, 0xFFE9F5FF);
        Bauble(context, new Point(123, 104), 2.5, 0xFFA3C8F6, 0xFFE9F5FF);
        Bauble(context, new Point(140, 107), 2.8, 0xFFC3DFF7, 0xFFEFFBFF);
        Bauble(context, new Point(151, 106), 2.1, 0xFFDC5873, 0xFFFFB2C4);
        Bauble(context, new Point(111, 117), 2.2, 0xFFD05474, 0xFFFFB2C4);
        Bauble(context, new Point(130, 121), 2, 0xFFC3DDF8, 0xFFEFFBFF);

        context.DrawEllipse(Glow(0x689DC5FF, 0x2493B5F8), null, TreeStar, 20, 19);
        Shape(context, 0xFFC5DDFA, "M129,29 L130.7,33.8 135.9,34 131.8,37.2 133.2,42.2 129,39.3 124.8,42.2 126.2,37.2 122.1,34 127.3,33.8 Z");
        Shape(context, 0xFFF4F8FF, "M129,29 L129,36 122.1,34 127.3,33.8 Z M129,36 L135.9,34 131.8,37.2 133.2,42.2 Z M129,36 L129,39.3 124.8,42.2 Z");

        return scene;
    }

    private static DrawingGroup PaintSnowbank()
    {
        var scene = new DrawingGroup();
        using var context = scene.Open();
        Shape(context, 0xFFD3E5FA, "M55,149 C79,147 91,137 107,133 C127,125 140,128 155,134 C172,141 194,132 211,130 V149 Z");
        Shape(context, 0xFFE6F0FF, "M70,149 C88,146 99,136 117,134 C132,131 143,134 152,138 C171,144 191,137 211,134 V149 Z");
        Shape(context, 0xFFB8CEE9, "M105,149 C129,141 142,140 159,143 C181,147 190,141 211,141 V149 Z");
        Line(context, 0xB8F4FCFF, 0.85, "M107,134 Q126,127 142,131 M177,137 Q195,135 211,130");
        return scene;
    }

    private static DrawingGroup PaintRoofSnow()
    {
        var scene = new DrawingGroup();
        using var context = scene.Open();
        Shape(context, 0xFFC5D9F0, "M161,112 Q170,103 173,97 Q176,93 182,94 Q187,93 191,96 Q197,101 203,107 Q196,111 188,112 Q180,107 176,102 Q171,110 165,113 Q162,114 161,112 Z");
        Shape(context, 0xFFF2F7FF, "M162,111 Q170,102 173,96 Q176,92 182,93 Q188,92 192,95 Q197,100 203,106 Q199,108 194,105 Q189,102 184,102 Q180,101 177,99 Q174,100 171,106 Q166,112 162,111 Z");
        return scene;
    }

    private static void DrawAccumulation(DrawingContext context, double depth)
    {
        // Each layer thickens in place so the new snow follows the existing contours.
        foreach (var (anchor, shape) in BranchSnow)
        {
            using var drift = context.PushTransform(SnowScale(anchor, depth));
            context.DrawGeometry(BoughSnow, null, shape);
        }

        using (context.PushOpacity(depth))
        {
            RoofSnow.Draw(context);
        }

        using (context.PushTransform(SnowScale(SceneHeight, depth)))
        {
            Snowbank.Draw(context);
        }
    }

    private static Matrix SnowScale(double anchor, double depth) =>
        new(1, 0, 0, depth, 0, anchor * (1 - depth));

    private static void PaintCottage(DrawingContext context)
    {
        context.DrawEllipse(Ink(0x506784AD), null, new Point(179, 132), 24, 4.5);
        Shape(context, 0xFF57384C, "M166,111 L177,100 188,111 V128 L166,130 Z");
        Shape(context, 0xFF372C43, "M188,109 L198,106 V125 L188,128 Z");
        Shape(context, 0xFF524751, "M188,103 V95 L193,94 V105 Z");
        Shape(context, 0xFFE4ECFC, "M187,95 L193,93 194,95 188,96 Z");
        Shape(context, 0xFF33384B, "M162,112 L175,98 188,97 201,108 187,113 176,102 165,114 Z");
        Shape(context, 0xFFC7D8F0, "M162,111 L173,99 Q175,96 180,96 L189,96 Q195,101 202,107 Q195,110 187,111 L176,101 165,113 Z");
        Shape(context, 0xFFE9F0FC, "M162,111 L173,99 Q175,96 180,96 L188,96 Q189,97 190,98 L178,99 Q176,99 175,101 L166,111 Z");
        Line(context, 0xFF83636A, 0.7, "M167,114 L186,113 M167,119 L186,118 M166,124 L186,123");
        context.DrawEllipse(Glow(0x728EA6EE, 0x2698B3FF), null, new Point(176, 120), 17, 12);
        context.DrawEllipse(Glow(0x738FA8EC, 0x2698B3FF), null, new Point(193, 117), 11, 9);
        Shape(context, 0xB5B6CCFF, "M173,125 L180,125 185,132 169,134 Z");
        Shape(context, 0xFF544E72, "M172,114 Q172,111 176,111 Q180,111 181,114 V125 L172,126 Z M189,114 L196,112 V121 L189,123 Z");
        Shape(context, 0xFFE2EBFF, "M173,115 Q173,113 176.5,113 Q179,113 179,115 V124 L173,125 Z M190,115 L195,113.5 V120 L190,121.5 Z");
        Line(context, 0xFF737AAE, 0.85, "M176,113 L176,124 M173,119 L179,118.5 M192.5,114.5 L192.5,121 M190,118 L195,116.5");
        Line(context, 0xFFF4EFF3, 1, "M171,125.5 L180,125 M189,122.5 L196,120.5");
        Shape(context, 0xFFDFEAF9, "M163,132 Q170,129 177,130 Q182,129 188,128 Q193,126 199,127 Q195,131 186,132 Z");
    }

    private static void DrawChimneyHaze(ImmediateDrawingContext context, double time)
    {
        for (var index = 0; index < 3; index++)
        {
            var life = (time * 0.31 + index / 3.0) % 1;
            var extent = (ChimneyHaze.Length - 1) * Math.Sin(Math.PI * life);
            var drift = life * (6 + 2.6 * Math.Sin(life * 5 - time * 0.55));
            var center = new Point(190.5 + drift, 92 - 16 * life);
            context.DrawEllipse(ChimneyHaze[(int)Math.Round(extent)], null, center, 0.85 + 2.85 * life, 0.6 + 1.75 * life);
        }
    }

    private static DrawingGroup PaintAwakeGlow()
    {
        var scene = new DrawingGroup();
        using var context = scene.Open();
        context.DrawEllipse(Glow(0x789BC7FF, 0x239ABCF7), null, TreeStar, 25, 24);
        Spark(context, TreeStar, 4.2, 0xFFF3F8FF);
        Spark(context, new Point(107, 28), 2.8, 0xBDE4EEFF);
        Spark(context, new Point(150, 41), 3.1, 0xCEE5F1FF);
        Spark(context, new Point(190, 25), 2.2, 0xAEEBF3FF);
        return scene;
    }

    private static void PaintForest(DrawingContext context, int startX, int count, int minHeight, int maxHeight, int baseY, uint foliage, uint snow)
    {
        var random = new Random(startX);
        var trees = Ink(foliage);
        var frost = Ink(snow);
        for (var index = 0; index < count; index++)
        {
            var x = startX + index * 10 + random.NextDouble() * 5;
            var y = baseY + (210 - x) * 0.1 + random.NextDouble() * 5;
            var height = random.Next(minHeight, maxHeight);
            var width = height * (0.44 + random.NextDouble() * 0.23);
            context.DrawGeometry(trees, null, Fir(x, y, height, width));

            var snowCap = new StreamGeometry();
            using (var shape = snowCap.Open())
            {
                shape.BeginFigure(new Point(x, y - height), true);
                shape.LineTo(new Point(x - width * 0.22, y - height * 0.57));
                shape.LineTo(new Point(x - width * 0.03, y - height * 0.65));
                shape.LineTo(new Point(x + width * 0.17, y - height * 0.57));
                shape.EndFigure(true);
            }

            context.DrawGeometry(frost, null, snowCap);
        }
    }

    private static StreamGeometry Fir(double x, double y, double height, double width)
    {
        var fir = new StreamGeometry();
        using var shape = fir.Open();
        shape.BeginFigure(new Point(x, y - height), true);
        shape.LineTo(new Point(x - width * 0.28, y - height * 0.53));
        shape.LineTo(new Point(x - width * 0.16, y - height * 0.57));
        shape.LineTo(new Point(x - width * 0.41, y - height * 0.23));
        shape.LineTo(new Point(x - width * 0.32, y - height * 0.26));
        shape.LineTo(new Point(x - width * 0.53, y - height * 0.03));
        shape.QuadraticBezierTo(new Point(x, y + height * 0.07), new Point(x + width * 0.51, y - height * 0.04));
        shape.LineTo(new Point(x + width * 0.26, y - height * 0.26));
        shape.LineTo(new Point(x + width * 0.39, y - height * 0.23));
        shape.LineTo(new Point(x + width * 0.14, y - height * 0.56));
        shape.LineTo(new Point(x + width * 0.27, y - height * 0.53));
        shape.EndFigure(true);
        return fir;
    }

    private static void PaintLantern(DrawingContext context, Point point)
    {
        context.DrawEllipse(Glow(0x67A6B8FF, 0x1FD3DCFF), null, point, 9, 8);
        context.DrawLine(Stroke(0xFF514D6D, 1.25), new Point(point.X, point.Y + 1), new Point(point.X, point.Y + 6));
        context.DrawRectangle(Ink(0xFFD1DDFF), Stroke(0xFF7678A0, 0.8), new Rect(point.X - 1.6, point.Y - 1.9, 3.2, 3.3), 0.6, 0.6);
        context.DrawEllipse(Ink(0xFFF7F5FF), null, new Point(point.X, point.Y - 0.1), 0.6, 0.9);
    }

    private static void Bauble(DrawingContext context, Point point, double radius, uint color, uint shine)
    {
        var body = Ink(color);
        context.DrawEllipse(Ink(0x60112142), null, new Point(point.X + 0.35, point.Y + 0.65), radius + 0.3, radius + 0.3);
        context.DrawLine(Stroke(0xC6B3C9E7, 0.55), new Point(point.X, point.Y - radius - 1.1), new Point(point.X, point.Y - radius + 0.15));
        context.DrawEllipse(body, null, point, radius, radius);
        context.DrawEllipse(Ink(shine), null, new Point(point.X - radius * 0.3, point.Y - radius * 0.34), radius * 0.45, radius * 0.35);
    }

    private static void DrawLights(ImmediateDrawingContext context, double time, Point[] lights, double phase)
    {
        for (var index = 0; index < lights.Length; index++)
        {
            var point = lights[index];
            var rhythm = 0.7 + index % 4 * 0.17;
            var step = (int)Math.Round((Math.Sin(time * rhythm + index * 1.85 + phase) + 1) * 5.5);
            var colors = (index % 8) switch
            {
                1 or 5 => IceLights,
                _ => SilverLights,
            };
            context.DrawEllipse(LightHalos[step], null, point, 2.3, 2.3);
            context.DrawEllipse(colors[step], null, point, 0.81, 0.88);
        }
    }

    private static void DrawSnow(ImmediateDrawingContext context, double time, Flake[] flakes,
        IImmutableBrush[] tints, double intensity, double wind)
    {
        // Bring flakes in gently beyond the text's right margin.
        const double left = SnowEdge - 12;
        const double travelWidth = SceneWidth + 12 - left;
        foreach (var flake in flakes)
        {
            // Thicker snowfall brings more flakes into view along the same trajectories.
            var visibility = Math.Clamp((intensity - flake.Threshold) * 5, 0, 1);
            if (visibility == 0)
            {
                continue;
            }

            var sway = Math.Sin(time * 0.51 + flake.Phase) * flake.Sway;
            var x = (flake.X + time * flake.Speed * 0.38 + sway + wind - left) % travelWidth + left;
            var fade = (int)(Math.Clamp((x - SnowEdge) / 15, 0, 1) * visibility * (tints.Length - 1));
            if (fade == 0)
            {
                continue;
            }

            var y = (flake.Y + time * flake.Speed) % (SceneHeight + 10) - 5;
            context.DrawEllipse(tints[fade], null, new Point(x, y), flake.Radius, flake.Radius);
        }
    }

    private static Flake[] MakeSnowfall(int count, bool near)
    {
        var random = new Random(near ? 3059 : 1047);
        var flakes = new Flake[count];
        for (var index = 0; index < flakes.Length; index++)
        {
            flakes[index] = new Flake(
                SnowEdge + 2 + random.NextDouble() * (SceneWidth - SnowEdge + 3),
                (index + random.NextDouble()) * (SceneHeight + 10) / flakes.Length,
                (near ? 10 : 4.6) + random.NextDouble() * (near ? 7 : 5),
                (near ? 0.66 : 0.33) + random.NextDouble() * 0.47,
                2.6 + random.NextDouble() * 4.4,
                random.NextDouble() * Math.Tau,
                random.NextDouble());
        }

        return flakes;
    }

    private static StreamGeometry MakeProgressArc(double progress)
    {
        var angle = progress * Math.Tau;
        var arc = new StreamGeometry();
        using var shape = arc.Open();
        shape.BeginFigure(new Point(Moon.X, Moon.Y - MoonOrbit), false);
        shape.ArcTo(new Point(Moon.X + MoonOrbit * Math.Sin(angle), Moon.Y - MoonOrbit * Math.Cos(angle)),
            new Size(MoonOrbit, MoonOrbit), 0, progress > 0.5, SweepDirection.Clockwise);
        shape.EndFigure(false);
        return arc;
    }

    private static void Spark(DrawingContext context, Point point, double size, uint color)
    {
        var star = new StreamGeometry();
        using (var shape = star.Open())
        {
            shape.BeginFigure(new Point(point.X, point.Y - size), true);
            shape.QuadraticBezierTo(point, new Point(point.X + size * 0.75, point.Y));
            shape.QuadraticBezierTo(point, new Point(point.X, point.Y + size));
            shape.QuadraticBezierTo(point, new Point(point.X - size * 0.75, point.Y));
            shape.QuadraticBezierTo(point, new Point(point.X, point.Y - size));
            shape.EndFigure(true);
        }

        context.DrawGeometry(Ink(color), null, star);
    }

    private static IBrush Glow(uint center, uint shoulder) => new RadialGradientBrush
    {
        GradientStops =
        {
            new GradientStop(Color.FromUInt32(center), 0),
            new GradientStop(Color.FromUInt32(shoulder), 0.46),
            new GradientStop(Color.FromUInt32(shoulder & 0xFFFFFF), 1),
        },
    }.ToImmutable();

    private static IImmutableBrush[] MakeTints(byte red, byte green, byte blue, int minimum = 175, int maximum = 255)
    {
        var brushes = new IImmutableBrush[12];
        for (var index = 0; index < brushes.Length; index++)
        {
            var alpha = (byte)(minimum + (maximum - minimum) * index / (brushes.Length - 1));
            brushes[index] = new ImmutableSolidColorBrush(Color.FromArgb(alpha, red, green, blue));
        }

        return brushes;
    }

    private static IBrush Ink(uint color) => new ImmutableSolidColorBrush(color);

    private static IPen Stroke(uint color, double width) => new ImmutablePen(color, width, lineCap: PenLineCap.Round);

    private static void Shape(DrawingContext context, uint color, string path) => Shape(context, Ink(color), path);

    private static void Shape(DrawingContext context, IBrush brush, string path) => context.DrawGeometry(brush, null, StreamGeometry.Parse(path));

    private static void Line(DrawingContext context, uint color, double width, string path) => context.DrawGeometry(null, Stroke(color, width), StreamGeometry.Parse(path));

    private readonly record struct Flake(double X, double Y, double Speed, double Radius, double Sway, double Phase, double Threshold);
}
