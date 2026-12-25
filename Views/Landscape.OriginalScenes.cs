using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace AmphetamineNet.Views;

internal sealed class OriginalLandscape : Control
{
    private string? _theme;
    private double? _elapsed;
    private double _phase;
    private bool _awake;

    internal void SetFrame(string? theme, double? elapsed, double phase, bool awake)
    {
        _theme = theme;
        _elapsed = elapsed;
        _phase = phase;
        _awake = awake;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        // Ambient movement repeats in 36 seconds. The main event follows the deadline independently.
        switch (_theme)
        {
            case "dark":
                DrawNight(context, _elapsed, _phase);
                break;
            case "sunset":
                DrawSunset(context, _elapsed, _phase);
                break;
            case "forest":
                DrawForest(context, _elapsed, _phase, _awake);
                break;
            case "glass":
                DrawGlass(context, _elapsed, _phase);
                break;
            default:
                DrawDawn(context, _elapsed, _phase);
                break;
        }
    }

    private static void DrawDawn(DrawingContext c, double? elapsed, double phase)
    {
        var sunY = elapsed is double timed ? 96 - 59 * timed : 66 - 4 * Math.Sin(phase);
        Place(c, Dawn.Sun, 187, sunY);
        Place(c, Dawn.Clouds, 11 * Math.Sin(phase * 2), 3 * Math.Sin(phase * 3));
        Dawn.Terraces.Draw(c);
        // Sails and all other moving pieces are drawn from retained geometry.
        using (c.PushTransform(Matrix.CreateRotation(phase * 7 + .13) * Matrix.CreateTranslation(160, 82)))
        {
            Dawn.Sails.Draw(c);
        }
        Dawn.Bank.Draw(c);
    }

    private static void DrawNight(DrawingContext c, double? elapsed, double phase)
    {
        Night.Stars.Draw(c);
        var moonY = elapsed is double timed ? 91 - 58 * timed : 56 - 4 * Math.Sin(phase);
        Place(c, Night.Moon, 176, moonY);
        Place(c, Night.Clouds, 11 * Math.Sin(phase * 3), 2 * Math.Sin(phase * 2));
        Night.Bough.Draw(c);
        using (c.PushOpacity(.62 + .38 * (.5 + .5 * Math.Sin(phase * 6))))
        {
            Night.OwlEyes.Draw(c);
        }
    }

    private static void DrawSunset(DrawingContext c, double? elapsed, double phase)
    {
        Place(c, Sunset.Sun, 189, elapsed is double timed ? 48 + 63 * timed : 62 + 3 * Math.Sin(phase));
        Place(c, Sunset.Streaks, 11 * Math.Sin(phase * 2), 2 * Math.Sin(phase * 3));
        Sunset.Mesa.Draw(c);
        for (var i = 0; i < 3; i++)
        {
            var flight = phase * 3 + i * .41;
            using var wing = c.PushTransform(Matrix.CreateScale(1 - i * .17, .7 + .3 * Math.Cos(phase * 12 + i)) *
                Matrix.CreateTranslation(161 + i * 13 + 19 * Math.Sin(flight), 34 - i * 7 + 4 * Math.Sin(flight * 2)));
            Sunset.Swallow.Draw(c);
        }
    }

    private static void DrawForest(DrawingContext c, double? elapsed, double phase, bool awake)
    {
        Forest.Grove.Draw(c);
        var light = elapsed ?? (awake ? .66 : .48);
        using (c.PushOpacity(.24 + .76 * light))
        {
            Place(c, Forest.Haze, 167 + 10 * Math.Sin(phase * 2), 101 + 4 * Math.Sin(phase * 3));
        }
        Forest.Undergrowth.Draw(c);
        for (var i = 0; i < Forest.Lights.Length; i++)
        {
            var point = Forest.Lights[i];
            var drift = phase * (i % 3 + 2) + i * 1.9;
            var flicker = .57 + .43 * Math.Sin(phase * 8 + i * 2.4);
            using var lightOpacity = c.PushOpacity((.23 + .77 * light) * flicker);
            var x = point.X + (5 + i % 4) * Math.Sin(drift);
            var y = point.Y + (3 + i % 3) * Math.Cos(drift);
            c.DrawEllipse(Forest.FireflyHalo, null, new Point(x, y), 8, 8);
            c.DrawEllipse(Forest.Firefly, null, new Point(x, y), 1.2 + i % 3 * .32, 1.2 + i % 3 * .32);
        }
    }

    private static void DrawGlass(DrawingContext c, double? elapsed, double phase)
    {
        Glass.Fold.Draw(c);
        var reflection = elapsed is double timed ? 20 - 51 * timed : 12 * Math.Sin(phase);
        // The highlight moves inside the same silhouette as the liquid face throughout the cycle.
        using (c.PushGeometryClip(Glass.Face))
        {
            Place(c, Glass.Reflection, reflection + 19 * Math.Sin(phase * 2), 3 * Math.Sin(phase * 3));
        }
        Glass.Rim.Draw(c);
        Place(c, Glass.Drop, 174 + 7 * Math.Sin(phase * 3), 49 + 8 * Math.Sin(phase * 2));
        using var smaller = c.PushTransform(Matrix.CreateScale(.35, .35) *
            Matrix.CreateTranslation(196 + 4 * Math.Sin(phase * 2 + 1), 79 - 6 * Math.Sin(phase * 3)));
        Glass.Drop.Draw(c);
    }

    private static class Dawn
    {
        internal static readonly DrawingGroup Sun = Artwork(c =>
        {
            c.DrawEllipse(Halo(0xD6FFDAA5), null, new Point(), 68, 61);
            c.DrawEllipse(Wash(0xFFFFF3DB, 0xFFFFC38E), null, new Point(), 17, 17);
        });

        internal static readonly DrawingGroup Clouds = Artwork(c =>
        {
            Fill(c, 0x77FFE4DA, "M89,39 Q116,28 138,34 Q153,37 178,34 Q165,43 141,40 Q112,39 89,39 Z M158,66 Q183,59 215,60 L228,65 Q192,63 158,66 Z");
            Fill(c, 0x5AFBD9FF, "M117,54 Q146,47 163,52 Q184,55 203,49 Q183,61 164,56 Q142,54 117,54 Z");
        });

        internal static readonly DrawingGroup Terraces = Artwork(c =>
        {
            Fill(c, Wash(0xFFD8B2CC, 0xFF7C77B9), "M63,148 Q99,121 128,110 Q163,105 174,91 Q192,82 210,85 V148 Z");
            Fill(c, Wash(0xFFBD9CDC, 0xFF6D63AE), "M47,148 Q83,132 110,127 C144,122 159,111 192,106 L210,104 V148 Z");
            Fill(c, Wash(0xFF9B8BCF, 0xFF5C579B), "M92,148 C123,141 142,143 161,132 Q185,118 210,118 V148 Z");
            Line(c, 0xBFFFE4DF, 1.4, "M98,129 Q140,122 167,111 M169,128 Q191,119 209,119 M123,144 Q145,137 155,135");
            Fill(c, 0xFF403E77, "M150,116 L154,78 L160,69 L166,77 L170,117 Z");
            Fill(c, Wash(0xFFE9D7E2, 0xFF8A76AB), "M154,115 L157,81 L164,78 L168,115 Z");
            Line(c, 0xADFBE4D0, 1.2, "M158,84 L155,114 M163,95 V100");
            Fill(c, 0xFF57467F, "M158,116 L159,106 Q161,103 164,106 L165,116 Z");
        });

        internal static readonly DrawingGroup Sails = Artwork(c =>
        {
            var sail = StreamGeometry.Parse("M0,-3 L0,-24 L6,-22 L3,-6 Z");
            var canvas = Wash(0xFFFFEFE6, 0xFFCABAD9);
            var beam = new ImmutablePen(0xFF534778, 1.3, lineCap: PenLineCap.Round);
            for (var i = 0; i < 4; i++)
            {
                using var rotate = c.PushTransform(Matrix.CreateRotation(i * Math.PI / 2));
                c.DrawLine(beam, default, new Point(0, -25));
                c.DrawGeometry(canvas, null, sail);
            }
            c.DrawEllipse(Ink(0xFFF9E1DE), beam, default, 2.2, 2.2);
        });

        internal static readonly DrawingGroup Bank = Artwork(c =>
        {
            Fill(c, 0xFF534985, "M106,148 Q135,129 155,128 L172,128 Q186,126 210,131 V148 Z");
            Line(c, 0xDCCFB9DF, 1.1, "M180,138 Q180,127 174,126 M180,138 Q184,126 189,124 M192,140 Q194,128 201,127");
        });
    }

    private static class Night
    {
        internal static readonly DrawingGroup Stars = Artwork(c =>
        {
            Line(c, 0xC4D8D6FF, 1.45, "M82,48 h.15 M115,16 h.15 M135,29 h.15 M166,13 h.15 M196,42 h.15 M177,108 h.15 M100,73 h.15");
            Line(c, 0xA6DED9FA, 1, "M145,12 v5 M143,14.5 h4 M194,16 v4 M192,18 h4");
        });

        internal static readonly DrawingGroup Moon = Artwork(c =>
        {
            c.DrawEllipse(Halo(0x918E94FF), null, new Point(), 44, 44);
            Fill(c, Wash(0xFFFFF3FF, 0xFFD0DAFE), "M5,-19 C-7,-11 -4,9 14,12 Q20,13 22,10 C15,22 -2,25 -13,14 C-25,1 -17,-19 5,-19 Z");
            Line(c, 0x4B8F9CD8, 1.2, "M-14,4 Q-13,12 -5,16 M-8,-10 L-10,-9");
        });

        internal static readonly DrawingGroup Clouds = Artwork(c =>
        {
            Fill(c, 0x687D7BC4, "M101,64 Q121,55 146,60 Q168,64 182,57 Q170,70 146,65 Q123,66 101,64 Z M111,88 Q146,78 185,84 Q167,88 151,86 Q124,90 111,88 Z");
            Line(c, 0x6CB1A7EE, 1.25, "M93,69 Q122,66 136,68 M147,72 Q167,69 184,71");
        });

        internal static readonly DrawingGroup Bough = Artwork(c =>
        {
            Fill(c, 0xFF202044, "M207,148 Q200,127 200,104 Q180,92 168,93 L154,99 L159,93 L143,94 L123,86 L136,89 L151,89 Q175,84 194,94 Q193,70 195,60 L188,47 L172,39 L187,43 L182,33 L193,44 L198,52 Q202,31 210,24 V148 Z");
            Fill(c, 0xFF343163, "M204,134 Q197,115 198,102 L207,108 L210,134 Z M162,91 Q174,89 190,95 Q173,92 162,91 Z");
            Fill(c, 0xFF26244E, "M90,148 Q140,135 163,141 Q186,131 210,135 V148 Z");
            Fill(c, 0xFFA8A5CA, "M174,88 Q166,88 166,80 L166,70 L170,73 Q174,71 178,73 L182,70 L182,79 Q183,86 178,89 Z");
            Fill(c, 0xFF7374A0, "M167,81 Q171,80 174,87 Q169,88 167,81 Z M182,81 Q179,80 176,87 Q181,87 182,81 Z");
            Fill(c, 0xFF494777, "M173,80 L176,80 L174.5,83 Z");
        });

        internal static readonly DrawingGroup OwlEyes = Artwork(c =>
        {
            c.DrawEllipse(Ink(0xFFE4ECFF), null, new Point(170.5, 77.5), 1.55, 1.3);
            c.DrawEllipse(Ink(0xFFE4ECFF), null, new Point(178.25, 77.5), 1.55, 1.3);
        });
    }

    private static class Sunset
    {
        internal static readonly DrawingGroup Sun = Artwork(c =>
        {
            c.DrawEllipse(Halo(0xE7FF9B61), null, new Point(), 64, 46);
            c.DrawEllipse(Wash(0xFFFFF2C2, 0xFFF6A46F), null, new Point(), 20, 20);
        });

        internal static readonly DrawingGroup Streaks = Artwork(c =>
        {
            Fill(c, 0x63FFBFA1, "M95,59 Q120,53 138,57 Q148,60 162,55 Q151,64 136,61 Q118,58 95,59 Z M166,65 Q185,66 201,61 L227,61 Q208,62 202,67 Q182,69 166,65 Z");
            Line(c, 0x80F5B399, 1.3, "M112,69 Q129,67 150,70 M159,75 Q187,74 213,77");
        });

        internal static readonly DrawingGroup Mesa = Artwork(c =>
        {
            Fill(c, Wash(0xFFD58780, 0xFF844565), "M75,148 L105,119 L133,107 L142,91 L154,90 L166,107 L170,83 L191,80 L199,83 L210,90 V148 Z");
            Fill(c, Wash(0xFFBF7270, 0xFF773B5B), "M117,148 L140,120 L154,114 L165,104 L170,83 L184,82 L179,103 L174,117 L152,131 L145,148 Z");
            Fill(c, Wash(0xFF934D65, 0xFF512C4A), "M160,148 L162,130 L178,116 L183,105 L191,80 L199,83 L210,90 V148 Z");
            Line(c, 0xA5F8AD8C, 1.35, "M166,101 L190,97 L210,100 M163,108 L188,104 L210,106 M154,120 L173,115 L210,113 M133,111 L151,103 L160,103");
            Fill(c, 0xFF492841, "M61,148 L99,141 L124,143 L146,132 L167,131 L191,128 L210,136 V148 Z");
            Line(c, 0xAAE1947D, 1.25, "M81,146 L99,141 L123,143 L145,133 M171,136 L184,132 L192,132");
        });

        internal static readonly DrawingGroup Swallow = Artwork(c =>
        {
            Fill(c, 0xFF522C48, "M-10,-5 Q-2,-4 0,-.4 Q3,-4 10,-4 Q4,-2 2,1 L4,5 L0,3 L-3,5 L-2,1 Q-5,-2 -10,-5 Z");
            Line(c, 0x77FFE4BC, .75, "M-8,-4 Q-3,-3 -1,-1 M2,-1 Q4,-3 7,-3");
        });
    }

    private static class Forest
    {
        internal static readonly Point[] Lights =
        [new(128, 104), new(143, 87), new(160, 111), new(176, 77), new(194, 109), new(180, 130), new(199, 89), new(148, 129), new(181, 102)];
        internal static readonly IBrush FireflyHalo = Halo(0xD8F7F9AD);
        internal static readonly IBrush Firefly = Ink(0xFFFFF4BB);
        internal static readonly DrawingGroup Grove = Artwork(c =>
        {
            Fill(c, Wash(0x0857A084, 0xFF508469), "M89,0 H210 V148 H75 Q104,118 111,88 Z");
            Fill(c, 0xA3316255, "M127,0 L134,0 L131,54 L140,103 L132,107 L124,57 Z M150,0 H156 L148,67 L154,106 L144,109 L141,68 Z M183,2 L191,0 L184,65 L187,123 L176,122 L177,64 Z");
            Fill(c, Wash(0xFF245348, 0xFF192F2D), "M100,0 H119 L109,29 L111,82 L117,110 L105,120 L98,96 L100,44 L92,23 Z M195,0 H210 V139 L193,131 L196,103 L191,52 Z");
            Fill(c, 0xFF2C584A, "M99,47 Q105,32 119,17 L138,0 H152 L128,18 Q111,30 99,47 Z M195,66 Q183,49 168,33 L150,25 L166,27 L171,21 L174,30 Q192,42 201,58 Z");
            Line(c, 0x8B77A387, 1.5, "M105,39 Q102,68 105,86 M195,37 Q197,61 199,70 M199,81 L201,113 M124,18 L135,9");
            Fill(c, Wash(0xFF4F7459, 0xFF24493C), "M66,148 Q107,120 126,121 Q149,108 174,112 Q190,115 210,126 V148 Z");
            Fill(c, Wash(0x9084AD80, 0xFF6F9B6F), "M162,113 Q148,118 154,123 C160,128 188,126 188,132 Q187,137 138,148 H183 Q209,139 206,132 C202,123 174,124 169,121 Q164,117 171,113 Z");
        });

        internal static readonly DrawingGroup Haze = Artwork(c =>
        {
            c.DrawEllipse(Halo(0xC3D0D98F), null, new Point(), 54, 45);
        });

        internal static readonly DrawingGroup Undergrowth = Artwork(c =>
        {
            Fill(c, 0xFF172F2B, "M89,148 Q118,130 139,133 Q126,139 127,148 Z M202,134 L210,126 V148 H194 Z");
            Line(c, 0xFF93B38B, 1.15, "M124,140 Q124,127 117,117 M123,134 L115,123 M122,129 L125,121 M118,140 L112,130 M200,145 Q204,126 196,120 M202,136 L209,130 M201,131 L194,125");
            Line(c, 0xCBF7DDB4, 1.35, "M137,137 V131 M142,138 V130 M189,142 V137");
            Fill(c, 0xFFDEA08D, "M132,131 Q137,125 141,131 Z M138,130 Q141,125 145,130 Z M185,137 Q189,132 193,137 Z");
        });
    }

    private static class Glass
    {
        internal static readonly StreamGeometry Face = StreamGeometry.Parse("M62,137 C92,132 105,83 140,77 C164,73 188,106 212,50 V138 C184,156 156,132 138,129 C113,126 101,150 62,137 Z");
        internal static readonly DrawingGroup Fold = Artwork(c =>
        {
            Fill(c, Wash(0x208BDBFF, 0xB8B8AFFC), "M62,49 C97,8 141,10 158,39 C180,78 174,96 210,92 V148 H174 C153,127 154,94 140,70 C115,28 97,46 62,49 Z");
            Line(c, 0xA1E2E9FF, 1.2, "M88,31 C126,11 150,11 166,48 Q181,89 210,92");
            c.DrawGeometry(Wash(0xC8D1F8FF, 0xC16267C5), null, Face);
            Fill(c, Wash(0x55C6FBFF, 0xD9B3CAFF), "M72,140 C110,139 115,112 143,110 S179,135 210,110 V139 C173,157 158,125 135,130 Q96,150 72,140 Z");
        });

        internal static readonly DrawingGroup Reflection = Artwork(c =>
        {
            Fill(c, Wash(0xB7F8FCFF, 0x003DD9FF), "M103,124 C137,99 131,68 166,64 Q183,62 207,60 C169,72 164,82 150,107 Q134,129 103,124 Z");
            Line(c, 0xC2F3F4FF, 2.4, "M110,123 Q137,118 152,92 T187,67");
            Line(c, 0xBEF6BAEC, 1.4, "M119,126 Q144,121 159,94 T192,71");
        });

        internal static readonly DrawingGroup Rim = Artwork(c =>
        {
            Line(c, 0xCCF2FAFF, 1.5, "M65,137 C93,133 106,82 140,77 C165,73 189,105 212,50 M123,114 Q142,105 157,113 T186,121 Q201,122 210,112");
            Line(c, 0xBEFDD4FF, 1.2, "M138,81 C164,77 189,109 212,55");
        });

        internal static readonly DrawingGroup Drop = Artwork(c =>
        {
            Fill(c, Wash(0x88DAF2FF, 0xA26789DD), "M-20,-6 C-19,-19 -1,-19 11,-12 C25,-4 24,11 13,16 C-3,24 -25,13 -20,-6 Z");
            Line(c, 0xC7F5F9FF, 1.4, "M-20,-6 C-18,-20 -1,-19 11,-12 C25,-4 25,11 13,16 C-2,24 -25,13 -20,-6 Z");
            Fill(c, 0xB6F9FCFF, "M-15,-7 Q-11,-15 0,-13 Q-8,-11 -15,-7 Z M16,9 Q13,15 5,16 Q12,12 16,9 Z");
        });
    }

    private static void Place(DrawingContext c, DrawingGroup art, double x, double y)
    {
        using var offset = c.PushTransform(Matrix.CreateTranslation(x, y));
        art.Draw(c);
    }

    private static DrawingGroup Artwork(Action<DrawingContext> paint)
    {
        var artwork = new DrawingGroup();
        using var context = artwork.Open();
        paint(context);
        return artwork;
    }

    private static IBrush Ink(uint color) => new ImmutableSolidColorBrush(color);

    private static IBrush Halo(uint color) => new RadialGradientBrush
    {
        GradientStops =
        {
            new(Color.FromUInt32(color), 0),
            new(Color.FromUInt32((color & 0xFFFFFF) | (color >> 25 << 24)), .46),
            new(Color.FromUInt32(color & 0xFFFFFF), 1),
        },
    }.ToImmutable();

    private static IBrush Wash(uint first, uint second) => new LinearGradientBrush
    {
        StartPoint = RelativePoint.TopLeft,
        EndPoint = RelativePoint.BottomRight,
        GradientStops = { new(Color.FromUInt32(first), 0), new(Color.FromUInt32(second), 1) },
    }.ToImmutable();

    private static void Fill(DrawingContext c, uint color, string path) => Fill(c, Ink(color), path);
    private static void Fill(DrawingContext c, IBrush brush, string path) => c.DrawGeometry(brush, null, StreamGeometry.Parse(path));
    private static void Line(DrawingContext c, uint color, double width, string path) =>
        c.DrawGeometry(null, new ImmutablePen(color, width, lineCap: PenLineCap.Round), StreamGeometry.Parse(path));
}
