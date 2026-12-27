using Avalonia;
using Avalonia.Media;

namespace AmphetamineNet.Views;

internal sealed partial class OptionArt
{
    private static readonly IPen LightRipple = Stroke(0xCD9BD2DD, 0.7);
    private static readonly IBrush LitOwlEye = Ink(0xFFFFCF78);
    private static readonly Matrix LidMount = Matrix.CreateScale(1.15, 1.15) * Matrix.CreateTranslation(4.7, 3.75);
    private static readonly Matrix PowerMount = Matrix.CreateScale(0.72, 0.72) * Matrix.CreateTranslation(19.2, 4.65);
    private static readonly Point[] CityOrnamentWindows =
        [new(8.15, 11.6), new(12.55, 9.55), new(15.15, 11.65), new(18.65, 6.55), new(21.3, 9.1), new(18.65, 11.75), new(25.15, 12.35)];

    private void DrawOrnament(DrawingContext context)
    {
        var ornament = Ornaments[_theme] ??= PaintOrnament(_theme);
        using var mount = context.PushTransform(_kind == OptionKind.Power ? PowerMount : LidMount);
        var travel = _hover * _phase;
        ornament.Body.Draw(context);
        switch (_theme)
        {
            case Light:
                DrawPose(context, ornament.Motion, new Point(15, 7.3), 4.5 * travel, 0, 0);
                break;
            case Dark:
                using (context.PushOpacity(0.65 + 0.35 * travel))
                {
                    DrawLayer(context, ornament.Motion, 1.55 * travel, -1.6 * travel);
                }
                break;
            case NewYear:
                DrawLayer(context, ornament.Motion, 2.2 * travel, 2.5 * travel);
                break;
            case Forest:
                DrawFireflies(context, travel);
                break;
            case Sunset:
                DrawPose(context, ornament.Motion, new Point(16, 8), 0.24 * travel, 3 * travel, -2.35 * travel);
                break;
            case Glass:
                DrawPose(context, ornament.Motion, new Point(16.1, 8.6), 0.3 * travel, 0, -0.75 * travel);
                break;
            case Aurora:
                DrawLayer(context, ornament.Motion, 0.75 * travel, -2.35 * travel);
                break;
            case Ocean:
                DrawPose(context, Landscape.Motion, new Point(19.9, 9.2), 0.16 * travel, -4.3 + 3.9 * travel, 0.65 + 1.2 * Math.Sin(4.5 * travel));
                break;
            case Sakura:
                DrawPose(context, ornament.Motion, new Point(6.6, 13.3), -0.24 * travel, 0, 0);
                DrawPetals(context, travel);
                break;
            case Dunes:
                DrawLayer(context, ornament.Motion, 1.2 * travel, -3.2 * travel);
                break;
            case Cosmos:
                DrawPose(context, ornament.Motion, new Point(15, 8.6), -0.18 * travel, 2.1 * travel, -0.6 * travel);
                break;
            case City:
                DrawCityOrnamentLights(context, travel);
                break;
            case Rain:
                DrawPose(context, ornament.Motion, new Point(16.5, 8.5), 0.23 * travel, 1.5 * travel, -0.65 * travel);
                DrawRainOrnament(context, travel);
                break;
            case Koi:
                DrawPose(context, Landscape.Motion, new Point(20, 7), 0.5 * travel, -2.1 + 3.2 * travel, 0.8 - 1.8 * travel);
                DrawPose(context, Landscape.Detail, new Point(12, 12.5), 0.23 * travel, -0.2 - 2.35 * travel, 0.35 - 1.8 * travel);
                break;
            case Vinyl:
                DrawPose(context, Landscape.Motion, new Point(13.3, 8.5), 4.3 * travel, 1.9, 0);
                DrawPose(context, Landscape.Detail, new Point(25.2, 4.1), 0.37 * travel, -1.65, -1.4);
                break;
            case Rail:
                DrawLayer(context, Landscape.Detail, 0.95 * travel, -2.25 * travel);
                DrawLayer(context, Landscape.Motion, 1.2 + 5.85 * travel, 0.65);
                break;
            case Balloon:
                DrawPose(context, Landscape.Motion, new Point(19.8, 8.65), 0.17 * travel, -3.4 + travel * 2.3, -0.9 - 3.5 * travel);
                break;
            case InkWash:
                var x = -2.45 + 4.05 * travel;
                var y = 0.7 - 2.4 * Math.Sin(2.4 * travel);
                DrawLayer(context, Landscape.Motion, x, y);
                DrawPose(context, Landscape.Detail, new Point(17.2, 8.1), 0.68 * Math.Sin(4 * travel), x, y);
                break;
        }
    }

    private void DrawCityOrnamentLights(DrawingContext context, double travel)
    {
        for (var i = 0; i < CityOrnamentWindows.Length; i++)
        {
            var window = CityOrnamentWindows[i];
            var light = Math.Clamp((travel - i * 0.08) * 3.1, 0, 1);
            using var strength = context.PushOpacity(0.34 + 0.18 * _power + 0.48 * light);
            context.DrawRectangle(WindowLight, null, new Rect(window.X, window.Y, 1.48, 1.3), 0.18, 0.18);
        }
    }

    private static void DrawRainOrnament(DrawingContext context, double travel)
    {
        context.DrawLine(LightRipple, new Point(8.1 - travel, 5 + 4 * travel), new Point(6.9 - travel, 7.5 + 4 * travel));
        context.DrawLine(LightRipple, new Point(23.8 - travel, 5.7 + 4 * travel), new Point(22.7 - travel, 8.1 + 4 * travel));
        context.DrawEllipse(null, LightRipple, new Point(18.15, 14.8), 2.6 + 2.95 * travel, 0.46 + 0.54 * travel);
    }

    private static Ornament PaintOrnament(int theme)
    {
        var ornament = new Ornament(new DrawingGroup(), new DrawingGroup());
        using var body = ornament.Body.Open();
        using var motion = ornament.Motion.Open();
        switch (theme)
        {
            case Light:
                PaintMill(body, 0, 0);
                PaintMillBlades(motion);
                break;
            case Dark:
                PaintOwl(body);
                Shape(motion, 0xFFE5D4FF, "M22.85,3.8 C20.3,4 19.7,6.65 21.05,7.85 C22.1,9.1 24.7,8.35 25.2,6.7 Q22.5,6.95 22.85,3.8 Z");
                Spark(motion, Ice, new Point(8.1, 5.2), 1.25);
                break;
            case NewYear:
                PaintWinterTree(body, motion);
                break;
            case Forest:
                PaintForestOrnament(body);
                break;
            case Sunset:
                PaintSunsetOrnament(body);
                PaintSwifts(motion);
                break;
            case Glass:
                PaintPrism(motion);
                break;
            case Aurora:
                PaintAuroraOrnament(body, motion);
                break;
            case Ocean:
                Line(body, 0xD268A9BA, 0.85, "M5.2,14.4 Q8.1,12.85 11.2,14.1 Q14.65,15.75 18.4,14.25 Q22.1,12.85 26.4,14 M11.4,16 Q16.2,16.9 20.25,15.65");
                break;
            case Sakura:
                PaintSakuraOrnament(motion);
                break;
            case Dunes:
                PaintDunesOrnament(body, motion);
                break;
            case Cosmos:
                using (motion.PushTransform(Matrix.CreateTranslation(-3.4, 0)))
                {
                    PaintSaturn(motion);
                }
                Spark(body, Ice, new Point(5.2, 5.7), 1.2);
                Dot(body, White, 25.5, 11.3, 0.81);
                break;
            case City:
                PaintCityOrnament(body);
                break;
            case Rain:
                using (motion.PushTransform(Matrix.CreateTranslation(-3.5, -0.5)))
                {
                    PaintUmbrella(motion, 0xFFD4CFBD);
                }
                break;
            case Koi:
                PaintKoiOrnament(body);
                break;
            case Vinyl:
                PaintVinylOrnament(body);
                break;
            case Rail:
                PaintViaductOrnament(body);
                break;
            case Balloon:
                Shape(body, 0xE2BBDCEA, "M4.6,12.3 Q5.6,10.45 7.6,10.55 Q9.2,8.5 11.1,10.9 Q12.8,10.6 14.35,12.65 H4.6 Z M21.25,14.8 Q22.25,13.2 23.8,13.5 Q25.4,11.3 27.1,13.4 L29.3,14.85 Z");
                break;
            case InkWash:
                Dot(body, Ink(0xFFC96352), 22.5, 5.3, 2.95);
                Line(body, 0xC56C776D, 0.9, "M6.2,13.9 L10.5,10.9 L14.3,14 L17.35,12.4 L22.1,14.2 M13.7,15.45 H24.35");
                break;
        }
        return ornament;
    }

    private static void PaintMill(DrawingContext context, double x, double y)
    {
        using var mount = context.PushTransform(Matrix.CreateTranslation(x, y));
        Shape(context, Gradient(0xFFF9E5BB, 0xFFD7A77E), "M12.15,7.65 H17.9 L19.2,15.55 Q15.1,16.35 10.85,15.55 Z", Stroke(0xFF776380, 0.72));
        Shape(context, 0xFF6D658C, "M11.25,7.9 L15.05,4.35 L18.75,7.9 Z M14,15.4 V12.5 Q15,11.1 16.05,12.5 V15.4 Z");
        Line(context, 0xDEFFF6D8, 0.62, "M12.9,10.35 H14.4 M12.4,14.05 H13.15");
    }

    private static void PaintMillBlades(DrawingContext context)
    {
        Shape(context, 0xFFF6F4FC, "M15,7.3 L12.4,1.35 L14.2,1.85 L15.55,7.15 L21.45,4.55 L20.95,6.35 L15.66,7.75 L18.05,13.3 L16.3,12.85 L14.9,8.02 L9.05,10.4 L9.55,8.7 Z", Stroke(0xFF555478, 0.52));
        Dot(context, Ink(0xFF7E6EAA), 15, 7.3, 0.83);
    }

    private static void PaintOwl(DrawingContext context)
    {
        Line(context, 0xFFC5A196, 1, "M6.4,14.75 Q12.5,13.35 22.9,14.1 M14.5,14 Q14.1,15.8 12,16");
        Shape(context, Gradient(0xFFB3A1D4, 0xFF625586), "M10.05,8.3 L9.85,4.35 L12.7,6.1 Q15.3,5.25 17.65,6.25 L20.1,4.55 L19.8,8.65 Q21.3,11.8 18.9,13.75 Q15.5,16 11.75,13.7 Q9.25,12.45 10.05,8.3 Z", Stroke(0xC9D0C0D9, 0.68));
        Shape(context, 0xFFE3CCB9, "M11.6,9.15 Q12.8,6.9 15,8.55 Q17.25,6.9 18.65,9.1 Q19.75,11.5 15.15,12.75 Q10.35,11.5 11.6,9.15 Z");
        Dot(context, LitOwlEye, 13.15, 9.62, 1.12);
        Dot(context, LitOwlEye, 16.96, 9.62, 1.12);
        Dot(context, Ink(0xFF43394E), 13.15, 9.62, 0.65);
        Dot(context, Ink(0xFF43394E), 16.96, 9.62, 0.65);
        Shape(context, 0xFFD29066, "M14.4,10.7 H15.7 L15.05,11.8 Z");
    }

    private static void PaintWinterTree(DrawingContext body, DrawingContext snow)
    {
        Shape(body, 0xFFD3E8F7, "M7.5,13.4 Q12.5,11.8 18,13.5 Q22.5,12.8 25.1,14.55 Q20.65,16.65 14.15,16.25 Q9.5,16.65 7.5,13.4 Z");
        Shape(body, Gradient(0xFF71ADCA, 0xFF3C6488), "M16,2.4 L11.15,7.7 H13.1 L9.65,11.15 H11.4 L8.6,14 Q15.2,15.35 23.4,13.9 L20.55,11.15 H22.05 L18.8,7.7 H20.75 Z", Stroke(0xACBCDEEA, 0.65));
        Line(body, 0xFFECF7FF, 0.95, "M12.95,8.45 Q15.8,8 18.9,8.65 M11.1,11.75 Q15.8,10.8 20.7,12.1");
        Spark(body, Ice, new Point(16, 2.6), 1.8);
        Dot(body, Ink(0xFFFF9DA3), 14.75, 9.65, 0.92);
        Dot(body, Ink(0xFFFFD1A8), 18.25, 12.45, 0.85);
        Dot(snow, White, 7.9, 5.95, 0.61);
        Dot(snow, White, 23.2, 4.4, 0.66);
        Spark(snow, Frost, new Point(24.8, 8.5), 1.5);
    }

    private static void PaintForestOrnament(DrawingContext context)
    {
        Shape(context, 0xFF70A081, "M5.2,13.9 Q10.3,11.7 16,13.45 Q21.8,11.8 27.05,14.3 Q21.75,16.55 15.1,16 Q10.6,16.35 5.2,13.9 Z");
        Shape(context, Gradient(0xFF6CA486, 0xFF2C5954), "M10.45,2.9 L6.9,7.45 H8.35 L5.55,11.2 H7.3 L4.9,14.25 Q10.1,15.15 15.8,14 L13.18,11.2 H14.8 L12.28,7.45 H13.65 Z M22.25,4.2 L19,8.25 H20.4 L17.9,11.65 H19.5 L17.25,14.2 Q22,15.05 27.4,14.35 L24.8,11.65 H26.4 L24.05,8.25 H25.4 Z", Stroke(0xB27FAF8E, 0.62));
        Line(context, 0xBDE4D399, 0.72, "M13.45,16 Q15.8,14.35 17.75,14.2");
    }

    private static void PaintSunsetOrnament(DrawingContext context)
    {
        context.DrawEllipse(Gradient(0xFFFFE6A7, 0xFFF29F82), Stroke(0xEAFFF0BC, 0.6), new Point(17.2, 8.2), 5.4, 5.4);
        Line(context, 0xC9F0A496, 0.82, "M8.2,12.6 H24.9 M10.25,14.3 H20.4 M15.2,15.55 H23.1");
    }

    private static void PaintSwifts(DrawingContext context)
    {
        Shape(context, 0xFF583C60, "M7.4,5.9 Q10.8,4.9 13.7,7.8 Q15.65,5 19.05,4.96 Q15.7,6.2 14.25,9.03 L14.15,10.1 L13.15,9.15 Q11.75,7.17 7.4,5.9 Z M18.9,9.6 Q20.9,8.9 22.55,10.7 Q23.65,8.9 26.2,9 Q24,9.7 22.85,11.8 Q20.8,10.2 18.9,9.6 Z");
        Line(context, 0xF5FFD9B1, 0.58, "M10.4,6.3 Q12.45,6.8 13.7,7.95 M15.2,7 Q16.4,5.85 17.6,5.5");
    }

    private static void PaintPrism(DrawingContext context)
    {
        Shape(context, Gradient(0xFFF1FAFF, 0xFFA8B5EA, opal: true), "M16.2,2.35 L24.6,7.35 L20.75,14.6 L12.5,15.35 L7.8,8.1 Z", Stroke(0xFF7A9BC5, 0.82));
        Shape(context, 0xA6C3D7F2, "M7.8,8.1 L14.95,9.65 L12.5,15.35 Z M14.95,9.65 L24.6,7.35 L20.75,14.6 L12.5,15.35 Z");
        Shape(context, 0xAEFFF4FF, "M16.2,2.35 L20.1,6.5 L14.95,9.65 L7.8,8.1 Z");
        Line(context, 0xFFFFFFFF, 0.94, "M10.6,7.5 L16.1,3.7 L19,5.95 M14.95,9.65 L20,6.5 L22.7,7.2");
        Spark(context, White, new Point(23.55, 5.65), 1.7);
    }

    private static void PaintAuroraOrnament(DrawingContext body, DrawingContext ribbon)
    {
        Shape(body, Gradient(0xFF8A9BB8, 0xFF3D527B), "M3.9,14.1 L9.65,10 L12.2,11.9 L16.9,9.65 L19,11.35 L24,7.85 L28.3,12.35 L26.3,14.5 Q17.5,16.25 7.9,15.2 Z");
        Line(body, 0xCADEFEFA, 0.66, "M20.75,10.4 L24,7.85 L26.55,10.55 M8.75,10.6 L9.65,10 L11.3,11.2");
        Shape(ribbon, Gradient(0xCE627ED5, 0xF2B5F8D4), "M3.75,8.65 Q7.75,1.75 13.4,4.55 Q18.9,8.15 26.1,4.55 Q23.6,10.15 18.25,9.5 Q14.1,9 11.85,7.4 Q7.65,5.2 3.75,8.65 Z");
        Line(ribbon, 0xC6C1FFF1, 0.78, "M7.5,5.35 Q10,4 13.2,5.5 Q19.5,8.85 24.45,5.9");
    }

    private static void PaintSakuraOrnament(DrawingContext context)
    {
        Line(context, 0xFF87576D, 1.22, "M5.5,14.1 Q11.4,9.1 18.6,8.75 Q23.3,7.45 27.6,4.35 M10.7,10.7 Q11,7.1 8.45,5.7");
        Line(context, 0xFF985D70, 0.9, "M15.5,9.25 Q15.15,6.5 17.85,4.3 M19.15,8.55 Q22.45,10.65 25.2,9.75");
        Blossom(context, 8.1, 5.55, 1.05);
        Blossom(context, 11.9, 8.05, 0.99);
        Blossom(context, 17.55, 4.6, 1.16);
        Blossom(context, 19.95, 8, 0.87);
        Blossom(context, 25.1, 9.6, 1.03);
        Blossom(context, 26.9, 4.6, 0.91);
    }

    private static void PaintDunesOrnament(DrawingContext body, DrawingContext sun)
    {
        Shape(body, Gradient(0xFFF5C377, 0xFFD58D55), "M3.8,12.3 Q8.4,7.6 13.9,10.5 Q20.1,14.05 26.75,10.1 L28,12.4 Q22.95,15.35 15.05,14.7 Q7.3,14.7 3.8,12.3 Z");
        Shape(body, Gradient(0xFFE4A36D, 0xFFAF674F), "M5.25,14.05 Q10.55,14.55 16.9,12.15 Q22.55,10.1 27.7,12.35 L26.35,14.8 Q17.1,16.35 9.05,15.75 Z");
        Line(body, 0xF7FFCF95, 0.65, "M11.7,14.45 Q15.3,13.75 18.95,12.4 M20.9,13.4 Q23.3,12.4 25.1,12.85");
        PaintPalm(body);
        sun.DrawEllipse(Gradient(0xFFFFE9AE, 0xFFF2AB64), Stroke(0xB7F9D783, 0.65), new Point(19.35, 7.45), 4.3, 4.3);
    }

    private static void PaintSaturn(DrawingContext context)
    {
        Line(context, 0xC4BBACEA, 0.97, "M9.6,11.8 C8.2,10.2 14,7.2 18.3,5.9 C24.3,4.1 27.4,4.2 27.9,5.5");
        context.DrawEllipse(Gradient(0xFFEAC3FE, 0xFF6550AA), Stroke(0xD4E5BFFF, 0.69), new Point(18.7, 8.6), 5.35, 5.35);
        Line(context, 0x8EE9C6FF, 0.87, "M14.7,6.3 Q18.4,7.2 21.3,4.7 M14.1,10.2 Q18.3,11.3 23,7.5 M17.2,13 Q20.3,13.4 22.7,11.3");
        Line(context, 0xF4DFCDFB, 1.08, "M9.6,11.8 C11.1,14.1 21.8,11.2 26.8,7.6 Q28.6,6.3 27.9,5.5");
        Line(context, 0x9EF6CEFA, 0.51, "M10.1,13 Q14.5,14.4 22.4,11");
    }

    private static void PaintCityOrnament(DrawingContext context)
    {
        Shape(context, Gradient(0xFF758A9C, 0xFF3C5161), "M5.2,14.8 V10 H7.25 V8.95 H9.95 V13.1 H11.7 V7.95 H16.75 V13.4 H17.75 V5.1 H19.1 V3.35 H21 V5.1 H22.95 V13.1 H23.95 V11.1 H27 V14.8 Z", Stroke(0xC993A4B3, 0.63));
        Line(context, 0xDBACB6C2, 0.65, "M20.1,1.95 V3.55 M18.2,5.25 H22.4 M12.15,8.15 H16.25 M5.85,15.45 H26.8");
    }

    private static void PaintUmbrella(DrawingContext context, uint handle)
    {
        Line(context, handle, 1.15, "M20.35,8.1 V12.25 Q20.3,14.2 18.6,13.8 Q17.9,13.65 17.9,12.8");
        Shape(context, Gradient(0xFFFFEBA0, 0xFFE9A849), "M12.9,8.7 C14.15,2.3 24.9,1.5 27.1,8.55 Q24.9,7.6 22.65,8.85 Q20.05,7.75 17.6,8.9 Q15.25,8 12.9,8.7 Z", Stroke(0xFF745B4B, 0.55));
        Line(context, 0xFEFFEAB3, 0.67, "M14.4,7.15 Q15.95,4.65 19.2,4.15 M20.3,3.65 Q22.2,5.5 22.65,8.4");
        Dot(context, Ink(0xFFFFEAB5), 19.85, 3.64, 0.61);
    }

    private static void PaintKoiOrnament(DrawingContext context)
    {
        Shape(context, 0xFF74AB80, "M8.15,6.1 L5.25,5.1 Q5.9,2.3 9.9,3 Q11.8,3.45 11.35,5.25 Q10.6,6.8 8.15,6.1 Z M23.6,13.75 L26.2,12.5 Q29.3,12.85 27.7,14.8 Q25.85,16.65 22.95,14.9 Z");
        Shape(context, 0xFFED9EA6, "M6.35,5.05 L6.4,3.25 L7.75,4.05 L8.65,2.65 L9,3.85 L10.25,3.55 L9.45,5.05 Q8,6 6.35,5.05 Z");
        Line(context, 0xA872B5A2, 0.68, "M5.4,9.6 Q8.4,8 12,8.4 M18.1,14.65 Q22.15,15.45 24.45,14.3");
    }

    private static void PaintVinylOrnament(DrawingContext context)
    {
        var center = new Point(15.2, 8.5);
        context.DrawEllipse(Gradient(0xFF4F3B56, 0xFF271D30), Stroke(0xFFD19AAA, 0.78), center, 7.0, 7.0);
        var groove = Stroke(0x997D698A, 0.61);
        context.DrawEllipse(null, groove, center, 5.85, 5.85);
        context.DrawEllipse(null, groove, center, 4.55, 4.55);
        Line(context, 0xD0D899A6, 0.76, "M23.05,2.65 L24.8,2.65");
    }

    private static void PaintViaductOrnament(DrawingContext context)
    {
        Shape(context, Gradient(0xFFBEAA85, 0xFF706E67), "M3.3,12.35 H29 V16.8 H26.25 V15.6 Q23.85,13.1 21.4,15.6 V16.8 H18.35 V15.6 Q15.95,13.1 13.55,15.6 V16.8 H10.4 V15.6 Q8,13.1 5.55,15.6 V16.8 H3.3 Z", Stroke(0x95565958, 0.56));
        Line(context, 0xF4E9C597, 0.7, "M3.85,12.5 H28.45 M5.55,15.6 Q8,13.1 10.4,15.6 M13.55,15.6 Q15.95,13.1 18.35,15.6 M21.4,15.6 Q23.85,13.1 26.25,15.6");
    }

    private sealed record Ornament(DrawingGroup Body, DrawingGroup Motion);
}
