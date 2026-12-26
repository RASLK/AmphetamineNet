using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Rendering.SceneGraph;

namespace AmphetamineNet.Views;

/// <summary>Retained vectors in a 210 × 148 canvas shared by the header and theme previews.
/// The session supplies the deadline and phase independently, including when its clock is stopped.</summary>
internal sealed partial class ThemeLandscape : Decorator
{
    private static Aurora? _aurora;
    private static Ocean? _ocean;
    private static Sakura? _sakura;
    private static Dunes? _dunes;
    private static Cosmos? _cosmos;
    private static City? _city;
    private static Rain? _rain;
    private static Koi? _koi;
    private static Vinyl? _vinyl;
    private static Rail? _rail;
    private static Balloon? _balloon;
    private static Ink? _ink;
    private Scene? _scene;
    private RailLayers? _railLayers;
    private double? _elapsed;
    private double _phase;

    internal void SetTheme(string theme)
    {
        _scene = theme switch
        {
            "aurora" => _aurora ??= new Aurora(),
            "ocean" => _ocean ??= new Ocean(),
            "sakura" => _sakura ??= new Sakura(),
            "dunes" => _dunes ??= new Dunes(),
            "cosmos" => _cosmos ??= new Cosmos(),
            "city" => _city ??= new City(),
            "rain" => _rain ??= new Rain(),
            "koi" => _koi ??= new Koi(),
            "vinyl" => _vinyl ??= new Vinyl(),
            "rail" => _rail ??= new Rail(),
            "balloon" => _balloon ??= new Balloon(),
            "ink" => _ink ??= new Ink(),
            _ => null,
        };
        if (_scene is Rail rail && _railLayers is null)
        {
            _railLayers = new RailLayers(rail);
            Child = _railLayers;
        }
        if (_railLayers is not null)
        {
            _railLayers.IsVisible = _scene is Rail;
        }
        IsVisible = _scene is not null;
        InvalidateVisual();
    }

    internal void SetFrame(double? elapsed, double phase)
    {
        _elapsed = elapsed;
        _phase = phase;
        if (_scene is Rail)
        {
            _railLayers!.SetFrame(elapsed, phase);
        }
        else
        {
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context) => _scene?.Draw(context, _elapsed, _phase);

    private abstract class Scene
    {
        public abstract void Draw(DrawingContext context, double? elapsed, double phase);

        protected static double Cycle(double phase, double centre, double radius) => centre + radius * Math.Sin(phase);

        protected static double Fraction(double value) => value - Math.Floor(value);

        protected static double FadeAtEnds(double fraction, double edge)
        {
            var visibility = Math.Clamp(Math.Min(fraction, 1 - fraction) / edge, 0, 1);
            return visibility * visibility * (3 - 2 * visibility);
        }

        protected static IBrush Glow(uint center, uint edge) => new RadialGradientBrush
        {
            GradientStops =
            {
                new GradientStop(Color.FromUInt32(center), .16),
                new GradientStop(Color.FromUInt32(edge), 1),
            },
        }.ToImmutable();

        protected static DrawingGroup Layer(Action<DrawingContext> draw)
        {
            var group = new DrawingGroup();
            using var context = group.Open();
            draw(context);
            return group;
        }

        protected static void DrawAt(DrawingContext context, Drawing drawing, double x, double y)
        {
            using var translation = context.PushTransform(Matrix.CreateTranslation(x, y));
            drawing.Draw(context);
        }

        protected static IBrush ColorBrush(uint color) => new ImmutableSolidColorBrush(color);

        protected static IBrush Gradient(uint top, uint middle, uint bottom, double x = 0) => new LinearGradientBrush
        {
            StartPoint = RelativePoint.TopLeft,
            EndPoint = new RelativePoint(x, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.FromUInt32(top), 0),
                new GradientStop(Color.FromUInt32(middle), .52),
                new GradientStop(Color.FromUInt32(bottom), 1),
            },
        }.ToImmutable();

        protected static void Fill(DrawingContext context, uint color, string path) => Fill(context, ColorBrush(color), path);

        protected static void Fill(DrawingContext context, IBrush brush, string path) =>
            context.DrawGeometry(brush, null, StreamGeometry.Parse(path));

        protected static void Line(DrawingContext context, uint color, double width, string path) =>
            context.DrawGeometry(null, new ImmutablePen(color, width, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), StreamGeometry.Parse(path));
    }

    private sealed class Aurora : Scene
    {
        private readonly DrawingGroup _stars = Layer(c =>
        {
            Line(c, 0xC5C6E3FF, 1.25, "M69 25 h.3 M99 12 h.2 M119 26 h.2 M143 8 h.2 M168 23 h.2 M189 8 h.2 M203 18 h.2 M198 41 h.2 M182 53 h.2 M158 46 h.2 M91 49 h.2 M115 71 h.2");
            Line(c, 0x9DE0FFFF, .7, "M178 12 h5 m-2.5 -2.5 v5 M199 59 h4 m-2 -2 v4");
        });

        private readonly DrawingGroup _veil = Layer(c =>
        {
            Fill(c, Gradient(0x0038B9D2, 0x9E3FE8BB, 0xDE9FFFD1, 1),
                "M-14 3 C34 20 61 47 103 43 S143 13 171 19 S194 42 225 17 L225 47 C196 71 189 42 170 42 S138 74 105 68 S30 27 -14 24 Z");
            Fill(c, Gradient(0x001D94EA, 0x456F90EF, 0xA16BEDE6, .7),
                "M15 5 C69 33 115 26 148 7 Q166 -3 193 8 Q218 21 228 3 L229 27 Q212 35 191 20 Q171 7 151 20 Q105 51 15 13 Z");
            Line(c, 0xA6B4FFE1, 1.1, "M15 17 C47 28 72 56 105 56 S147 27 174 31 S196 57 220 34");
            Line(c, 0x7F99FFCA, .9, "M74 46 Q92 62 110 63 M130 54 Q148 37 164 37 M185 40 Q203 61 216 55");
        });

        private readonly DrawingGroup _curtains = Layer(c =>
        {
            Fill(c, Gradient(0x004FB4D7, 0x4967D7D1, 0xB78AEBE3, .6),
                "M73 40 C110 69 132 29 166 32 S206 62 225 31 L225 47 C204 75 182 44 165 44 S114 81 73 49 Z");
            Line(c, 0x849CFFF0, 1.15, "M92 57 Q115 66 138 48 Q161 33 175 43 Q190 49 201 58 M163 47 Q173 45 183 53");
        });

        private readonly DrawingGroup _ridge = Layer(c =>
        {
            Fill(c, 0xFF375779, "M-4 124 L41 106 L60 110 L90 95 L114 107 L148 86 L167 101 L193 79 L210 92 L213 150 H-4 Z");
            Fill(c, 0xE2B1DED9, "M121 102 L148 86 L167 101 L150 95 L145 101 L139 98 Z M167 101 L193 79 L210 92 L210 99 L194 88 L185 96 L184 91 Z M72 103 L90 95 L105 102 L89 100 Z");
            Fill(c, Gradient(0xFF223855, 0xFF172E46, 0xFF14223E, 1),
                "M-4 136 L42 125 L73 134 L110 118 L139 127 L169 109 L187 117 L211 103 L214 150 H-4 Z");
            Line(c, 0x7889B8C6, 1, "M117 123 L139 127 L169 109 L187 117 L211 103 M86 142 L122 136 L145 139 M160 132 L190 123 L204 123");
            Fill(c, 0xFF13243B, "M202 140 l-5 -2 4 -4 h-3 l4 -5 4 5 h-2 l4 4 -5 1 v8 h-2 Z M190 145 l-5 -2 3 -3 h-2 l4 -5 4 5 h-2 l3 3 -4 1 v4 h-2 Z");
        });

        public override void Draw(DrawingContext context, double? elapsed, double phase)
        {
            _stars.Draw(context);
            var height = 11 - 19 * (elapsed ?? .48) + 4.1 * Math.Sin(phase * 4);
            DrawAt(context, _veil, 7 * Math.Sin(phase * 3), height);
            DrawAt(context, _curtains, -4 * Math.Sin(phase * 5), height - 7 + 4 * Math.Sin(phase * 3 + .7));
            _ridge.Draw(context);
        }
    }

    private sealed class Ocean : Scene
    {
        private readonly DrawingGroup _horizon = Layer(c =>
        {
            Fill(c, 0x4091E4E6, "M-6 81 Q63 73 148 68 Q183 69 214 61 V89 H-6 Z");
            Line(c, 0x92D1FBED, 1.25, "M151 28 q5 -6 9 -1 q5 -5 9 -3 M181 37 q4 -4 7 0 q3 -4 7 -3 M188 19 q3 -4 6 -1 q3 -4 7 -3");
            Fill(c, Gradient(0xFF73C6CD, 0xFF338CA5, 0xFF246683), "M-5 86 Q64 81 110 81 T216 73 V150 H-5 Z");
            Line(c, 0xA7BEF6F0, 1, "M44 88 Q88 86 119 88 M150 82 Q182 79 207 80 M170 71 Q190 71 204 68");
        });

        private readonly DrawingGroup _boat = Layer(c =>
        {
            Fill(c, Gradient(0xFFFFF3C9, 0xFFFFDF9D, 0xFFF6AB76), "M0 -34 Q-3 -19 -15 -3 L-1 -6 Z");
            Fill(c, 0xFFFFFADE, "M2 -39 Q5 -21 15 -7 L2 -7 Z");
            Line(c, 0xB9FCB37B, .9, "M-11 -7 Q-5 -10 -3 -12 M3 -10 l8 -1");
            Line(c, 0xFF17384D, 1.35, "M.5 -34 V-.9");
            Fill(c, 0xFFE88E65, "M-15 -2 L13 -5 L8 1 Q2 5 -10 3 Z");
            Line(c, 0xE2FFEFC8, 1.1, "M-12 0 L9 -2 M-20 6 Q-12 5 -6 6 M-24 8 h12");
        });

        private readonly DrawingGroup _swell = Layer(c =>
        {
            Fill(c, 0xD4359FB0, "M-17 112 Q22 94 52 102 T110 107 Q134 95 160 102 T225 92 V160 H-17 Z");
            Line(c, 0xC3ADF0EB, 1.4, "M61 104 Q89 115 110 107 Q136 97 155 102 M164 105 Q192 108 213 98 M121 112 Q136 106 147 109 M181 109 Q194 108 201 104");
        });

        private readonly DrawingGroup _breakers = Layer(c =>
        {
            Fill(c, Gradient(0xFF258694, 0xFF206485, 0xFF174E72), "M-14 126 Q22 139 62 125 T137 127 Q155 133 175 120 C194 108 214 110 226 119 V160 H-14 Z");
            Line(c, 0xD2D1FFF5, 1.55, "M98 122 Q115 119 137 127 Q156 133 175 120 Q197 106 219 115 M178 123 Q195 115 209 117");
            Line(c, 0x773BBDCF, 1, "M107 137 Q128 132 140 136 T171 133 M162 144 Q182 135 205 136 M187 129 Q198 126 210 128");
        });

        public override void Draw(DrawingContext context, double? elapsed, double phase)
        {
            _horizon.Draw(context);
            var x = 189 - 21 * (elapsed ?? .43) + 5.5 * Math.Sin(phase * 3);
            var wave = 6 * phase;
            using (context.PushTransform(Matrix.CreateRotation(.12 * Math.Sin(wave)) *
                Matrix.CreateTranslation(x, 94 + 3.8 * Math.Sin(wave + .4))))
            {
                _boat.Draw(context);
            }
            DrawAt(context, _swell, 9 * Math.Sin(phase * 3), 4.5 * Math.Sin(phase * 5));
            DrawAt(context, _breakers, -7 * Math.Sin(phase * 3 + 1), 2.8 * Math.Sin(phase * 6));
        }
    }

    private sealed class Sakura : Scene
    {
        private readonly DrawingGroup _ground = Layer(c =>
        {
            Fill(c, 0x63FFDFDF, "M-6 139 Q31 130 52 115 Q84 87 126 104 Q141 111 173 98 T214 94 V151 H-6 Z");
            Fill(c, Gradient(0xB6C982A3, 0xFFD797AF, 0xFFD2A0B1), "M-5 134 Q61 111 105 122 Q152 135 212 111 V151 H-5 Z");
            Fill(c, 0xB6F5C2CF, "M-4 144 Q56 123 119 137 Q185 150 215 127 V152 H-4 Z");
            Line(c, 0xA1FFDEE1, 1.1, "M89 133 Q108 130 127 136 M141 140 Q175 141 196 132 M176 145 Q195 145 210 140");
        });

        private readonly DrawingGroup _branch = Layer(c =>
        {
            Fill(c, Gradient(0xFF724355, 0xFF4F2C46, 0xFF643B53, .8),
                "M213 89 Q204 60 196 50 Q188 43 172 38 Q161 33 149 31 L127 31 L113 23 L129 29 L151 28 Q165 28 180 33 L172 21 L163 16 L175 20 L186 35 Q197 39 205 47 L214 58 Z");
            Line(c, 0xFF64384E, 1.7, "M208 68 Q194 59 174 63 L158 68 M199 50 Q199 39 191 31 L188 17 M167 35 Q153 40 145 47 M177 38 Q178 48 170 53 M189 40 Q204 43 209 32");
            Line(c, 0xB6CC8F9B, 1, "M153 31 Q165 33 177 38 Q197 43 203 58 M207 64 l5 12 M193 42 Q191 37 188 35");
        });

        private readonly DrawingGroup _bloom = Layer(c =>
        {
            Fill(c, 0xFFFFCBD6, "M0 -2 C-7 -7 -1 -11 2 -8 C6 -11 10 -6 5 -2 C12 -3 13 4 7 6 C4 13 -2 9 -2 5 C-9 8 -11 1 -5 -1 Z");
            Line(c, 0xFFBB557C, .7, "M.8 .2 L1 -4 M1 .4 L4 -1 M1 .4 L5 3 M1 .4 L0 4 M1 .4 L-4 1");
            c.DrawEllipse(ColorBrush(0xFFFFEEB9), null, new Point(1, .4), 1, 1);
        });

        private readonly DrawingGroup _bud = Layer(c => Fill(c, 0xFFF092AE, "M-3 -1 Q0 -5 4 -3 Q6 2 1 4 Q-4 4 -3 -1 Z"));
        private readonly DrawingGroup _petal = Layer(c => Fill(c, 0xF5FFD9E2, "M-3,0 Q-3,-3 .7,-3.6 L1.6,-2 L3.2,-2.8 Q5,1.6 1.8,3 Q-1,2.4 -3,0 Z"));
        private readonly Point[] _flowers =
        [
            new(117, 24), new(130, 23), new(145, 30), new(157, 33), new(146, 47), new(163, 16),
            new(174, 22), new(185, 16), new(192, 34), new(206, 29), new(160, 65), new(181, 62), new(202, 53),
        ];

        public override void Draw(DrawingContext context, double? elapsed, double phase)
        {
            _ground.Draw(context);
            var open = elapsed ?? Cycle(phase * 2, .63, .22);
            var branchAngle = .052 * Math.Sin(phase * 4);
            using (context.PushTransform(Matrix.CreateTranslation(-210, -63) * Matrix.CreateRotation(branchAngle) *
                Matrix.CreateTranslation(210, 63)))
            {
                _branch.Draw(context);
                for (var index = 0; index < _flowers.Length; index++)
                {
                    var flower = _flowers[index];
                    var bloom = Math.Clamp(open * 1.7 + .28 - index * 7 % 13 / 16d, 0, 1);
                    var size = .51 + index % 4 * .11;
                    using var transform = context.PushTransform(Matrix.CreateScale(size, size) *
                        Matrix.CreateTranslation(flower.X, flower.Y));
                    if (bloom < 1)
                    {
                        using var bud = context.PushOpacity(1 - bloom);
                        _bud.Draw(context);
                    }
                    if (bloom > 0)
                    {
                        using var blossom = context.PushOpacity(bloom);
                        _bloom.Draw(context);
                    }
                }
            }
            for (var index = 0; index < 13; index++)
            {
                var fall = Fraction(index * .618 + phase / Math.Tau * (index % 2 + 3));
                var x = 139 + index * 31 % 74 - fall * (28 + 22 * open) + 8 * Math.Sin(phase * 4 + index);
                var y = 44 + fall * 113;
                using var opacity = context.PushOpacity(FadeAtEnds(fall, .12));
                using var transform = context.PushTransform(Matrix.CreateRotation(phase * 4 + index) * Matrix.CreateTranslation(x, y));
                _petal.Draw(context);
            }
        }
    }

    private sealed class Dunes : Scene
    {
        private readonly DrawingGroup _sun = Layer(c =>
        {
            c.DrawEllipse(Glow(0xB2FFDE9C, 0x00FFDD99), null, default, 36, 36);
            c.DrawEllipse(Gradient(0xFFFFF6C8, 0xFFFFD086, 0xFFEB8A57), null, default, 22, 22);
            Line(c, 0xA9FFF1CF, .8, "M-15 4 H15 M-13 9 H13 M-9 14 H9");
        });

        private readonly DrawingGroup _terrain = Layer(c =>
        {
            Fill(c, 0xFFB97458, "M-4 125 Q48 99 84 107 Q130 108 159 84 Q189 68 213 91 V150 H-4 Z");
            Fill(c, Gradient(0xFFF4BB7F, 0xFFD68A58, 0xFFB66643, .6), "M-4 135 Q45 114 87 126 Q118 127 149 107 Q182 86 213 92 Q188 102 172 118 L151 150 H-4 Z");
            Fill(c, Gradient(0xFFE79E64, 0xFFBC674A, 0xFF994B3B, .7), "M-4 132 Q49 97 89 114 Q131 128 157 125 Q181 123 213 108 V150 H-4 Z");
            Fill(c, 0xEDEEAB74, "M75 150 Q102 140 131 138 Q174 135 213 115 V150 Z");
            Line(c, 0x95FFF0B7, 1.25, "M131 120 Q160 99 184 96 Q197 93 208 94 M163 132 Q185 129 208 116 M183 136 Q198 131 211 123");
            Line(c, 0x82A6533C, .85, "M117 147 Q139 141 155 141 M164 141 Q187 137 210 127 M157 146 Q180 144 205 136");
        });

        private readonly DrawingGroup _sand = Layer(c => Line(c, 0x9BFFE9B6, .9,
            "M86 89 q14 -3 27 -3 M126 78 q10 -1 23 -1 M155 76 h6 M95 96 h14 M167 102 l11 -3 M181 98 h5 M114 113 q9 -1 18 -4 M189 62 h12 M137 121 q14 -5 25 -4 M173 126 q10 -1 20 -6 M198 119 h6"));

        private readonly DrawingGroup _trunk = Layer(c =>
        {
            Fill(c, 0x95672E33, "M130 112 Q147 106 165 108 Q151 109 141 113 Z");
            Fill(c, Gradient(0xFF653939, 0xFF703934, 0xFF8F4C37, .88),
                "M131 111 Q147 85 146 55 L149 54 Q151 82 140 112 Q135 114 131 111 Z");
            Line(c, 0xD6E29358, 1.15, "M140 111 Q151 82 149 59 M140 103 l-4 -1 M142 96 l-3 -1 M144 89 l-3 -1 M146 81 l-3 -1 M147 74 l-2 -1");
            Fill(c, 0xFF874633, "M133 112 L124 103 L134 109 L134 105 L137 111 Q146 102 151 104 L141 112 Z");
        });

        private readonly DrawingGroup _canopy = Layer(c =>
        {
            Fill(c, 0xFF703838, "M0 1 Q-12 -20 -30 -4 Q-23 -7 -17 -5 L-19 -3 L-11 -4 L-12 -2 Z " +
                "M-1 0 Q7 -20 25 -16 Q18 -14 14 -10 L12 -11 L8 -6 L8 -9 Z " +
                "M0 1 Q-6 -19 -19 -19 Q-11 -14 -10 -10 L-9 -12 L-6 -5 L-6 -8 Z");
            Fill(c, 0xFF503539, "M0 -1 Q-24 -6 -24 16 Q-20 8 -14 7 L-14 5 L-9 5 L-8 3 L0 2 Z " +
                "M-1 1 Q20 -16 32 7 L23 2 L23 4 L17 1 L17 3 L10 0 L11 2 L-1 2 Z " +
                "M0 -1 Q18 0 15 21 L12 14 L11 15 L9 10 L8 12 L4 5 L1 4 Z M0 -1 Q-13 6 -9 19 L-6 13 L-5 14 L-4 9 L-3 10 L1 2 Z");
            Line(c, 0xE2F8C275, .9, "M0 0 Q19 -14 31 6 M3 -1 Q18 3 15 20 M-22 12 Q-17 1 -3 0");
        });

        public override void Draw(DrawingContext context, double? elapsed, double phase)
        {
            var y = 40 + 45 * (elapsed ?? .31) + 2.7 * Math.Sin(phase * 4);
            DrawAt(context, _sun, 183, y);
            _terrain.Draw(context);
            _trunk.Draw(context);
            using (context.PushTransform(Matrix.CreateRotation(.09 * Math.Sin(phase * 6) + .04 * Math.Sin(phase * 11)) *
                       Matrix.CreateTranslation(147, 56)))
            {
                _canopy.Draw(context);
            }
            DrawAt(context, _sand, 15 * Math.Sin(phase * 4), 2.5 * Math.Sin(phase * 5));
        }
    }

    private sealed class Cosmos : Scene
    {
        private readonly IBrush _starlight = ColorBrush(0xFBE5D4FF);
        private readonly IBrush _moonlight = Gradient(0xFFF3D1FB, 0xFFD98DCA, 0xFFA770BF, 1);
        private readonly DrawingGroup _nebula = Layer(c =>
        {
            Fill(c, Gradient(0x104A52B5, 0x5E9264C9, 0x128970D5, .45),
                "M-7 130 Q51 125 82 96 Q121 61 167 72 Q190 76 213 56 L215 111 Q183 124 146 110 Q103 101 66 138 Q43 155 -7 153 Z");
            Fill(c, 0x37667CD7, "M0 141 Q59 146 99 111 Q121 94 168 107 Q194 115 215 95 V151 H0 Z");
            Line(c, 0xBCDFB6FF, .9, "M112 4 h.2 M142 18 h.2 M172 24 h.2 M192 8 h.2 M180 91 h.2 M201 104 h.2 M145 119 h.2 M156 137 h.2 M86 102 h.2 M103 130 h.2 M189 129 h.2");
            Line(c, 0x45E5BCF5, .8, "M153 121 L167 131 L182 122 L204 128 M158 136 l9 -5");
        });

        private readonly DrawingGroup _planet = Layer(c =>
        {
            Line(c, 0x81E7B8FB, 1.3, "M-34 11 C-34 2 26 -20 34 -13 M-37 14 C-37 4 30 -22 37 -13");
            c.DrawEllipse(Gradient(0xFFF1B6DC, 0xFFAA76C4, 0xFF563C92, .6), null, default, 21, 21);
            Line(c, 0x69FFE2EE, 1.4, "M-18 -9 Q-5 -9 7 -17 M-20 -2 Q-13 -2 -5 -6 M-19 6 Q0 6 19 -8 M-13 15 Q9 12 20 3");
            Line(c, 0x837851A2, 2.3, "M-14 13 Q11 9 20 -1 M-3 19 Q10 15 14 12");
            Line(c, 0xD2F6C9F0, 2.15, "M-34 11 C-39 21 38 -3 34 -13 M-35 15 C-35 23 43 -5 37 -13");
            Line(c, 0xA2A9A3FF, .8, "M-30 20 C-18 20 24 6 35 -7");
        });

        public override void Draw(DrawingContext context, double? elapsed, double phase)
        {
            _nebula.Draw(context);
            for (var i = 0; i < 13; i++)
            {
                var amount = .22 + .83 * (.5 + .5 * Math.Sin(phase * (5 + i % 3) + i * 5.3));
                var centre = new Point(91 + i * 29 % 119, 8 + i * 47 % 134);
                context.DrawEllipse(_starlight, null, centre, amount, amount);
                if (i % 5 == 0)
                {
                    context.DrawEllipse(_starlight, null, centre, amount * 3, .44);
                    context.DrawEllipse(_starlight, null, centre, .44, amount * 3);
                }
            }
            // The planet rises as the timer runs down, in both the panel and the tray.
            var orbit = 1 - (elapsed ?? .46);
            var x = 174 - 3 * orbit + 3 * Math.Sin(phase * 3);
            var y = 34 + 36 * orbit + 3 * Math.Cos(phase * 4);
            var moon = phase * 4 + .42;
            context.DrawEllipse(_moonlight, null, new Point(x + 24 * Math.Cos(moon), y + 31 * Math.Sin(moon)), 3.5, 3.5);
            using var tilt = context.PushTransform(Matrix.CreateScale(.89, .89) *
                Matrix.CreateRotation(.14 * Math.Sin(phase * 3)) * Matrix.CreateTranslation(x, y));
            _planet.Draw(context);
        }
    }

    private sealed class City : Scene
    {
        private static readonly IImmutableBrush[] AmberWindows = WindowShades(0xFFFBD08A);
        private static readonly IImmutableBrush[] RoseWindows = WindowShades(0xFFF0A16D);
        private readonly IBrush _headlight = ColorBrush(0xFFFFE3AB);
        private readonly IBrush _taillight = ColorBrush(0xFFE59180);
        private readonly IBrush _headlightGlow = Glow(0xA2FFCC77, 0x00FFCC77);
        private readonly DrawingGroup _buildings = Layer(c =>
        {
            Fill(c, 0x8B6A8296, "M-4 121 L53 112 V100 H71 V91 H89 V110 H104 V78 H118 V102 H126 V84 H146 V99 H151 V67 H166 V105 H176 V73 H190 V87 H198 V76 H213 V150 H-4 Z");
            Fill(c, Gradient(0xFF3F5C75, 0xFF2E4660, 0xFF172538, .7),
                "M48 150 V116 H63 V110 H73 V117 H85 V98 H103 V117 H117 V91 H136 V104 H147 V80 H151 V74 H157 V69 H165 V74 H173 V79 H177 V118 H186 V62 H190 V53 H196 V47 H202 V53 H207 V62 H212 V150 Z");
            Fill(c, 0xCC233345, "M45 150 V130 H66 V141 H79 V131 H98 V126 H112 V123 H123 V134 H139 V122 H148 V130 H166 V116 H182 V128 H192 V120 H212 V152 Z");
            Line(c, 0x9194ABBC, .85, "M151 104 V80 L157 77 H165 M158 69 V57 M188 114 V64 L197 59 H209 M200 47 V31 M118 108 V92 H133 M86 113 V99 H100");
            Line(c, 0x849C8394, .9, "M16 143 Q57 134 88 143 M101 142 Q138 143 154 139 M167 141 L198 134 H210");
        });

        private static readonly (int X, int Y, int Columns, int Floors)[] Buildings =
        [
            (89, 104, 3, 5), (121, 97, 3, 6), (153, 85, 4, 9), (190, 67, 4, 11),
        ];

        public override void Draw(DrawingContext context, double? elapsed, double phase)
        {
            _buildings.Draw(context);
            context.Custom(new WindowLights(elapsed ?? .62, phase));
            for (var car = 0; car < 4; car++)
            {
                var traffic = Fraction(phase / Math.Tau * (car % 2 + 4) + car * .39);
                var outbound = car % 2 == 0;
                var x = outbound ? 106 + 111 * traffic : 218 - 101 * traffic;
                var y = outbound ? 139 - traffic * 10 : 130 + traffic * 9;
                var lamp = outbound ? _headlight : _taillight;
                using var fade = context.PushOpacity(FadeAtEnds(traffic, .17));
                context.DrawEllipse(_headlightGlow, null, new Point(x, y), 9, 3.7);
                context.DrawRectangle(lamp, null, new Rect(x - 3.5, y - .6, 7, 1.2));
            }
            using var beacon = context.PushOpacity(.35 + .65 * (.5 + .5 * Math.Sin(phase * 8)));
            context.DrawEllipse(_taillight, null, new Point(200, 31), 1.35, 1.35);
        }

        private sealed class WindowLights(double evening, double phase) : ICustomDrawOperation
        {
            public Rect Bounds => new(89, 67, 119, 49);
            public bool HitTest(Point point) => false;
            public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
            public void Dispose() { }

            public void Render(ImmediateDrawingContext context)
            {
                for (var b = 0; b < Buildings.Length; b++)
                {
                    var (x, y, columns, floors) = Buildings[b];
                    for (var row = 0; row < floors; row++)
                    {
                        for (var column = 0; column < columns; column++)
                        {
                            var number = row * 11 + column * 23 + b * 17;
                            var threshold = .20 + .61 * evening;
                            if (number % 5 == 0)
                            {
                                threshold += .29 * Math.Sin(phase * (4 + b % 2) + column + row * .43);
                            }
                            var intensity = Math.Clamp((threshold - number * 13 % 47 / 47d) * 4 + .3, 0, 1);
                            var shades = number % 3 == 0 ? RoseWindows : AmberWindows;
                            var shade = shades[(int)Math.Round(intensity * (shades.Length - 1))];
                            context.DrawRectangle(shade, null, new Rect(x + column * 5, y + row * 4.65, 2.3, 1.75));
                        }
                    }
                }
            }
        }

        private static IImmutableBrush[] WindowShades(uint warm)
        {
            const uint dim = 0xB6587182;
            const int levels = 16;
            var shades = new IImmutableBrush[levels];
            for (var index = 0; index < shades.Length; index++)
            {
                uint Blend(int shift)
                {
                    var start = (int)(dim >> shift & 255);
                    var end = (int)(warm >> shift & 255);
                    return (uint)(start + (end - start) * index / (levels - 1)) << shift;
                }
                shades[index] = new ImmutableSolidColorBrush(Blend(24) | Blend(16) | Blend(8) | Blend(0));
            }
            return shades;
        }
    }
}
