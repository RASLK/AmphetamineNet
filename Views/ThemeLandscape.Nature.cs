using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace AmphetamineNet.Views;

internal sealed partial class ThemeLandscape
{
    private sealed class Rain : Scene
    {
        private readonly IPen _droplet = new ImmutablePen(0xB8BAE3F7, 1.1, lineCap: PenLineCap.Round);
        private readonly IPen _fineRain = new ImmutablePen(0x71B3D8EA, .75, lineCap: PenLineCap.Round);
        private readonly IPen _ripple = new ImmutablePen(0xB7B3DFE8, .9);
        private readonly IBrush _puddleGlow = Glow(0x7CEBCC8D, 0x00EBCC8D);
        private readonly DrawingGroup _street = Layer(c =>
        {
            Fill(c, Gradient(0x7952728A, 0x991A314D, 0xFF173349, .65),
                "M-8 126 Q34 112 83 105 Q114 100 143 91 Q185 84 219 93 V151 H-8 Z");
            Fill(c, 0xA91C3A4F, "M72 105 L89 100 V91 H99 V94 H115 V82 H126 V89 H144 V76 H154 V82 H167 V92 H183 V74 H194 V84 H207 V79 H212 V113 Q170 102 137 108 Z");
            Fill(c, Gradient(0xFF344A63, 0xFF416583, 0xFF243E58, 1),
                "M-8 128 Q30 117 67 117 Q118 108 163 106 Q191 105 213 99 V152 H-8 Z");
            Fill(c, 0xAF537897, "M79 132 Q130 116 153 126 Q175 131 212 113 V124 Q202 130 188 130 Q165 130 151 137 Q122 146 79 141 Z");
            Line(c, 0x7393C0DA, 1, "M86 126 q24 -5 42 -6 M113 136 q23 0 42 -4 M150 119 q27 -3 47 -10 M166 144 q25 -7 40 -8");
            Line(c, 0xCFAECFDC, .8, "M148 87 h3 M148 91 h3 M187 84 h3 M190 89 h3 M198 93 h4 M117 91 h4");
        });

        private readonly DrawingGroup _umbrella = Layer(c =>
        {
            Line(c, 0xEA182A3B, 2.8, "M0 -19 V22 Q0 32 7 28 Q10 26 9 23");
            Line(c, 0xA9E9F0ED, .85, "M-.45 -11 V21 Q-.3 28 4 28");
            Fill(c, Gradient(0xFFFFE498, 0xFFFFC757, 0xFFE0A251, .35),
                "M-29 1 Q-26 -21 -7 -28 Q-1 -31 5 -29 Q25 -27 33 -3 Q27 -6 22 0 Q13 -4 5 4 Q-4 -1 -14 5 Q-21 0 -29 1 Z");
            Fill(c, 0xA8FFE6A5, "M-29 1 Q-23 -21 -7 -28 Q-16 -23 -14 5 Q-21 0 -29 1 Z M5 4 Q16 -13 5 -29 Q25 -25 33 -3 Q27 -6 22 0 Q13 -4 5 4 Z");
            Fill(c, 0xC6D99547, "M-29 1 Q-21 0 -14 5 Q-4 -1 5 4 Q13 -4 22 0 Q27 -6 33 -3 L31 1 Q28 0 22 3 Q12 0 6 7 Q-4 3 -14 8 Q-22 3 -29 4 Z");
            Line(c, 0xA58C6244, 1.1, "M0 -30 Q-12 -20 -14 5 M0 -30 Q10 -16 5 4 M3 -31 Q19 -22 22 0");
            Line(c, 0xFCFFF0BF, 1.4, "M-26 -2 Q-25 -14 -14 -23 M-12 -24 l4 -2 M2 -30 l.5 -4");
        });

        public override void Draw(DrawingContext context, double? elapsed, double phase)
        {
            _street.Draw(context);
            var amount = elapsed ?? .45;
            var x = 173 - 8 * amount + 5.2 * Math.Sin(phase * 3);
            var y = 71 + 8 * amount + 2.6 * Math.Sin(phase * 5);
            context.DrawEllipse(_puddleGlow, null, new Point(x - 1, 126), 35, 10);
            for (var index = 0; index < 5; index++)
            {
                var wave = Fraction(phase / Math.Tau * (12 + index % 3) + index * .37);
                var centre = new Point(119 + index * 19, 118 + index * 7 % 24);
                using var opacity = context.PushOpacity(FadeAtEnds(wave, .18) * (1 - .63 * wave));
                var radius = 3 + (15 + amount * 7) * wave;
                context.DrawEllipse(null, _ripple, centre, radius, radius * .26);
            }
            for (var index = 0; index < 24; index++)
            {
                var travel = Fraction(phase / Math.Tau * (10 + index % 4) + index * .618);
                var dropX = 77 + index * 41 % 147 - travel * 30;
                var dropY = 3 + travel * (119 + index % 3 * 11);
                var length = 6 + index % 4 * 3;
                using var opacity = context.PushOpacity(FadeAtEnds(travel, .13));
                context.DrawLine(index % 3 == 0 ? _droplet : _fineRain,
                    new Point(dropX, dropY), new Point(dropX - length * .31, dropY + length));
            }
            using var sway = context.PushTransform(Matrix.CreateScale(.94, .94) *
                Matrix.CreateRotation(.145 * Math.Sin(phase * 4 + .25)) * Matrix.CreateTranslation(x, y));
            _umbrella.Draw(context);
        }
    }

    private sealed class Koi : Scene
    {
        private readonly IBrush _wake = Glow(0x62CCF8DB, 0x00CCF8DB);
        private readonly IPen _waterLine = new ImmutablePen(0xA6D8FADC, 1.05, lineCap: PenLineCap.Round);
        private readonly DrawingGroup _pond = Layer(c =>
        {
            Fill(c, Gradient(0x244D9A88, 0xFF328778, 0xFF1E665F, .9), "M-5 120 Q72 102 107 83 Q152 60 214 63 V151 H-5 Z");
            Fill(c, 0x7E71B9A0, "M59 137 Q69 119 117 113 Q160 109 211 71 V94 Q170 126 116 126 Q75 127 72 140 Z");
            Fill(c, 0x6265C1A3, "M101 146 Q117 137 151 139 Q186 138 218 112 V127 Q187 147 150 149 Z");
            Line(c, 0xAADAF5DA, 1.15, "M108 101 Q135 88 162 89 M174 85 Q194 77 207 68 M105 129 Q142 123 159 124 M168 121 Q203 112 216 99 M155 144 Q182 142 201 131");
        });

        private readonly DrawingGroup _lily = Layer(c =>
        {
            Fill(c, 0x96415956, "M-15 3 Q-19 -5 -3 -12 Q13 -14 18 -4 L6 -2 L16 4 Q11 9 -3 12 Q-12 12 -15 3 Z");
            Fill(c, Gradient(0xFFC1D79D, 0xFF72AC7D, 0xFF40946F, .9),
                "M-16 0 Q-18 -9 -4 -13 Q10 -15 17 -8 L4 -3 L15 1 Q12 7 -3 9 Q-13 9 -16 0 Z");
            Line(c, 0xA1E2EDAF, .75, "M-12 2 Q-8 4 4 -3 L-6 -8 M-1 5 L4 -3 M-15 -1 Q-16 -7 -7 -11");
        });

        private readonly DrawingGroup _flower = Layer(c =>
        {
            Fill(c, 0xFFDC8E8B, "M0 5 Q-7 4 -11 -4 Q-3 -4 1 1 Q3 -6 11 -7 Q10 3 2 6 Z");
            Fill(c, 0xFFFFC9AD, "M0 4 Q-5 1 -4 -7 Q0 -11 1 -13 Q5 -8 6 -4 Q5 1 1 5 Z");
            Fill(c, 0xFFFFE7BB, "M-4 5 Q-5 1 -7 -2 Q-2 -2 1 3 Q4 -2 8 -2 Q7 3 4 5 Z");
            c.DrawEllipse(ColorBrush(0xFFF9C477), null, new Point(1, 2), 1.9, 1.25);
        });

        private readonly DrawingGroup _tail = Layer(c =>
        {
            Fill(c, Gradient(0xFFFFD1AF, 0xEEFFEEE0, 0xA8E9AC86), "M0 0 Q-7 -1 -13 -10 Q-20 -6 -21 -2 Q-14 -1 -13 1 Q-15 5 -21 8 Q-12 11 0 2 Z");
            Line(c, 0xC3D98268, .75, "M-2 1 Q-11 -.5 -18 -6 M-4 1 Q-13 4 -17 7");
        });

        private readonly DrawingGroup _red = MakeFish(0xFFE7604E, 0xFFB63F39);
        private readonly DrawingGroup _gold = MakeFish(0xFFEF855C, 0xFFC95545);

        public override void Draw(DrawingContext context, double? elapsed, double phase)
        {
            _pond.Draw(context);
            var distance = elapsed ?? .44;
            for (var index = 0; index < 3; index++)
            {
                var ripple = Fraction(phase / Math.Tau * 6 + index * .33);
                using var opacity = context.PushOpacity(FadeAtEnds(ripple, .26) * .63);
                context.DrawEllipse(null, _waterLine, new Point(184, 114), 9 + ripple * 34, 3 + ripple * 13);
            }
            DrawFish(context, _red, 2 * phase + .11 + 1.5 * distance, phase * 14, new Point(171, 106), new Size(20, 15), 1.02, 1);
            DrawFish(context, _gold, -2 * phase + 1.3 + .9 * distance, phase * 14 + 2.3, new Point(147, 90), new Size(25, 13), .85, -1);
            DrawAt(context, _lily, 193, 72 + 2 * Math.Sin(phase * 4));
            DrawAt(context, _flower, 193, 70 + 2 * Math.Sin(phase * 4));
            DrawAt(context, _lily, 106, 138 + 1.8 * Math.Sin(phase * 3));
        }

        private void DrawFish(DrawingContext context, DrawingGroup fish, double orbit, double stroke,
            Point centre, Size radii, double size, double direction)
        {
            var x = centre.X + radii.Width * Math.Cos(orbit);
            var y = centre.Y + radii.Height * Math.Sin(orbit);
            var angle = Math.Atan2(direction * radii.Height * Math.Cos(orbit), -direction * radii.Width * Math.Sin(orbit));
            context.DrawEllipse(_wake, null, new Point(x, y + 3), 27 * size, 11 * size);
            using var heading = context.PushTransform(Matrix.CreateScale(size, size) * Matrix.CreateRotation(angle) * Matrix.CreateTranslation(x, y));
            using (context.PushTransform(Matrix.CreateRotation(.38 * Math.Sin(stroke)) * Matrix.CreateTranslation(-15, 0)))
            {
                _tail.Draw(context);
            }
            fish.Draw(context);
        }

        private static DrawingGroup MakeFish(uint mask, uint outline) => Layer(c =>
        {
            Fill(c, 0xC8F6C9A6, "M4 -4 Q-2 -13 -9 -13 Q-9 -6 -4 -2 Z M4 4 Q-2 13 -9 13 Q-9 5 -4 2 Z");
            Fill(c, Gradient(0xFFFFF6E2, 0xFFFFE8C3, 0xFFE6A887, .2),
                "M-17 0 Q-14 -2 -10 -5 Q-3 -8 4 -8 Q14 -8 20 -3 Q23 0 20 3 Q13 9 3 8 Q-7 7 -11 4 Z");
            Fill(c, mask, "M18 -4 Q20 -2 21 0 Q18 6 12 6 Q7 4 11 1 Q14 1 13 -3 Q14 -5 18 -4 Z M7 -8 Q11 -7 12 -6 Q9 -5 7 -2 Q7 0 2 0 Q-1 0 -3 4 Q-7 3 -7 0 Q-7 -6 0 -7 Z M-13 3 Q-15 2 -17 0 L-12 -4 Q-7 -2 -8 3 Q-11 5 -13 3 Z");
            Line(c, outline, .75, "M13 -3 Q10 0 12 3 M-4 -3 l3 1 m-3 5 l3 -1 m-8 1 l2 -1");
            Line(c, 0xD6FFF8E7, .85, "M-9 -4 Q-3 -7 4 -6 M2 4 q3 0 6 -2 M17 -3 q4 1 4 3 q-1 2 -3 2");
            c.DrawEllipse(ColorBrush(0xFF373843), null, new Point(17, -2.2), .91, .94);
            c.DrawEllipse(ColorBrush(0xFF373843), null, new Point(17, 2.6), .82, .83);
        });
    }

    private sealed class Balloon : Scene
    {
        private readonly DrawingGroup _farClouds = Layer(c =>
        {
            Fill(c, Gradient(0xD7E4F6F9, 0x9CC2E5F0, 0x5886BDE3, .7), "M61 111 Q71 100 86 103 Q94 91 108 96 Q119 81 135 91 Q146 89 151 99 Q174 94 185 106 Q207 100 219 110 V126 H61 Z");
            Line(c, 0xB5DFF3F5, 1.2, "M156 28 q10 -1 14 2 q13 -2 21 3 M171 20 q8 -1 16 1 M185 88 q10 -3 15 0 h16");
        });

        private readonly DrawingGroup _cloudDeck = Layer(c =>
        {
            Fill(c, Gradient(0xFFEBF9F4, 0xFFCBEAF1, 0xFF7AB6E0, .4),
                "M-19 150 Q16 139 40 136 Q65 137 74 126 Q85 122 95 126 Q103 108 123 112 Q135 117 139 125 Q153 112 169 118 Q175 106 192 108 Q208 105 222 120 V153 H-19 Z");
            Fill(c, 0x9C91C4E4, "M-7 148 Q57 140 74 143 Q106 134 125 142 Q149 145 171 130 Q185 121 220 130 V153 H-7 Z");
            Line(c, 0xDBF5FFF7, 1.15, "M103 123 Q113 114 126 117 M145 124 Q152 119 165 121 M177 116 Q186 110 196 112 M197 124 q11 -1 18 2");
        });

        private readonly DrawingGroup _envelope = Layer(c =>
        {
            Fill(c, Gradient(0xFFFFB392, 0xFFE97565, 0xFFAE4756, .65),
                "M-26 -18 Q-24 -35 0 -36 Q22 -36 28 -23 Q33 -8 21 6 Q14 15 7 18 H-6 Q-21 12 -27 -1 Q-29 -11 -26 -18 Z");
            Fill(c, Gradient(0xFFFFE1A8, 0xFFFFBA86, 0xFFF28367),
                "M-7 -35 Q-21 -31 -23 -19 Q-24 -8 -17 2 Q-12 12 -6 18 H-2 Q-14 3 -15 -10 Q-18 -27 -7 -35 Z M7 -35 Q21 -30 20 -13 Q18 2 6 18 H2 Q10 2 10 -12 Q12 -27 7 -35 Z");
            Fill(c, 0x86F8BAA8, "M-3 -36 Q3 -35 3 -25 Q7 -3 0 18 Q-7 -4 -5 -23 Q-5 -32 -3 -36 Z");
            Line(c, 0xBA9C4B53, .85, "M-8 -35 Q-22 -28 -21 -15 Q-20 1 -6 18 M6 -35 Q17 -28 15 -12 Q12 6 5 18 M-25 -8 Q-1 -2 28 -9");
            Fill(c, 0xFFAB5B5B, "M-7 17 H7 L5 21 H-5 Z");
            Line(c, 0xFFE8B688, 1.05, "M-5 20 l-4 10 M5 20 l4 10 M0 20 v9");
            Fill(c, Gradient(0xFFEBBC86, 0xFFC98061, 0xFF8C534A), "M-9 29 H10 L7 38 H-6 Z");
            Line(c, 0xE2FFE1A8, 1, "M-7 32 H8 M-6 34 H8 M-4 32 v4 M1 32 v5 M5 32 v4");
            Line(c, 0xE2FFE8D1, 1.65, "M-24 -17 Q-20 -29 -9 -32 M-24 -13 l.3 2");
        });

        public override void Draw(DrawingContext context, double? elapsed, double phase)
        {
            DrawAt(context, _farClouds, 14 * Math.Sin(phase * 3 + .16), 1.3 * Math.Sin(phase * 4));
            var height = 72 - 30 * (elapsed ?? .48) + 6.4 * Math.Sin(phase * 4);
            var x = 173 + 6.4 * Math.Sin(phase * 3 + .44);
            using (context.PushTransform(Matrix.CreateScale(.94, .94) *
                Matrix.CreateRotation(.13 * Math.Sin(phase * 4 - .28)) * Matrix.CreateTranslation(x, height)))
            {
                _envelope.Draw(context);
            }
            DrawAt(context, _cloudDeck, 11 * Math.Sin(phase * 4 + .7), 3 * Math.Sin(phase * 5));
        }
    }
}
