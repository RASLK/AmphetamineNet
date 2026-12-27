using Avalonia;
using Avalonia.Media;

namespace AmphetamineNet.Views;

internal sealed partial class OptionArt
{
    private static readonly Rect SceneBounds = new(0, 0, 30, 17);
    private static readonly RoundedRect SceneClip = new(SceneBounds, 1.6);
    private static readonly Matrix SceneMount = Matrix.CreateScale(0.98, 0.95) * Matrix.CreateTranslation(7.3, 9.2);
    private static readonly IBrush Petal = Ink(0xFFE67EAC);
    private static readonly IBrush WindowLight = Ink(0xFFFFD289);
    private static readonly IBrush Lantern = Ink(0xFFFFE7A8);
    private static readonly IPen Puddle = Stroke(0xA9A8D9EE, 0.63);
    private static readonly StreamGeometry FallingPetal = StreamGeometry.Parse("M-1.6,0 Q-1,-1.2 -0.02,-0.65 Q0.9,-1.42 1.5,-0.25 Q1.1,0.67 -0.1,0.95 Q-1,0.74 -1.6,0 Z");
    private static readonly Point[] Petals = [new(10.4, 8.5), new(15.1, 12.9), new(19.2, 7.5), new(23.6, 12.1), new(26.5, 5.2)];
    private static readonly Point[] Windows = [new(4.5, 9.5), new(8.7, 12.8), new(11.9, 7.5), new(13.9, 11), new(18.9, 5.5), new(21.3, 8.9), new(18.9, 12.9), new(26.1, 11.6)];
    private static readonly Point[] Fireflies = [new(8.5, 13), new(13.7, 11.5), new(18.4, 13.5), new(23, 10.1), new(26.9, 13.7)];
    private Scene Landscape => Scenes[_theme] ??= PaintScene(_theme);

    private void DrawScene(DrawingContext context)
    {
        var scene = Landscape;
        using var mount = context.PushTransform(SceneMount);
        using var clip = context.PushClip(SceneClip);
        scene.Back.Draw(context);
        DrawSceneMotion(context, scene);
        scene.Front.Draw(context);
        if (_theme == Light)
        {
            DrawPose(context, scene.Detail, new Point(15, 7.3), 4.5 * _phase * _hover, -6.5, 0.6);
        }
    }

    private void DrawSceneMotion(DrawingContext context, Scene scene)
    {
        // Each pose is a function of one bounded phase. Reversing the phase reverses
        // the scene without jumping to a new particle position or restarting a loop.
        var travel = _phase * _hover;
        switch (_theme)
        {
            case Light:
                DrawLayer(context, scene.Motion, 2.7 * travel, -3.4 * travel);
                break;
            case Dark:
                DrawLayer(context, scene.Motion, -2.25 * travel, -3.4 * travel);
                using (context.PushOpacity(0.35 + 0.65 * travel))
                {
                    scene.Detail.Draw(context);
                }
                break;
            case Forest:
                DrawFireflies(context, travel);
                break;
            case Sunset:
                DrawLayer(context, scene.Motion, 2 * travel, 4.1 * travel);
                DrawLayer(context, scene.Detail, 4.5 * travel, -1.35 * travel);
                break;
            case Glass:
                DrawLayer(context, scene.Motion, 12 * travel, 0);
                break;
            case Aurora:
                DrawLayer(context, scene.Motion, 2.6 * travel, -2.5 * Math.Sin(2.4 * travel));
                break;
            case Ocean:
                DrawLayer(context, scene.Motion, 4 * travel, 1.5 * Math.Sin(5.2 * travel));
                break;
            case Sakura:
                DrawPetals(context, travel);
                break;
            case Dunes:
                DrawLayer(context, scene.Motion, 2.8 * travel, 2.2 * travel);
                break;
            case Cosmos when _hover > 0:
                using (context.PushOpacity(_hover * (0.25 + 0.75 * _phase)))
                {
                    DrawLayer(context, scene.Motion, 9 * _phase, 1.9 * _phase);
                }
                break;
            case City:
                for (var i = 0; i < Windows.Length; i++)
                {
                    var point = Windows[i];
                    var light = Math.Clamp((travel - i * 0.073) * 3.2, 0, 1);
                    using var strength = context.PushOpacity(0.31 + 0.15 * _power + 0.54 * light);
                    context.DrawRectangle(WindowLight, null, new Rect(point.X, point.Y, 1.35, 1.45), 0.22, 0.22);
                }
                break;
            case Rain:
                DrawLayer(context, scene.Motion, -2.5 * travel, 5.6 * travel);
                DrawRainRings(context, travel);
                break;
            case Koi:
                DrawPose(context, scene.Motion, new Point(20, 7), 0.42 * travel, 3 * travel, -1.7 * travel);
                DrawPose(context, scene.Detail, new Point(12, 12.5), 0.18 * travel, -2.3 * travel, -2.7 * travel);
                break;
            case Vinyl:
                DrawPose(context, scene.Motion, new Point(13.3, 8.5), 4.3 * travel, 0, 0);
                DrawPose(context, scene.Detail, new Point(25.2, 4.1), 0.31 * travel, 0, 0);
                break;
            case Rail:
                DrawLayer(context, scene.Detail, 2.65 * travel, -2.1 * travel);
                DrawLayer(context, scene.Motion, 6.1 * travel, 0);
                break;
            case Balloon:
                DrawPose(context, scene.Motion, new Point(19.8, 8.65), 0.13 * travel, 2 * travel, -4.65 * travel);
                break;
            case InkWash:
                var lift = 1.9 * Math.Sin(2.75 * travel);
                DrawLayer(context, scene.Motion, 3.9 * travel, -lift);
                DrawPose(context, scene.Detail, new Point(17.2, 8.1), 0.58 * Math.Sin(4.6 * travel), 3.9 * travel, -lift);
                break;
        }
    }

    private static void DrawLayer(DrawingContext context, DrawingGroup art, double x, double y)
    {
        if (x == 0 && y == 0)
        {
            art.Draw(context);
            return;
        }

        using var drift = context.PushTransform(Matrix.CreateTranslation(x, y));
        art.Draw(context);
    }

    private static void DrawPose(DrawingContext context, DrawingGroup art, Point pivot, double angle, double x, double y)
    {
        if (angle == 0)
        {
            DrawLayer(context, art, x, y);
            return;
        }

        using var pose = context.PushTransform(Matrix.CreateTranslation(-pivot.X, -pivot.Y) * Matrix.CreateRotation(angle) *
            Matrix.CreateTranslation(pivot.X + x, pivot.Y + y));
        art.Draw(context);
    }

    private static void DrawFireflies(DrawingContext context, double travel)
    {
        for (var i = 0; i < Fireflies.Length; i++)
        {
            var p = Fireflies[i];
            var lift = Math.Clamp(travel * 1.5 - i * 0.07, 0, 1);
            using var strength = context.PushOpacity(0.30 + 0.70 * lift);
            Dot(context, Lantern, p.X + 1.4 * travel * Math.Cos(i * 1.5), p.Y - (2.5 + 0.4 * i) * lift, 0.68 + 0.21 * lift);
        }
    }

    private static void DrawPetals(DrawingContext context, double travel)
    {
        for (var i = 0; i < Petals.Length; i++)
        {
            var p = Petals[i];
            var spin = 4.6 * travel + i * 1.4;
            using var petal = context.PushTransform(Matrix.CreateRotation(1.2 * travel * Math.Sin(spin)) *
                Matrix.CreateTranslation(p.X + 2.3 * travel * Math.Sin(spin), p.Y + 2.5 * travel));
            context.DrawGeometry(Petal, null, FallingPetal);
        }
    }

    private static void DrawRainRings(DrawingContext context, double travel)
    {
        using var strength = context.PushOpacity(0.36 + 0.5 * travel);
        context.DrawEllipse(null, Puddle, new Point(10.8, 14), 2 + 2.5 * travel, 0.55 + 0.52 * travel);
        context.DrawEllipse(null, Puddle, new Point(22.7, 14.5), 2.4 + 3.1 * travel, 0.58 + 0.65 * travel);
    }

    private static Scene PaintScene(int theme)
    {
        var scene = new Scene(new DrawingGroup(), new DrawingGroup(), new DrawingGroup(), new DrawingGroup());
        using var back = scene.Back.Open();
        using var motion = scene.Motion.Open();
        using var detail = scene.Detail.Open();
        using var front = scene.Front.Open();
        var palette = Palettes[theme];
        back.DrawRectangle(palette.Sky, null, SceneBounds);
        switch (theme)
        {
            case Light:
                PaintDaybreak(back, motion, detail, front, palette);
                break;
            case Dark:
                PaintMidnight(back, motion, detail, front, palette);
                break;
            case Forest:
                PaintForest(back, palette);
                break;
            case Sunset:
                PaintSunset(back, motion, detail, front, palette);
                break;
            case Glass:
                PaintGlass(back, motion, front);
                break;
            case Aurora:
                PaintAurora(back, motion, front);
                break;
            case Ocean:
                PaintOcean(back, motion, front);
                break;
            case Sakura:
                PaintSakura(back);
                break;
            case Dunes:
                PaintDunes(back, motion, front);
                break;
            case Cosmos:
                PaintCosmos(back, motion);
                break;
            case City:
                PaintCity(back, front);
                break;
            case Rain:
                PaintRain(back, motion);
                break;
            case Koi:
                PaintKoi(back, motion, detail, front);
                break;
            case Vinyl:
                PaintVinyl(back, motion, detail);
                break;
            case Rail:
                PaintRail(back, motion, detail, front);
                break;
            case Balloon:
                PaintBalloon(back, motion, front);
                break;
            case InkWash:
                PaintInkWash(back, motion, detail);
                break;
        }
        return scene;
    }

    private static void PaintDaybreak(DrawingContext back, DrawingContext sun, DrawingContext blades, DrawingContext front, Palette palette)
    {
        Line(back, 0xD6FFFFFF, 1, "M3.3,5.7 H9.3 M5.4,4.2 H8.3 M22.9,3.8 H26.6");
        sun.DrawEllipse(Glow(0xD6FFF1A8), null, new Point(18.9, 8.6), 7.15, 6.8);
        Dot(sun, palette.Sun, 18.9, 8.6, 3.65);
        Shape(front, palette.Distant, "M0,12.6 L5.3,8.75 L11.4,12.1 L16,9.9 L20.3,12.9 L25.1,10.6 L30,12 V17 H0 Z");
        Shape(front, Gradient(0xFF81A4B7, 0xFF526BA7), "M0,15.2 Q5.4,12.4 10.1,14.4 Q15.5,16 22,12.8 Q26.5,11.9 30,13.2 V17 H0 Z");
        PaintMillBlades(blades);
        PaintMill(front, -6.5, 0.6);
        Line(front, 0xA7EDF6EC, 0.6, "M2,15 Q5,13.8 7.7,14.25 M21,14.2 Q24.9,12.9 27.75,13.7");
    }

    private static void PaintMidnight(DrawingContext back, DrawingContext moon, DrawingContext stars, DrawingContext front, Palette palette)
    {
        Dot(back, Frost, 4.7, 5.3, 0.64);
        Dot(back, Frost, 11.6, 4.2, 0.5);
        Dot(back, Frost, 28.1, 4.2, 0.53);
        moon.DrawEllipse(Glow(0xAEC6C0FF), null, new Point(22.5, 9.5), 7.1, 7.1);
        Shape(moon, Gradient(0xFFFCF0FF, 0xFFC0B1E9), "M23.5,5.3 C20.8,5.1 18.6,7.3 18.8,9.65 C19,13.4 24.9,14.1 26.4,10.35 C22.7,11.1 21.3,7.3 23.5,5.3 Z");
        Spark(stars, Ice, new Point(8.7, 8.2), 1.65);
        Spark(stars, White, new Point(15.7, 3.35), 1.35);
        Spark(stars, White, new Point(25.9, 6.7), 1.55);
        Shape(front, palette.Distant, "M0,13 L5.4,10.4 L9.8,12.5 L15.6,9.5 L24,13.4 L30,11.9 V17 H0 Z");
        Shape(front, palette.Near, "M0,15 Q5.7,12.3 10.8,14.5 Q17,16.3 21.9,13.9 Q26.5,12.7 30,14.4 V17 H0 Z");
        using var perch = front.PushTransform(Matrix.CreateScale(0.66, 0.66) * Matrix.CreateTranslation(-0.2, 5.4));
        PaintOwl(front);
    }

    private static void PaintForest(DrawingContext back, Palette palette)
    {
        back.DrawEllipse(Glow(0xE2FFE5A1), null, new Point(20.8, 6.3), 7.6, 6.9);
        Dot(back, palette.Sun, 20.8, 6.3, 3.18);
        Shape(back, 0xFF7FA685, "M0,11 L6,7.45 L11.9,10.9 L17.9,8.5 L24.5,11.2 L30,8.8 V17 H0 Z");
        Shape(back, 0xFF4F8374, "M0,14.1 Q7,10.5 13,12.8 Q21,15 30,11 V17 H0 Z");
        Shape(back, 0xFF2C5A51, "M0,15 L3.7,4.7 L6.4,11.5 L8.3,8.3 L11,15 L14.7,11.2 L17.1,15 L19,13.5 L23,15 L26.45,7 L30,13.5 V17 H0 Z");
        Shape(back, 0xB4C6C389, "M10.8,17 Q14.4,14.25 21.5,13.1 Q16.15,14.3 15.25,17 Z");
        Line(back, 0x9CC3DE9D, 0.64, "M7.2,15.4 Q9.3,14.8 11.4,15.35 M20.9,14.8 H23.35");
    }

    private static void PaintSunset(DrawingContext back, DrawingContext sun, DrawingContext birds, DrawingContext front, Palette palette)
    {
        Line(back, 0x99FFF3D1, 0.82, "M3.4,6 H7.3 M8.7,3.4 H13.4 M25.2,4.6 H29");
        sun.DrawEllipse(Glow(0xEAFFDE9F), null, new Point(19.2, 8), 8.8, 7.4);
        Dot(sun, palette.Sun, 19.2, 8, 4.45);
        using (birds.PushTransform(Matrix.CreateScale(0.72, 0.72) * Matrix.CreateTranslation(-3.1, 0.6)))
        {
            PaintSwifts(birds);
        }
        Shape(front, palette.Distant, "M0,11.65 Q5,9.25 9.8,10.8 Q14.2,12 19.6,11.1 Q25.6,9.3 30,10.7 V17 H0 Z");
        Shape(front, palette.Near, "M0,15 Q5.8,12.1 11.7,14.15 Q17,16.1 23.7,13.55 Q26.6,12.3 30,13.4 V17 H0 Z");
        Line(front, 0xCBDFA8A1, 0.71, "M15,13.15 H20.7 M17.5,14.55 H20.8");
    }

    private static void PaintGlass(DrawingContext back, DrawingContext prism, DrawingContext front)
    {
        Shape(back, Gradient(0xFFEAF7FF, 0xFFA8BDE4, opal: true), "M0,0 H30 V17 H0 Z");
        Shape(back, 0xB49BC2E9, "M0,13 L11,1.2 L13.6,17 H0 Z");
        Shape(back, 0xACD0F4F4, "M8,17 L17,4.2 L23.2,6 L30,1 V17 Z");
        Shape(prism, Gradient(0x17FFFDFE, 0xE9FFF1FD), "M-7,17 L5.5,0 H13 L1.7,17 Z");
        Line(prism, 0xEBFFFFFF, 1.05, "M-3.1,16.9 L9.3,0.2");
        Line(front, 0xEFFFFFFF, 0.7, "M2,2.4 H13 M3,13.8 L10.5,4.3 M17.1,14.8 H26.7");
        Spark(front, White, new Point(23.4, 6.3), 2.25);
        Spark(front, Ink(0xD3FFF5FA), new Point(26.6, 9.6), 1.15);
    }

    private static void PaintAurora(DrawingContext back, DrawingContext ribbon, DrawingContext front)
    {
        Dot(back, Frost, 4.7, 3.2, 0.55);
        Dot(back, Frost, 16.7, 2.7, 0.45);
        Dot(back, White, 24.7, 4.5, 0.58);
        Shape(ribbon, Gradient(0x346995E8, 0xC8A8F5CC), "M-2,8 C5,1 9,1 14.5,5 C20,9 24,1 32,2 L32,5 C26,5 22,14 14,10 C8,7 6,5 -2,10 Z");
        Shape(ribbon, Gradient(0x986DA9EA, 0xF5AFF8D4), "M-2,10.6 C4,6 8,4.6 14.8,7.6 C22,11 26,3.8 32,4 L32,6.6 C25,7 22,13.4 14.3,9.3 C8,6 4,8.2 -2,12.4 Z");
        Line(ribbon, 0xA7BEF9EC, 0.53, "M4.2,5.9 Q7.9,3.7 12.2,5.8 M21.3,9 Q24.9,7.9 27.1,5.7");
        Shape(front, 0xFF526B8A, "M0,14 L6.5,10.3 L10.5,13 L15.5,10.6 L18.6,11.9 L23.2,8.2 L30,12 V17 H0 Z");
        Shape(front, 0xFFB4D8DD, "M18.5,11.9 L23.2,8.2 L27.6,10.8 L24.5,10.3 L23.8,11.5 L22.4,10.2 Z M4.7,11.3 L6.5,10.3 L8.6,11.8 L6.5,11.5 Z");
        Shape(front, 0xFF293758, "M0,15 Q5,13.7 11,15 L19,13.3 Q24,13.7 30,12.5 V17 H0 Z");
    }

    private static void PaintOcean(DrawingContext back, DrawingContext boat, DrawingContext front)
    {
        Line(back, 0xD4F1FFF4, 0.86, "M4,4.1 H8 M6.2,2.7 H9.3 M24.4,4.8 Q26,3.7 28,4.4");
        Shape(back, Gradient(0xFF5ABBBF, 0xFF307C9E), "M0,8.6 Q5,7.6 9,8.6 Q14,10 18,8.5 Q25,6.9 30,8.8 V17 H0 Z");
        Line(back, 0xBFEFFCF0, 0.7, "M1,10 Q5,8.9 7.3,10 M10,12.2 Q13.6,11.7 15.9,12.4 M24,9.1 Q26.6,8.3 28.5,9.1");
        Shape(boat, 0xFFFFF8E7, "M19.7,2.2 L19.7,10 H14.6 Q18.2,6.4 19.7,2.2 Z", Stroke(0xAC477887, 0.47));
        Shape(boat, 0xFFF9BB8D, "M20.55,3.6 Q22.3,7.4 24.65,9.8 H20.55 Z");
        Shape(boat, 0xFF285A78, "M14.4,10.5 H25.4 L23.6,12.3 H16.75 Z");
        Line(boat, 0xDAEAFFF4, 0.68, "M16,13 Q20.2,13.7 24.2,12.85");
        Shape(front, 0xFF337F9C, "M0,13.7 Q4.5,11.2 9,13.4 Q13.7,15.8 20,14.4 Q26,11.9 30,13.7 V17 H0 Z");
        Line(front, 0xCDE7FFF3, 0.72, "M1,14.1 Q4.7,12.3 8.8,14 M21.8,14.8 Q26,13.1 29.4,14 M12,16 Q15.5,16.9 18.9,15.9");
    }

    private static void PaintSakura(DrawingContext back)
    {
        back.DrawEllipse(Glow(0xF8FFF5DF), null, new Point(21.3, 6), 13, 9);
        Dot(back, Ink(0xDCFFFCED), 21, 6.7, 3.65);
        Shape(back, 0x69C297B2, "M0,15.6 Q6,12.7 12,15.1 Q18,17 23.3,14 Q27,12.5 30,14.6 V17 H0 Z");
        Line(back, 0xFF835363, 1.22, "M-1,11.3 Q4.5,7.7 10.7,6.5 Q14.6,5.1 18.2,2.4 M4.4,8.4 Q4.4,5.1 2.2,2.1");
        Line(back, 0xFF985D70, 0.75, "M7.4,7.4 Q7.4,4.3 9.5,2.5 M11.4,6.2 Q14.9,7.2 17.2,6.6 M2,9.4 Q4.3,9.6 5.2,10.8");
        Blossom(back, 2.5, 3.2, 1);
        Blossom(back, 7.2, 5.7, 1.15);
        Blossom(back, 9.5, 2.8, 0.9);
        Blossom(back, 14.1, 4.7, 1.1);
        Blossom(back, 17.8, 2.5, 0.8);
        Blossom(back, 17.7, 6.6, 0.78);
        Blossom(back, 5.2, 10.3, 0.88);
    }

    private static void Blossom(DrawingContext context, double x, double y, double size)
    {
        var flower = Ink(0xFFF8ADC9);
        Dot(context, flower, x - 0.9 * size, y, 0.83 * size);
        Dot(context, flower, x + 0.8 * size, y - 0.2 * size, 0.85 * size);
        Dot(context, flower, x, y - 0.85 * size, 0.86 * size);
        Dot(context, flower, x - 0.1 * size, y + 0.82 * size, 0.82 * size);
        Dot(context, Ink(0xFFB65A82), x, y, 0.43 * size);
    }

    private static void PaintDunes(DrawingContext back, DrawingContext sun, DrawingContext front)
    {
        Line(back, 0xB6FFEDD0, 0.8, "M1,3 H4 M13,6 H17");
        sun.DrawEllipse(Glow(0xEDFFF2BD), null, new Point(20.8, 6.6), 7.4, 7.1);
        sun.DrawEllipse(Gradient(0xFFFFF5CA, 0xFFFFBB6C), Stroke(0x99FEEDD0, 0.63), new Point(21, 6.7), 4.45, 4.45);
        Shape(front, Gradient(0xFFF5BB70, 0xFFD58D55), "M0,11.5 Q6,6.3 11.6,9.1 L19,12.2 Q24,12.8 30,8.4 V17 H0 Z");
        Shape(front, Gradient(0xFFF2A469, 0xFFB6654C), "M0,15.1 Q7,15.7 12.5,12.6 Q19,8.55 26.4,11.4 L30,13.3 V17 H0 Z");
        Shape(front, 0xFFA95647, "M13,17 Q20.5,11.7 26.3,11.4 L30,13.3 V17 Z");
        Line(front, 0xC8FFE2A9, 0.62, "M4.4,14.8 Q7,14.8 9.5,13.9 M15,13 Q20.8,10.2 24.8,11 M19.7,15.8 Q23.1,13.7 27.2,13.8");
        PaintPalm(front);
    }

    private static void PaintPalm(DrawingContext c)
    {
        Shape(c, 0xFF733C33, "M5.5 12 Q8.8 9 9.2 4.1 L10.2 4 Q10 9 7.7 12.5 Z");
        Shape(c, 0xFF543437, "M9.5 3.5 L7 1.5 L5 1.5 L3 3.5 L5.5 2.8 L8.5 4 L5 4.5 L3.5 8 L6.5 5.8 L10 5 " +
            "L12 6 L13.5 8.5 L13 5.5 L11 4 L14 3.8 L16.5 5 L15 2.5 L13 2.2 L10.5 3.5 L12.5 .8 L10.5 1.3 Z");
    }

    private static void PaintCosmos(DrawingContext back, DrawingContext comet)
    {
        back.DrawEllipse(Glow(0xB29670C1), null, new Point(18.7, 8.6), 11, 8.3);
        Spark(back, Ice, new Point(5.3, 4.8), 1.45);
        Dot(back, White, 8.3, 12, 0.58);
        Dot(back, Frost, 26.7, 4.25, 0.56);
        Dot(back, White, 26.7, 12.5, 0.62);
        Dot(back, Frost, 12.5, 2.8, 0.43);
        PaintSaturn(back);
        Line(comet, 0xD8EDD8FF, 0.81, "M11.5,2.2 L15.5,2.9 M11.2,2.95 L14.3,3.5");
        Dot(comet, White, 15.8, 3, 0.69);
    }

    private static void PaintCity(DrawingContext back, DrawingContext front)
    {
        back.DrawEllipse(Glow(0xBA9B90A3), null, new Point(18.5, 15), 14, 8.6);
        Line(back, 0x8AB1BBC8, 0.65, "M3,4.1 H9.5 M24,3.9 H28");
        Shape(back, 0xFF63778B, "M0,15 V10 H2.5 V11.5 H6 V7.5 H8.5 V10.3 H11 V7 H16.5 V12 H18.5 V8.5 H22.7 V6.2 H26 V10 H30 V17 H0 Z");
        Shape(back, Gradient(0xFF425771, 0xFF263345), "M0,17 V11.2 H2.7 V7.6 H6.7 V10.9 H9.9 V5.9 H15.8 V12.5 H17.5 V4 H19.2 V2.4 H21.3 V4 H23.1 V13.3 H24.7 V9.7 H28.5 V11.3 H30 V17 Z");
        Line(back, 0xFF9B9EA6, 0.62, "M20.2,0.8 V2.5 M17.9,4.4 H22.6 M10.3,6.25 H15.4 M3.1,8 H6.35 M25.1,10.1 H28.1");
        Line(back, 0x788FA0B1, 0.54, "M4.3,12.1 H5.8 M10.9,10.9 H12.5 M18.8,9.5 H20.1 M21.2,6.5 H22.5 M26.2,13.9 H27.4");
        Shape(front, 0xFF344759, "M0,15.5 H30 V17 H0 Z");
        Line(front, 0xBAFFCE89, 0.57, "M2.1,15.9 H5.2 M10.4,16.2 H12.6 M17.8,15.85 H21.9 M25.5,16.2 H28");
    }

    private static void PaintRain(DrawingContext back, DrawingContext rainfall)
    {
        back.DrawEllipse(Glow(0xB875A9C6), null, new Point(20, 7.3), 10.5, 7.9);
        Shape(back, 0xFF3D566B, "M0,11.8 Q7.2,9.3 14.8,11.4 Q23.1,13.2 30,10.6 V17 H0 Z");
        Shape(back, 0xFF29485F, "M0,14.4 Q8.1,12.9 13.8,14.6 Q20.2,15.6 30,13.7 V17 H0 Z");
        Line(back, 0x947FA7BF, 0.7, "M3,13.6 H5.9 M14.1,15.7 H18.4 M25.8,12.6 H29");
        Line(rainfall, 0xAFB0D5E4, 0.82, "M4.6,-2 L2.9,1.3 M9.6,0.2 L7.8,3.8 M5.8,4.2 L4,7.8 M13.5,0.5 L12.2,3.1 M11.4,5.25 L9.8,8.5 M6.8,10.1 L5.55,12.7 M26.5,-1 L25,2.1 M29.9,4.9 L28.1,8.5 M25.4,9.1 L24.15,11.8");
        PaintUmbrella(back, 0xFF252F3E);
    }

    private static void PaintKoi(DrawingContext back, DrawingContext larger, DrawingContext smaller, DrawingContext front)
    {
        Line(back, 0x8DE4F4D6, 0.62, "M4,9.2 Q9.2,6.6 13.9,8 M4.5,11.7 Q7.6,10.4 11.6,10.95 M19,14.5 Q22.9,15.6 28,13.1 M21.5,2.1 Q25.6,2.4 27.45,3.6");
        Shape(back, 0xFF679A67, "M6.7,5.2 L4,3.4 C4.5,1.4 9,0.9 10.2,3.15 C11.1,5.45 7.85,6.85 5.25,6.1 Z");
        Shape(front, 0xFF4F8767, "M25.4,14.75 L27,12.7 Q30.5,12.9 30.1,15.1 Q29.6,17.4 25.7,16.75 Q23.9,16.15 24.1,14.7 Z");
        Shape(back, 0xFFC8648B, "M4.9,4.1 L4.9,2.2 L6.3,2.9 L7.55,1.8 L7.65,3.15 L9.2,2.85 L8.3,4.2 Q6.85,5 4.9,4.1 Z");
        Shape(back, 0xFFFFCFCE, "M5.2,3.65 L5.2,2.55 L6.3,3.15 L7.3,2.3 L7.4,3.55 Q6.4,4.2 5.2,3.65 Z");
        Shape(larger, 0xFFFFF3DB, "M14.2,8.5 Q13.15,8.8 11.95,10.05 L11.15,7.3 L14.3,7.6 Q17,3.35 22.7,4.1 Q26.1,4.8 25.6,6.95 Q23.4,9.85 19.3,8.6 L17.3,9.4 L17.45,8.5 Z", Stroke(0xA75E8277, 0.55));
        Shape(larger, 0xFFE26555, "M21.4,4.05 Q24.6,4.05 25.5,5.4 L24.8,7.05 Q22.15,7.4 21.3,5.5 Z M16.3,5.85 Q18.7,4.75 19.7,5.2 L20.1,7.05 L18.6,8.45 L16.55,8.55 L17.1,7.25 Z");
        Dot(larger, Ink(0xFF674745), 24.15, 5.8, 0.44);
        Shape(smaller, 0xFFFFE9CF, "M7.25,11.4 Q10.25,9.85 14.95,12 L17.65,11.6 L16.55,13.95 L14.9,13.05 Q10.35,14.6 7.15,13.15 Q6.05,12.3 7.25,11.4 Z", Stroke(0x7051796C, 0.52));
        Shape(smaller, 0xFFD9614E, "M7,11.65 Q8.45,10.65 9.6,11.1 L9.85,12.85 L8.85,13.6 L7.05,13.15 Z M11.4,11.15 L13.6,11.6 L14.3,13.1 L12.7,13.55 L11.8,12.7 Z");
        Dot(smaller, Ink(0xFF7E4B47), 7.95, 12.15, 0.39);
    }

    private static void PaintVinyl(DrawingContext back, DrawingContext disc, DrawingContext arm)
    {
        back.DrawRectangle(Gradient(0xFF884F5F, 0xFF653544), Stroke(0xFFAC7783, 0.64), new Rect(3.35, 1.75, 24.8, 13.4), 2.4, 2.4);
        back.DrawEllipse(Ink(0xFF291F2F), Stroke(0xFFC08D97, 0.58), new Point(13.3, 8.5), 6.35, 6.15);
        var groove = Stroke(0xFF685A74, 0.53);
        back.DrawEllipse(null, groove, new Point(13.3, 8.5), 5.5, 5.5);
        back.DrawEllipse(null, groove, new Point(13.3, 8.5), 4.5, 4.5);
        Dot(disc, Ink(0xFFED887C), 13.3, 8.5, 2.8);
        Dot(disc, Ink(0xFFFFE1AA), 13.3, 8.5, 0.65);
        Line(disc, 0xFFD65E64, 0.64, "M11.5,7.35 H14.4");
        Line(disc, 0xAEE5C6D9, 0.7, "M13.55,3.5 Q16.2,3.7 17.4,5.85 M10.15,12 Q11.2,13 12.2,13.15");
        Dot(back, Ink(0xFFEFA6A1), 23.55, 13.3, 0.72);
        Line(arm, 0xFF352737, 1.8, "M25.2,4.1 L25.05,9.7 L20.6,11.7");
        Line(arm, 0xFFFFD8C0, 1.08, "M25.2,4.1 L25.05,9.7 L20.6,11.7");
        Shape(arm, 0xFFFFA18F, "M19.2,11.5 L20.8,10.9 L21.5,12.08 L19.75,12.8 Z");
        Dot(arm, Ink(0xFFE3ACAD), 25.2, 4.1, 1.3);
    }

    private static void PaintRail(DrawingContext back, DrawingContext train, DrawingContext steam, DrawingContext front)
    {
        back.DrawEllipse(Glow(0xECFFD494), null, new Point(22.7, 7), 12, 8);
        Dot(back, Ink(0xFFEFBD7F), 22.45, 6, 3.45);
        Shape(back, 0xFF6D8881, "M0,12.3 L5.1,6.6 L9.1,9.25 L13.65,6.85 L17.2,9.9 L23.1,8.9 L30,12 V17 H0 Z");
        Shape(back, 0xFF285564, "M0,15 Q4.7,12.4 10.85,14.3 Q17.35,16.5 22.3,13.35 Q26.5,10.9 30,13.1 V17 H0 Z");
        Shape(train, 0xFF263F49, "M6.8,9.25 H9.3 V6.5 H13.95 V8 H17.7 V6.9 H19.4 V8.55 L22.05,9.6 V11.5 H6.8 Z", Stroke(0xFF3C4B50, 0.62));
        Shape(train, 0xFFD18C72, "M8.8,6.4 H14.3 V7.28 H8.8 Z M13.6,9.2 H18.75 V10.5 H13.6 Z");
        Shape(train, 0xFFFFCD86, "M10.45,7.85 H12.65 V9.4 H10.45 Z M20.9,9.32 L22.25,9.6 V10.45 H20.9 Z");
        Dot(train, Ink(0xFF453A42), 9.15, 11.4, 0.98);
        Dot(train, Ink(0xFF453A42), 13.2, 11.4, 1.05);
        Dot(train, Ink(0xFF453A42), 18.7, 11.4, 1.05);
        Dot(steam, Ink(0xAFEDDCC2), 18.52, 5.75, 0.81);
        Dot(steam, Ink(0x8CEBE1D2), 16.4, 5.1, 1.02);
        Dot(steam, Ink(0xA2E8DDCB), 14.15, 4.13, 1.28);
        Shape(front, Gradient(0xFFB29E81, 0xFF776D66), "M0,11.65 H30 V17.2 H27.4 V15.5 Q24.95,12.45 22.6,15.5 V17.2 H19.05 V15.5 Q16.6,12.45 14.25,15.5 V17.2 H10.7 V15.5 Q8.3,12.45 5.9,15.5 V17.2 H2.9 V15.45 Q1.6,13.7 0,14.75 Z");
        Line(front, 0xEBE8C697, 0.69, "M0.7,12.1 H29.3 M5.9,15.5 Q8.3,12.45 10.7,15.5 M14.25,15.5 Q16.6,12.45 19.05,15.5 M22.6,15.5 Q24.95,12.45 27.4,15.5");
    }

    private static void PaintBalloon(DrawingContext back, DrawingContext balloon, DrawingContext front)
    {
        Shape(back, 0xCCE9FAFD, "M0,10 C3.2,10.3 4.1,6.85 7.2,7.15 Q9.6,7.05 10.9,9.25 Q14.15,8.5 16.2,11.45 H0 Z");
        Shape(back, 0xB2FAFFFC, "M23.15,6.6 Q24.75,4.6 27.05,5.35 Q28.7,4.35 30,5.1 V7.6 H23 Z");
        Shape(balloon, Gradient(0xFFFFB69B, 0xFFE46758), "M19.8,5.05 C16.2,5.05 14.15,7 14.65,9.85 C15.15,12.55 17.65,13.35 18.7,14 H21.1 C22.85,12.65 25,11.65 25,9.15 C25,6.6 23.1,5.05 19.8,5.05 Z", Stroke(0xB5AC655E, 0.59));
        Shape(balloon, 0xFFFFD0A9, "M19.6,5.2 Q16.7,5.6 17.1,9.35 Q17.45,12 19.15,13.8 H20.8 Q22.75,11.25 22.45,8.5 Q21.95,5.65 19.6,5.2 Z");
        Line(balloon, 0xD5F9E6C6, 0.63, "M16.1,7.85 Q16.8,6.65 18.05,6.15 M18.8,13.8 L19,15.15 M21.1,13.8 L21.1,15.15");
        Shape(balloon, 0xFF8F665D, "M18.5,14.9 H21.6 L21.22,16.75 H18.85 Z");
        Shape(front, 0xC5F5FBFA, "M0,14.65 Q3.35,12.45 6.5,13.3 Q8.9,11.7 11.6,13.3 Q14.95,13.2 17.8,15.25 Q21.15,16.6 24.25,14.35 Q26.6,12.8 30,14.5 V17 H0 Z");
    }

    private static void PaintInkWash(DrawingContext back, DrawingContext crane, DrawingContext wing)
    {
        Dot(back, Ink(0xFFC96352), 22.8, 5.05, 2.65);
        Shape(back, Gradient(0x89919284, 0x238A8B83), "M0,13.4 L5.8,6.1 L8.3,9.55 L11.6,8.45 L15.6,12.45 L21.2,10.35 L25.4,12.7 L30,11.3 V17 H0 Z");
        Shape(back, Gradient(0xFF6A766C, 0xB3A4A299), "M0,15.7 L4.4,13.2 L8.85,14.65 L12,11.7 L18.8,15.9 L23.2,13.65 L30,16 V17 H0 Z");
        Line(back, 0xA1F9F4E4, 0.65, "M2.2,15.3 H8.7 M17.6,15.95 H25.4 M21.2,12.5 H27.75");
        Shape(crane, 0xFFF9F3E8, "M11.9,10.35 L15,8.4 Q17.15,7.4 19.6,7.95 Q21.35,6.8 23.45,6.85 L24.7,7.75 Q22.45,7.65 21.55,8.9 Q19.57,10.5 16.2,10.35 L13,11.35 Z", Stroke(0xCD4E5752, 0.62));
        Shape(crane, 0xFF58635E, "M13.4,9.9 L11.6,11.55 L15.1,10.45 Z M23.4,7.65 L25.25,7.8 L23.9,7.05 Z");
        Dot(crane, Ink(0xFFE0755E), 23.2, 7.24, 0.53);
        Shape(wing, 0xFFFCF6EA, "M17.25,8.7 Q13.9,7.85 11.1,4.35 Q15.4,4.85 18.8,7.7 Z", Stroke(0xFF5C665F, 0.56));
        Shape(wing, 0xFF67746C, "M11.1,4.35 Q13.7,4.65 15.55,5.75 L14.1,6.86 Q12.1,5.7 11.1,4.35 Z");
    }
}
