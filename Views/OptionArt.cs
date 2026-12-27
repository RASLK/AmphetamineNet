using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace AmphetamineNet.Views;

internal enum OptionKind
{
    Display,
    Lid,
    Power,
}

/// <summary>Theme illustrations for the three power options.</summary>
internal sealed partial class OptionArt : Control
{
    private const double WidthInDips = 44;
    private const double HeightInDips = 40;

    private const int Light = 0;
    private const int Dark = 1;
    private const int NewYear = 2;
    private const int Forest = 3;
    private const int Sunset = 4;
    private const int Glass = 5;
    private const int Aurora = 6;
    private const int Ocean = 7;
    private const int Sakura = 8;
    private const int Dunes = 9;
    private const int Cosmos = 10;
    private const int City = 11;
    private const int Rain = 12;
    private const int Koi = 13;
    private const int Vinyl = 14;
    private const int Rail = 15;
    private const int Balloon = 16;
    private const int InkWash = 17;

    private static readonly Palette[] Palettes =
    [
        new(0xFF424380, 0xFF767BB5, 0xFFDCE0FD, 0xFF9EA8DB, 0xFFAAD1FA, 0xFFE2ECFF, 0xFF849CDC, 0xFF526BA7, 0xFF624DC5, 0xFFFFD595),
        new(0xFF272643, 0xFF7F76A9, 0xFFCFC5EE, 0xFF625C92, 0xFF302D67, 0xFF7C6BAC, 0xFF63589C, 0xFF3B376D, 0xFFC2B3FF, 0xFFEDE3FF),
        new(0xFF1C345F, 0xFF7FA4D3, 0xFFE3F0FF, 0xFF6086B6, 0xFF25487E, 0xFF9FC3F1, 0xFF6D96C7, 0xFF345D91, 0xFFB0D8FF, 0xFFF1F6FF),
        new(0xFF1E453F, 0xFF72A985, 0xFFDAF1CE, 0xFF69977F, 0xFF477E69, 0xFFB7CF9B, 0xFF659A76, 0xFF2D645A, 0xFFBFEF9C, 0xFFF3EDA5),
        new(0xFF602F54, 0xFFAA637A, 0xFFFDDAD1, 0xFFCB8797, 0xFFBF7FAD, 0xFFFFC7A0, 0xFFAD698C, 0xFF79485E, 0xFFA7355C, 0xFFFFE3A9),
        new(0xFF426C99, 0xFF7DA7CB, 0xFFF6FCFF, 0xFFA8C7E4, 0xFFA5C6EB, 0xFFE8F6FE, 0xFF9ABCE4, 0xFF5D87B5, 0xFF456CAF, 0xFFF4E8FB, opal: true),
        new(0xFF3B4269, 0xFF8DAEC7, 0xFFABB6D3, 0xFF505A8B, 0xFF1E2249, 0xFF536886, 0xFF5C7A9B, 0xFF343E67, 0xFFB8FBE2, 0xFFCAFFEF),
        new(0xFF255E77, 0xFF64B2C1, 0xFFDAFBF3, 0xFF5CABC1, 0xFF8BDDDC, 0xFFEAFBE9, 0xFF66BFC6, 0xFF337F9C, 0xFF076C80, 0xFFF3FFF7),
        new(0xFF794862, 0xFFBA7E96, 0xFFFFF1F4, 0xFFD59AB4, 0xFFFADEE9, 0xFFFFF4E9, 0xFFDAADBF, 0xFFAF7694, 0xFF934265, 0xFFFFF9EA),
        new(0xFF86503C, 0xFFB37753, 0xFFFFE6B9, 0xFFD48F66, 0xFFF9C784, 0xFFFEE6AE, 0xFFD89A63, 0xFFAD684F, 0xFF973E26, 0xFFFFF2BF),
        new(0xFF47406E, 0xFF9291C8, 0xFFCABDE8, 0xFF7465A0, 0xFF221B40, 0xFF4A3A6B, 0xFF73609B, 0xFF3D325F, 0xFFF3C7FA, 0xFFFFE3FA),
        new(0xFF364554, 0xFF8EA3AF, 0xFFBCC7CE, 0xFF5E7486, 0xFF1E2A40, 0xFF536379, 0xFF607588, 0xFF394958, 0xFFFFC57D, 0xFFFFEDB1),
        new(0xFF344859, 0xFF9EB6C7, 0xFFC1D3DF, 0xFF607C94, 0xFF25364B, 0xFF637E91, 0xFF59768A, 0xFF38556D, 0xFFFBE28A, 0xFFFFEAA3),
        new(0xFF2D6359, 0xFF75A99A, 0xFFFFF8E8, 0xFF89BEAD, 0xFFC3E4CA, 0xFF5A9B8B, 0xFF89B9A6, 0xFF4E897F, 0xFF1D7468, 0xFFFFF7D9),
        new(0xFF4F263F, 0xFFA97889, 0xFFE0BCC5, 0xFF91566B, 0xFF321F38, 0xFF63344A, 0xFF865972, 0xFF613D55, 0xFFFBC0A5, 0xFFFFD5BB),
        new(0xFF304E56, 0xFF80A9A2, 0xFFD3DCD6, 0xFF5B8684, 0xFF324B57, 0xFFD79265, 0xFF707C78, 0xFF435F63, 0xFFFFD985, 0xFFFBE3AB),
        new(0xFF365F82, 0xFF78A5C3, 0xFFF1FAFA, 0xFF9AC8D9, 0xFF70ADD5, 0xFFF4F4ED, 0xFF91BDD3, 0xFF5F8EA9, 0xFF2D6891, 0xFFFFE5CB),
        new(0xFF4D5250, 0xFFA8A49A, 0xFFFFF9ED, 0xFFBCB4A7, 0xFFFFF6E2, 0xFFE4DBCD, 0xFFADA99C, 0xFF747C78, 0xFF903F38, 0xFFFFE3C0),
    ];

    private static readonly Artwork?[,] Cache = new Artwork?[Palettes.Length, 3];
    private static readonly Scene?[] Scenes = new Scene?[Palettes.Length];
    private static readonly Ornament?[] Ornaments = new Ornament?[Palettes.Length];
    private static readonly IBrush White = Ink(0xFFF6FFFF);
    private static readonly IBrush Ice = Ink(0xFFDBEDFF);
    private static readonly IBrush Frost = Ink(0xA6E5FFFF);
    private static readonly DrawingGroup Sleigh = PaintSleigh();
    private static readonly Flake[] Flakes =
    [
        new(9.6, 0.13, 0.7), new(10.3, 0.97, 0.48), new(8.4, 1.94, 0.68),
        new(11.1, 2.64, 0.55), new(7.7, 3.64, 0.52), new(9.3, 4.31, 0.7),
        new(6.1, 4.75, 0.52), new(10.7, 5.37, 0.49), new(8.9, 5.92, 0.55),
        new(5.2, 0.92, 0.44), new(6.3, 2.49, 0.54), new(5.7, 3.42, 0.43),
    ];
    private static DrawingGroup? _stillSnow;

    private int _theme;
    private OptionKind _kind;
    private bool _enabled;
    private double _hover;
    private double _phase;
    private double _power;
    internal double Hover => _hover;
    internal bool IsOn => _enabled;

    public OptionArt()
    {
        IsHitTestVisible = false;
    }

    internal void Update(string theme, OptionKind kind, bool enabled, double hover, double phase, double? power = null) =>
        Update(ThemeIndex(theme), kind, enabled, hover, phase, power);

    internal static int ThemeIndex(string theme) => theme switch
    {
        "dark" => Dark,
        "newyear" => NewYear,
        "forest" => Forest,
        "sunset" => Sunset,
        "glass" => Glass,
        "aurora" => Aurora,
        "ocean" => Ocean,
        "sakura" => Sakura,
        "dunes" => Dunes,
        "cosmos" => Cosmos,
        "city" => City,
        "rain" => Rain,
        "koi" => Koi,
        "vinyl" => Vinyl,
        "rail" => Rail,
        "balloon" => Balloon,
        "ink" => InkWash,
        _ => Light,
    };

    internal void Update(int index, OptionKind kind, bool enabled, double hover, double phase, double? power = null)
    {
        var amount = double.IsFinite(hover) ? Math.Clamp(hover, 0, 1) : 0;
        var progress = amount > 0 && double.IsFinite(phase) ? Math.Clamp(phase, 0, 1) : 0;
        var strength = power ?? (enabled ? 1 : 0);
        if (_theme == index && _kind == kind && _enabled == enabled && _hover == amount && _phase == progress && _power == strength)
        {
            return;
        }

        _theme = index;
        _kind = kind;
        _enabled = enabled;
        _hover = amount;
        _phase = progress;
        _power = strength;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        using var clip = context.PushClip(new Rect(0, 0, WidthInDips, HeightInDips));
        var art = Cache[_theme, (int)_kind] ??= PaintArtwork(_theme, _kind);
        var palette = Palettes[_theme];
        if (_hover > 0)
        {
            using var fade = context.PushOpacity(_hover);
            context.DrawEllipse(palette.HoverGlow, null, new Point(22, 21), 20, 17);
        }
        if (_power > 0)
        {
            using var fade = context.PushOpacity(_power);
            context.DrawEllipse(palette.Glow, null, new Point(22, 22), 17, 15);
        }

        art.Body.Draw(context);
        if (_power > 0)
        {
            using var fade = context.PushOpacity(_power);
            art.Enabled.Draw(context);
        }

        switch (_kind)
        {
            case OptionKind.Display when _theme == NewYear:
                DrawSnow(context);
                break;
            case OptionKind.Display:
                DrawScene(context);
                break;
            case OptionKind.Lid when _theme == NewYear:
                DrawSleigh(context);
                break;
            case OptionKind.Lid:
                DrawOrnament(context);
                break;
            case OptionKind.Power:
                DrawOrnament(context);
                DrawCurrent(context, palette);
                break;
        }

        art.Front.Draw(context);
    }

    private static Artwork PaintArtwork(int theme, OptionKind kind)
    {
        var art = new Artwork(new DrawingGroup(), new DrawingGroup(), new DrawingGroup());
        using var body = art.Body.Open();
        using var enabled = art.Enabled.Open();
        using var front = art.Front.Open();
        var palette = Palettes[theme];
        switch (kind)
        {
            case OptionKind.Display when theme == NewYear:
                PaintGlobe(body, enabled, front, palette);
                break;
            case OptionKind.Display:
                PaintDisplay(body, enabled, front, palette, theme);
                break;
            case OptionKind.Lid:
                PaintLaptop(body, enabled, front, palette);
                break;
            case OptionKind.Power:
                PaintPlug(body, enabled, front, palette);
                break;
        }

        return art;
    }

    private static void PaintGlobe(DrawingContext body, DrawingContext enabled, DrawingContext front, Palette palette)
    {
        var globe = new Point(22, 16.7);
        body.DrawEllipse(Ink(0x574469A6), null, new Point(22, 36.1), 13, 1.8);
        Shape(body, palette.Body, "M13,29.3 Q22,31.8 31,29.3 L34.1,34.4 Q34.8,36.3 32.5,36.6 Q22,39 11.5,36.6 Q9.2,36.1 9.9,34.4 Z", palette.Edge);
        body.DrawEllipse(Gradient(0xFF224581, 0xFF78A5DF), Stroke(0xFFD5E9FF, 0.9), globe, 13.7, 13.7);
        body.DrawEllipse(Glow(0xB6204C8A), null, new Point(24, 11), 11.5, 9.5);
        Shape(body, 0x6EB0D7FF, "M10,19 Q13,15 18,17 Q25,20 33,12 L35,14 Q27,22 18,20 Q12,19 10,21 Z");
        Shape(body, 0xB54C79B1, "M10.2,22 L15.6,17.4 L20,21 L27.3,16.3 L34.7,22 Q32,29.7 22,30 Q13,29.3 10.2,22 Z");
        Shape(body, 0xFFE8F2FF, "M11.5,25 Q17,21.6 24,23.5 Q30,24.3 33.5,23.4 Q31,29.8 22,30.1 Q15,29.5 11.5,25 Z");
        Shape(body, 0xFFA8C5E8, "M14,27 Q20,24.2 26,26 Q29,27 32,26.8 Q28.6,30 22,30 Q17,30 14,27 Z");
        Shape(body, 0xFF395D8D, "M12.5,24.2 L15.8,15.5 L19,24 Z M27.3,24.4 L30.1,17.3 L33.5,24.4 Z");
        Shape(body, 0xFF2B456A, "M21,24 V27 H23 V24 Z");
        Shape(body, Gradient(0xFF507CB2, 0xFF1B3B63), "M22,9 L17.5,16.8 H19 L15.7,21.7 H17.5 L14.5,25.1 Q22,27 29.5,25 L26.5,21.7 H28.3 L25,16.8 H26.5 Z");
        Shape(body, 0xFFD0E4FA, "M22,10 L20.2,14.4 Q22,13.8 23.7,15.2 Z M18.1,18.6 Q21.5,18.5 25.9,19.5 L27,21 Q22,20.7 17.2,20.4 Z M16.4,23.4 Q20,22.7 23.4,23.5 Q26,24 27.5,23.7 L28.3,25.1 Q23,26 20,24.7 Q17.7,24.1 15.5,24.8 Z");
        Dot(body, Ink(0xFFE4758F), 21, 17.6, 0.83);
        Dot(body, Ink(0xFFE9869A), 24.9, 21.3, 0.85);
        Dot(body, Ink(0xFFD6EBFF), 19.5, 22.1, 0.66);

        enabled.DrawEllipse(Glow(0x839ECCFF), null, new Point(22, 21.7), 11.1, 8.3);
        Spark(enabled, Ice, new Point(22, 9.5), 2.7);
        Dot(enabled, White, 20.2, 16.2, 0.65);
        Dot(enabled, White, 24.7, 19.9, 0.74);
        Dot(enabled, White, 17.3, 24, 0.63);
        Line(enabled, 0xFFB5D9FF, 1.25, "M18,34.5 Q22,35.6 26,34.5");

        Line(front, 0xDCF5F9FF, 1.15, "M11.4,13.7 C12.1,10.6 14.5,8.1 17.7,7");
        Line(front, 0x6CEAF3FF, 0.9, "M32.3,19.7 Q31.9,22.4 30.1,24.5");
        Line(front, 0xA6DEEFFF, 0.85, "M12.8,32.4 Q22,35 31.2,32.4");
        Dot(front, White, 19.4, 6.7, 0.58);
    }

    private static void PaintDisplay(DrawingContext body, DrawingContext enabled, DrawingContext front, Palette p, int theme)
    {
        body.DrawEllipse(p.Shadow, null, new Point(22, 35.5), 15, 2.2);
        Shape(body, p.Body, "M19,26 H25 L26,33 H29 Q30,33 30,35 H14 Q14,33 15,33 H18 Z", p.Edge);
        var frameRadius = theme is Glass or Balloon ? 5 : theme is City or Vinyl or InkWash ? 2 : 3.4;
        body.DrawRectangle(p.Body, p.Edge, new Rect(4.5, 6.3, 35, 23), frameRadius, frameRadius);
        body.DrawRectangle(p.Sky, p.ThinEdge, new Rect(7, 8.8, 30, 17), 1.7, 1.7);
        Line(front, 0xBBF9FCFF, 0.9, "M6.5,9 Q7.3,7.8 9.5,7.8 H24 M15.2,34.8 H28.8");
        Line(front, p.ThinEdge, "M13.5,27.5 H20 M25.8,27.5 H36.2");
        enabled.DrawRectangle(p.Accent, null, new Rect(24.4, 26.65, 12, 1.7), 0.85, 0.85);
        Dot(enabled, White, 35.6, 27.5, 0.85);
    }

    private static void PaintLaptop(DrawingContext body, DrawingContext enabled, DrawingContext front, Palette p)
    {
        body.DrawEllipse(p.Shadow, null, new Point(22, 35), 18.5, 2);
        Shape(body, p.Near, "M4.6,30 L10.75,24.25 Q11.65,23.5 13.2,23.5 H32.3 Q33.85,23.5 34.8,24.4 L39.4,30.05 V32.25 Q39.35,34.4 36.7,34.45 H7.55 Q4.6,34.4 4.6,32.15 Z", p.Edge);
        Shape(body, p.Body, "M5.2,29.6 L10.9,24.35 Q11.75,23.55 13.5,23.55 H32.15 Q33.7,23.55 34.6,24.4 L38.85,29.65 Q39.8,31.25 36.9,31.5 H7.3 Q4.15,31.35 5.2,29.6 Z", p.Edge);
        Line(front, 0xBCEBFCFF, 0.86, "M7.5,28.7 L11.55,25.25 Q12.4,24.45 14.2,24.45 H28.6 M7.25,32 H36.6");
        Shape(body, p.Port, "M16.85,31.55 H27.25 L25.65,33 H18.35 Z");
        Shape(body, p.Sky, "M17.65,26 H26.35 L28.05,28.35 Q28.35,29.05 27.05,29.05 H16.75 Q15.95,29.05 16.35,28.4 Z", p.ThinEdge);
        Line(body, p.ThinEdge, "M18.6,27.55 H25.25");
        enabled.DrawEllipse(p.Glow, null, new Point(22, 27.4), 12, 4.7);
        enabled.DrawRectangle(p.Accent, null, new Rect(17.65, 26.4, 8.6, 2.15), 0.85, 0.85);
        Line(enabled, 0xE0FFFAF1, 0.77, "M19.4,27.45 H24.5");
        Dot(enabled, p.Sun, 34, 33.15, 1);
    }

    private static DrawingGroup PaintSleigh()
    {
        var scene = new DrawingGroup();
        using var context = scene.Open();
        Line(context, 0x9CCDE4FF, 0.72, "M4,16.5 L7.7,16 M5.8,13.7 L8.6,13.2 M16,16.1 Q23,16.4 29,11.5");
        Shape(context, 0xFFCA526E, "M10,13.4 Q13,15.8 18.6,14.2 L21.5,12 L21.8,15.6 Q17,18.2 11.5,17.1 Z", Stroke(0xFF863856, 0.5));
        Line(context, 0xFFE3EFFF, 0.75, "M12.3,17.1 L11.8,18.3 M18.3,16.8 L18.8,17.5 M9.8,18.1 Q13.1,19.2 18.5,17.8 Q20.5,17.3 21.2,16.4");
        Shape(context, 0xFFDA5570, "M12,14.5 Q12.5,11.2 14.7,10.5 Q16.7,10.7 17.1,13.8 L19,14.3 L17.6,15.7 Z M13,10.9 Q13.1,7.7 15.2,7.2 Q15.8,7.2 16.9,8.7 L15.5,9.3 L16.5,10.7 Z");
        Shape(context, 0xFFF4F6FF, "M13.5,10 L16.2,9.4 L17,10.9 Q16.9,12.2 15.7,12.5 L14.5,11.4 Z");
        Dot(context, Ink(0xFFF4F7FF), 16.9, 8.2, 0.7);
        Shape(context, 0xFFE3AE8B, "M27.2,11.7 Q29.6,9.8 33,10.4 L34.5,7.4 L36.5,7.5 L37,9.1 Q36.1,10 35,9.5 L34.3,12.9 L32.3,14.1 Q28.7,14.7 27.2,13.2 L25.8,13.5 Z", Stroke(0xFF523849, 0.55));
        Line(context, 0xFFEDD3B6, 0.72, "M29.2,13.7 L28.6,15.2 L26.4,16 M33,13.5 L33.7,14.2 L36.5,14.1 M35,7.3 L35.7,5.1 L35.4,3.8 M35.7,5.3 L37,4.6 M34.7,7.4 L33.3,5.9 L33.6,4.9");
        Dot(context, Ink(0xFFF97383), 36.9, 8.9, 0.63);
        Spark(context, Frost, new Point(39.2, 12.8), 1.3);
        return scene;
    }

    private static void PaintPlug(DrawingContext body, DrawingContext enabled, DrawingContext front, Palette p)
    {
        var offset = Matrix.CreateTranslation(-6, 2);
        using var position = body.PushTransform(offset);
        body.DrawEllipse(p.Shadow, null, new Point(24, 34.8), 15.5, 1.9);
        Line(body, p.EdgeColor, 2.15, "M21.8,27.1 V31 Q21.8,35.2 26.4,35.2 H33.4 Q37.5,35.2 37.5,31.5 Q37.5,29.1 35,28.4");
        Line(body, p.Rim, 0.75, "M23,33.3 Q24.2,34.5 26.6,34.5 H33.2 Q36.9,34.5 36.9,31.7");
        body.DrawRectangle(p.Body, p.ThinEdge, new Rect(15.8, 7.4, 3.6, 10.2), 1.2, 1.2);
        body.DrawRectangle(p.Body, p.ThinEdge, new Rect(24.6, 7.4, 3.6, 10.2), 1.2, 1.2);
        Shape(body, p.Body, "M13.5,14.7 Q22,13.3 30.5,14.7 L29.4,23.3 Q28.2,26.2 25.1,26.6 L24.4,30.2 H19.6 L18.9,26.6 Q15.8,26.2 14.6,23.3 Z", p.Edge);
        Shape(body, p.Port, "M22.9,16.4 L17.9,21.8 H21.3 L20.1,25.3 L26.2,19.5 H22.9 Z");
        Line(body, 0xAFF6FEFF, 0.8, "M16.8,9 V12 M25.8,9 V12 M15,16.5 Q18,15.2 21.4,15.6");
        using var powered = enabled.PushTransform(offset);
        using var finish = front.PushTransform(offset);
        Shape(enabled, p.Accent, "M23,16.9 L18.6,21.4 H21.9 L21,24.1 L25.6,19.9 H22.5 Z");
        Line(enabled, 0xCFFFFAF0, 0.8, "M22.2,17.8 L19.7,20.55 H21.6");
        Dot(enabled, p.Sun, 26.65, 24.2, 0.95);
        Line(front, 0x81F5FFFF, 0.62, "M16.5,24 Q17.8,25.5 19.1,25.6 M28.6,22.8 L28.3,24");
    }

    private void DrawSnow(DrawingContext context)
    {
        using var strength = context.PushOpacity(0.69 + 0.31 * _power);
        var travel = _hover * _phase;
        if (travel == 0)
        {
            if (_stillSnow is null)
            {
                _stillSnow = new DrawingGroup();
                using var snow = _stillSnow.Open();
                PaintFlakes(snow, 0);
            }

            _stillSnow.Draw(context);
            return;
        }

        PaintFlakes(context, travel);
    }

    private static void PaintFlakes(DrawingContext context, double travel)
    {
        var fall = 0.65 * Math.Sin(Math.PI * travel);
        foreach (var flake in Flakes)
        {
            var spin = flake.Angle + travel * (2.7 + 0.46 * Math.Sin(4.5 * travel + flake.Angle));
            var column = Math.Cos(spin) * flake.Orbit;
            var row = Math.Sin(spin) * flake.Orbit * (0.87 + travel * 0.11) + fall;
            Dot(context, White, 22 + column, 17 + row, flake.Radius);
        }
    }

    private void DrawSleigh(DrawingContext context)
    {
        var travel = _hover * _phase;
        DrawPose(context, Sleigh, new Point(20, 13), -0.07 * travel, 2.7 * travel, 3.7 - 3.4 * travel);
    }

    private void DrawCurrent(DrawingContext context, Palette palette)
    {
        if (_hover > 0)
        {
            var motif = SwitchMotifs[_theme];
            var point = new Point(20.7 + (7.6 + motif.Slide) * _phase, 36.6 + 0.18 * motif.Rise * _phase);
            using var strength = context.PushOpacity(_hover);
            context.DrawEllipse(palette.Glow, null, point, 4.1, 2.4);
            using var drift = context.PushTransform(Matrix.CreateRotation(motif.Turn * _phase) *
                Matrix.CreateScale(0.52, 0.24) * Matrix.CreateTranslation(point.X, point.Y));
            context.DrawGeometry(null, palette.CableLight, SwitchGeometry(_theme));
        }
    }

    private static void Dot(DrawingContext context, IBrush brush, double x, double y, double radius) =>
        context.DrawEllipse(brush, null, new Point(x, y), radius, radius);

    private static void Spark(DrawingContext context, IBrush brush, Point center, double radius)
    {
        var shape = new StreamGeometry();
        using (var path = shape.Open())
        {
            path.BeginFigure(new Point(center.X, center.Y - radius), true);
            path.QuadraticBezierTo(center, new Point(center.X + radius * 0.78, center.Y));
            path.QuadraticBezierTo(center, new Point(center.X, center.Y + radius));
            path.QuadraticBezierTo(center, new Point(center.X - radius * 0.78, center.Y));
            path.QuadraticBezierTo(center, new Point(center.X, center.Y - radius));
            path.EndFigure(true);
        }

        context.DrawGeometry(brush, null, shape);
    }

    private static void Shape(DrawingContext context, uint color, string path, IPen? edge = null) => Shape(context, Ink(color), path, edge);

    private static void Shape(DrawingContext context, IBrush brush, string path, IPen? edge = null) =>
        context.DrawGeometry(brush, edge, StreamGeometry.Parse(path));

    private static void Line(DrawingContext context, uint color, double width, string path) => Line(context, Stroke(color, width), path);

    private static void Line(DrawingContext context, IPen pen, string path) =>
        context.DrawGeometry(null, pen, StreamGeometry.Parse(path));

    private static ImmutableSolidColorBrush Ink(uint color) => new(color);

    private static ImmutablePen Stroke(uint color, double width) => new(color, width, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);

    private static IBrush Gradient(uint top, uint bottom, bool opal = false)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = RelativePoint.TopLeft,
            EndPoint = RelativePoint.BottomRight,
            GradientStops = { new(Color.FromUInt32(top), 0), new(Color.FromUInt32(bottom), 1) },
        };
        if (opal)
        {
            brush.GradientStops.Insert(1, new GradientStop(Color.FromUInt32(0xFFE3DEF8), 0.52));
        }

        return brush.ToImmutable();
    }

    private static IBrush Glow(uint color) => new RadialGradientBrush
    {
        GradientStops =
        {
            new(Color.FromUInt32(color), 0),
            new(Color.FromUInt32((color & 0xFFFFFFu) | ((color >> 25) << 24)), 0.47),
            new(Color.FromUInt32(color & 0xFFFFFFu), 1),
        },
    }.ToImmutable();

    private readonly record struct Flake(double Orbit, double Angle, double Radius);

    private sealed record Artwork(DrawingGroup Body, DrawingGroup Enabled, DrawingGroup Front);

    private sealed record Scene(DrawingGroup Back, DrawingGroup Motion, DrawingGroup Detail, DrawingGroup Front);

    private sealed class Palette(uint edge, uint rim, uint top, uint bottom, uint skyTop, uint skyBottom,
        uint distant, uint near, uint accent, uint sun, bool opal = false)
    {
        public uint EdgeColor { get; } = edge;
        public uint Rim { get; } = rim;
        public IPen Edge { get; } = Stroke(edge, 1.15);
        public IPen ThinEdge { get; } = Stroke(edge, 0.65);
        public IBrush Port { get; } = Ink(edge);
        public IBrush Body { get; } = Gradient(top, bottom, opal);
        public IBrush Sky { get; } = Gradient(skyTop, skyBottom);
        public IBrush Distant { get; } = Ink(distant);
        public IBrush Near { get; } = Ink(near);
        public IBrush Shadow { get; } = Ink(edge & 0xFFFFFFu | 0x55000000u);
        public IBrush Accent { get; } = Ink(accent);
        public IBrush Sun { get; } = Ink(sun);
        public IPen CableLight { get; } = Stroke(sun, 1.6);
        public IBrush Glow { get; } = OptionArt.Glow(accent & 0xFFFFFFu | 0x70000000u);
        public IBrush HoverGlow { get; } = OptionArt.Glow(rim & 0xFFFFFFu | 0x4C000000u);
    }
}
