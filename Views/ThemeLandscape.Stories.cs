using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace AmphetamineNet.Views;

internal sealed partial class ThemeLandscape
{
    private sealed class Vinyl : Scene
    {
        private readonly DrawingGroup _cabinet = Layer(c =>
        {
            c.DrawEllipse(Glow(0xB6F09076, 0x00F09076), null, new Point(177, 80), 73, 72);
            Fill(c, Gradient(0xFF774558, 0xFF512C42, 0xFF352336, .42),
                "M105 69 Q108 64 115 63 L205 54 Q211 54 217 60 L232 113 Q234 123 227 126 L121 144 Q113 146 108 139 L94 88 Q92 77 105 69 Z");
            Fill(c, Gradient(0xFFAE6C72, 0xFF82515F, 0xFF60394E, .55),
                "M102 71 Q104 66 114 65 L208 57 Q214 57 217 64 L230 111 Q233 119 224 121 L118 136 Q109 136 106 129 L94 85 Q92 77 102 71 Z");
            Line(c, 0xC7E4A384, 1.15, "M98 76 Q103 69 114 68 L199 61 M120 132 L220 118 M113 138 L156 132");
            c.DrawEllipse(ColorBrush(0xFF48293C), null, new Point(200, 66), 7.5, 6);
            c.DrawEllipse(ColorBrush(0xFFC68784), null, new Point(200, 64.5), 6.1, 4.7);
            c.DrawEllipse(ColorBrush(0xFF4F2C45), null, new Point(200, 64.5), 3.1, 2.8);
            c.DrawEllipse(ColorBrush(0xFFFFAA76), null, new Point(115, 124), 2.7, 2.35);
            Line(c, 0xC7DC9D84, 1.05, "M120 122 L129 121 M121 125 L129 124 M204 111 l9 -1 M205 114 l9 -1");
        });

        private readonly DrawingGroup _disc = Layer(c =>
        {
            c.DrawEllipse(Gradient(0xFF3B3142, 0xFF1E2433, 0xFF341F34, .8), new ImmutablePen(0xFFDC9592, .95), default, 43, 43);
            c.DrawEllipse(null, new ImmutablePen(0x824A5A6D, .86), default, 39.5, 39.5);
            c.DrawEllipse(null, new ImmutablePen(0xA6696074, .9), default, 35, 35);
            c.DrawEllipse(null, new ImmutablePen(0x935E5768, .83), default, 29.5, 29.5);
            c.DrawEllipse(null, new ImmutablePen(0x805B566C, .76), default, 24, 24);
            Fill(c, Gradient(0xBEB6A6E5, 0x73999DD6, 0x00C9ADDF, 1), "M-35 -22 Q-28 -31 -15 -36 L-6 -20 Q-12 -17 -16 -12 Z");
            Fill(c, Gradient(0x00C5ADE1, 0x9CC78E9F, 0xC9E8A6A1, .9), "M20 6 L38 9 Q37 24 22 33 L12 18 Q17 14 20 6 Z");
        });

        private readonly DrawingGroup _label = Layer(c =>
        {
            c.DrawEllipse(ColorBrush(0xFFE58179), null, default, 17.7, 17.7);
            Fill(c, 0xFFFAAD89, "M-17 2 Q-13 -6 -3 -12 Q4 -16 11 -14 Q14 -12 15 -7 Q5 -8 -2 -1 Q-8 7 -8 16 Q-15 12 -17 2 Z");
            Fill(c, 0xFFC65565, "M-9 15 Q-6 7 1 4 Q10 0 17 2 Q17 10 11 14 Q1 20 -9 15 Z");
            Line(c, 0xFFFFC5A3, 1.3, "M-8 -8 L1 -12 M7 4 l5 1 M6 8 l4 1 M-2 12 l3 -2");
            c.DrawEllipse(ColorBrush(0xFFFFD3AF), null, default, 2.2, 2.2);
            c.DrawEllipse(ColorBrush(0xFF6D3A54), null, default, .85, .85);
        });

        private readonly DrawingGroup _arm = Layer(c =>
        {
            Line(c, 0xFF473347, 5, "M0 0 L0 21 Q0 26 -6 33 L-12 40");
            Line(c, 0xFFF9C6A7, 2.5, "M.5 0 L.5 21 Q.5 26 -5.4 33 L-11 38.6");
            Line(c, 0xFFFFDEC0, .9, "M1 3 L1 19 M-.5 24 L-4 30");
            Fill(c, 0xFF563A50, "M-9 35 L-4 39 L-12 47 L-17 43 Z");
            Line(c, 0xFFFFA791, 1.05, "M-15 43 L-11 45");
        });

        public override void Draw(DrawingContext context, double? elapsed, double phase)
        {
            using var placement = context.PushTransform(Matrix.CreateScale(.83, .87) * Matrix.CreateTranslation(12, 8));
            _cabinet.Draw(context);
            using (context.PushTransform(Matrix.CreateScale(1, .75) * Matrix.CreateTranslation(164, 94)))
            {
                _disc.Draw(context);
                using var rotate = context.PushTransform(Matrix.CreateRotation(phase * 16));
                _label.Draw(context);
            }
            var groove = elapsed ?? Cycle(phase * 2, .52, .12);
            using var pivot = context.PushTransform(Matrix.CreateRotation(.19 + .56 * groove + .024 * Math.Sin(phase * 7)) *
                Matrix.CreateTranslation(200, 64));
            _arm.Draw(context);
        }
    }

    // The valley and viaduct keep their recorded vectors between frames. The viaduct
    // moves as a single visual, so its repeated arches are only recorded on invalidation.
    private sealed class RailLayers : Panel
    {
        private readonly TranslateTransform _offset = new();
        private readonly RailLayer _train;
        private double? _elapsed;
        private double _phase;

        internal RailLayers(Rail rail)
        {
            _train = new RailLayer(context => rail.DrawTrain(context, _elapsed, _phase));
            Children.Add(new RailLayer(rail.DrawViaduct) { RenderTransform = _offset });
            Children.Add(_train);
        }

        internal void SetFrame(double? elapsed, double phase)
        {
            _offset.X = Rail.ViaductOffset(phase);
            _elapsed = elapsed;
            _phase = phase;
            _train.InvalidateVisual();
        }

        private sealed class RailLayer(Action<DrawingContext> draw) : Control
        {
            public override void Render(DrawingContext context) => draw(context);
        }
    }

    private sealed class Rail : Scene
    {
        private readonly IBrush _steam = Glow(0xC6FAD2AA, 0x00FAD2AA);
        private readonly IBrush _lamp = Glow(0xE2FFE5AD, 0x00FFE5AD);
        private readonly DrawingGroup _valley = Layer(c =>
        {
            c.DrawEllipse(Glow(0x99F3AC7C, 0x00F3AC7C), null, new Point(193, 57), 35, 31);
            c.DrawEllipse(Gradient(0xFFFCE6AB, 0xFFFBC48A, 0xFFEE9869), null, new Point(193, 57), 15, 15);
            Fill(c, 0x996E616E, "M-6 123 L48 94 L75 103 L112 87 L138 97 L160 85 L185 89 L215 70 V152 H-6 Z");
            Fill(c, Gradient(0xFF606C72, 0xFF3D5961, 0xFF24464E, .6), "M-7 135 Q48 110 74 119 Q101 126 123 112 Q156 96 186 112 L214 103 V151 H-7 Z");
            Fill(c, 0xAD2B4752, "M77 150 Q106 134 132 136 Q151 140 172 129 Q186 124 211 125 V153 H77 Z");
            Line(c, 0x8BB7A893, 1.05, "M160 66 q9 -3 17 -2 M181 65 h14 M200 68 h13 M140 91 Q161 83 180 89");
        });

        private const int ArchWidth = 29;
        private readonly DrawingGroup _viaduct = Layer(c =>
        {
            var stone = Gradient(0xFFBE927B, 0xFF8A655F, 0xFF4A535C, .84);
            // One extra arch on either side keeps the wrap outside the viewport.
            for (var i = -1; i <= 8; i++)
            {
                using var offset = c.PushTransform(Matrix.CreateTranslation(i * ArchWidth, 0));
                Fill(c, stone, "M-.5 101 H29.5 V151 H25 V130 Q25 118 14.5 118 Q4 118 4 130 V151 H-.5 Z");
                Line(c, 0xD5F7C691, 1.4, "M0 101 H29 M0 107 H29 M1.8 128 Q2 115 14.5 114 Q27 115 27.2 128");
                Line(c, 0x917F596A, .85, "M0 111 H29 M8 105 V111 M27 131 v13");
            }
        });

        private readonly DrawingGroup _engine = Layer(c =>
        {
            Fill(c, 0xFF27424D, "M-36 0 V-15 H-30 V-23 H-13 V-18 H-8 V-13 H4 V-16 H7 V-23 H5 V-25 H14 V-21 H11 V-15 H16 Q19 -14 19 -8 H23 V-4 H19 L22 0 Z");
            Fill(c, 0xFF773E41, "M-38 -22 H-11 V-19 H-36 Z M-9 -4 H20 L25 0 H-38 V-4 Z M-74 -17 H-43 V-14 H-74 Z");
            Fill(c, Gradient(0xFF718179, 0xFF4D6666, 0xFF273F4C), "M-9 -15 H14 Q18 -14 18 -9 Q18 -5 14 -5 H-9 Z M-74 -14 H-44 V-3 H-74 Z");
            Fill(c, 0xFFF0BB76, "M-27 -17 H-18 V-10 H-27 Z M-70 -12 H-65 V-7 H-70 Z M-61 -12 H-56 V-7 H-61 Z M-52 -12 H-47 V-7 H-52 Z M17 -10 H22 V-7 H17 Z");
            Line(c, 0xFFAFA894, .95, "M-36 -19 H-15 M-8 -12 H12 M-5 -14 V-6 M8 -15 V-6 M15 -14 V-6 M-75 -3 H-43 L-36 -2 M-11 -7 H-29 M-73 -14 H-44");
        });

        private readonly DrawingGroup _wheel = Layer(c =>
        {
            c.DrawEllipse(ColorBrush(0xFF27313E), new ImmutablePen(0xFFBC8E76, .9), default, 3.6, 3.6);
            Line(c, 0xFCC2916E, .85, "M-2.6 0 H2.6 M0 -2.6 V2.6");
        });

        private static readonly double[] Axles = [-68, -49, -30, -15, 1, 14];

        public override void Draw(DrawingContext context, double? elapsed, double phase) => _valley.Draw(context);
        internal void DrawViaduct(DrawingContext context) => _viaduct.Draw(context);

        // Follow the engine. Fourteen spans travel past in eighteen wheel revolutions.
        internal static double ViaductOffset(double phase) => -ArchWidth * Fraction(phase / Math.Tau * 14);

        internal void DrawTrain(DrawingContext context, double? elapsed, double phase)
        {
            var x = 148 + 33 * (elapsed ?? .56) + 4.5 * Math.Sin(phase * 2);
            for (var index = 0; index < 6; index++)
            {
                var plume = Fraction(phase / Math.Tau * 11 + index / 6d);
                using var vapor = context.PushOpacity(FadeAtEnds(plume, .22) * (1 - .63 * plume));
                var center = new Point(x + 9 - plume * (32 + index % 2 * 4), 71 - plume * 30 + 2.5 * Math.Sin(phase * 4 + index));
                context.DrawEllipse(_steam, null, center, 4 + 8 * plume, 3 + 6 * plume);
            }
            context.DrawEllipse(_lamp, null, new Point(x + 24, 88), 11, 6);
            DrawAt(context, _engine, x, 96);
            foreach (var axle in Axles)
            {
                using var roll = context.PushTransform(Matrix.CreateRotation(phase * 18) * Matrix.CreateTranslation(x + axle, 97));
                _wheel.Draw(context);
            }
        }
    }

    private sealed class Ink : Scene
    {
        private readonly DrawingGroup _mountains = Layer(c =>
        {
            Fill(c, Gradient(0x00D6CBAB, 0xCDD4C7AA, 0xFFF5EAD3, .72), "M11 132 Q32 112 74 99 Q104 88 122 73 Q143 54 167 57 Q192 46 217 66 V152 H11 Z");
            c.DrawEllipse(Gradient(0xFFF49A77, 0xFFDC6B56, 0xFFBE4B47, .24), null, new Point(188, 51), 18, 18);
            Fill(c, 0x92767D77, "M53 131 L78 116 L95 105 L106 110 L121 88 L127 93 L142 77 L154 98 L168 87 L185 107 L197 89 L213 99 V151 H53 Z");
            Fill(c, Gradient(0xFF5D6766, 0xE4697069, 0x155B635A, .9),
                "M70 144 Q91 127 103 123 Q118 116 122 108 L130 94 L136 102 L143 91 L158 112 L166 109 L179 117 L193 97 L199 103 L214 81 V149 Z");
            Fill(c, Gradient(0xFF454E50, 0xC85D685E, 0x6E536659, .62), "M102 147 L120 136 L135 120 L143 131 L154 120 L168 133 L183 131 L199 115 L211 118 V151 H102 Z");
            Line(c, 0xB6F5E9D1, 1.05, "M130 94 l6 8 7 -11 8 11 M193 97 l6 6 13 -20 M158 123 l7 1 6 6 M116 129 l12 -6");
            Line(c, 0x85637262, .83, "M193 102 l-5 12 M143 98 l-6 13 m8 -6 l7 11 M148 130 l-9 8 M167 138 l9 -2 M200 130 l13 -10 M99 135 l14 -7");
        });

        private readonly DrawingGroup _mist = Layer(c =>
        {
            Fill(c, 0xB7F9EED4, "M82 124 Q123 128 147 120 Q172 114 194 122 Q207 125 219 121 L218 128 Q200 136 180 127 Q168 122 147 129 Q119 138 82 128 Z");
            Line(c, 0xCCE9DDC0, 1.15, "M114 134 Q128 133 146 134 M161 113 Q175 109 188 113 M173 142 Q194 143 210 137");
        });

        private readonly DrawingGroup _nearWing = Layer(c =>
        {
            Fill(c, Gradient(0xFFF7EED4, 0xFFE5DBC4, 0xFFB4B1A2, .8),
                "M2 3 Q3 -10 -5 -20 L-25 -37 Q-26 -34 -19 -24 L-30 -30 Q-32 -28 -21 -18 L-32 -21 Q-34 -18 -21 -13 L-29 -14 Q-29 -11 -17 -7 L-23 -7 Q-22 -3 -12 -3 Q-7 0 2 3 Z");
            Fill(c, 0xFF39444A, "M-5 -20 L-25 -37 Q-26 -34 -19 -24 L-30 -30 Q-32 -28 -21 -18 L-32 -21 Q-34 -18 -21 -13 L-29 -14 Q-29 -11 -17 -7 L-23 -7 Q-22 -3 -12 -3 Q-18 -14 -5 -20 Z");
            Line(c, 0x928C8F86, .72, "M-8 -20 Q-6 -12 -.5 -.5 M-11 -13 Q-10 -5 -4 -1 M-16 -19 l-5 -4 M-16 -15 l-7 -3");
        });

        private readonly DrawingGroup _farWing = Layer(c =>
        {
            Fill(c, Gradient(0xFFEEDEC3, 0xFFD4C8AB, 0xFF96998C), "M3 1 Q2 -13 -3 -22 L-11 -30 Q-13 -29 -9 -19 L-17 -25 Q-19 -23 -12 -15 L-21 -18 Q-22 -15 -13 -10 L-19 -11 Q-19 -7 -12 -5 Q-7 -1 3 1 Z");
            Fill(c, 0xFF535A59, "M-3 -22 L-11 -30 Q-13 -29 -9 -19 L-17 -25 Q-19 -23 -12 -15 L-21 -18 Q-22 -15 -13 -10 L-19 -11 Q-19 -7 -12 -5 Q-14 -14 -3 -22 Z");
        });

        private readonly DrawingGroup _crane = Layer(c =>
        {
            Line(c, 0xFF404A47, .9, "M-10 2 L-25 8 L-33 10 M-12 3 L-26 7 L-35 7 M-32 10 l-4 2 M-34 7 l-2 -1");
            Fill(c, Gradient(0xFFFFF6DA, 0xFFE9DCC0, 0xFFB4B29D, .5), "M-21 1 Q-14 3 -8 -1 Q-4 -5 4 -3 Q11 1 15 -2 Q18 -5 18 -8 Q20 -11 24 -9 Q28 -7 25 -4 Q20 -2 17 2 Q12 6 4 5 Q-2 11 -12 6 Z");
            Fill(c, 0xFF384246, "M-21 1 Q-15 2 -10 1 Q-12 4 -12 6 Z M18 -6 Q21 -3 25 -6 L25 -4 Q21 -3 18 -2 Z M25 -7 L34 -6 L25 -4 Z");
            Fill(c, 0xFFCE6555, "M19 -8 Q21 -12 24 -9 L24 -7 Z");
            Line(c, 0xA69F9B8B, .8, "M-7 3 Q1 4 5 1 M12 2 Q17 0 19 -5");
        });

        public override void Draw(DrawingContext context, double? elapsed, double phase)
        {
            _mountains.Draw(context);
            DrawAt(context, _mist, 13 * Math.Sin(phase * 3 + .8), 3.2 * Math.Sin(phase * 4));
            var flight = elapsed ?? .38;
            var x = 163 + flight * 5 + 7 * Math.Sin(phase * 3 + .12);
            var y = 77 - flight * 28 + 4.7 * Math.Sin(phase * 4);
            var flap = phase * 19;
            using var glide = context.PushTransform(Matrix.CreateRotation(-.055 + .09 * Math.Sin(phase * 4)) * Matrix.CreateTranslation(x, y));
            using (context.PushTransform(Matrix.CreateScale(.85, .14 + .68 * Math.Cos(flap + .47))))
            {
                _farWing.Draw(context);
            }
            _crane.Draw(context);
            using (context.PushTransform(Matrix.CreateScale(.98, .16 + .84 * Math.Cos(flap))))
            {
                _nearWing.Draw(context);
            }
        }
    }
}
