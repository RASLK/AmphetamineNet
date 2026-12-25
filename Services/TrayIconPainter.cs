using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace AmphetamineNet.Services;

internal enum TrayMark { Idle, Pending, Timed, Unlimited, Failed, Recovery, Paused, Process }

/// <summary>Only confirmed power requests may decorate a running session.</summary>
internal readonly record struct TrayVisual(TrayMark Mark, bool Display = false, bool Lid = false, bool Partial = false);

/// <summary>Draws the portable tray glyph and the panel preview.</summary>
public static class TrayIconPainter
{
    // The host scales the square to its own menu size. Design on a 20-unit grid.
    public const int MenuBarIconPixels = 66;
    private static readonly SKColor Ink = new(25, 28, 47);
    private static readonly SKColor Pearl = new(249, 249, 255);

    /// <summary>Builds a tray icon from the original public set of flags.</summary>
    public static WindowIcon CreateTrayIcon(bool active, bool timed, bool closedLid, bool displayAwake,
        bool warning = false, bool error = false) => CreateTrayIcon(new TrayVisual(
            error || (warning && !active) ? TrayMark.Failed : !active ? TrayMark.Idle :
            timed ? TrayMark.Timed : TrayMark.Unlimited, displayAwake, closedLid, warning));

    internal static WindowIcon CreateTrayIcon(TrayVisual visual)
    {
        using var stream = Render(visual);
        return new WindowIcon(stream);
    }

    internal static MemoryStream Render(TrayVisual visual) =>
        Render(TrayFrame.Create(visual, "light", null, false));

    internal static MemoryStream Render(TrayFrame frame)
    {
        using var bitmap = Draw(frame);
        var stream = new MemoryStream(2048);
        bitmap.Encode(stream, SKEncodedImageFormat.Png, 100);
        stream.Position = 0;
        return stream;
    }

    internal static Bitmap Preview(TrayFrame frame)
    {
        using var pixels = Draw(frame, OperatingSystem.IsMacOS());
        return new Bitmap(PixelFormat.Rgba8888, AlphaFormat.Premul, pixels.GetPixels(),
            new PixelSize(pixels.Width, pixels.Height), new Vector(96, 96), pixels.RowBytes);
    }

    internal static SKBitmap Draw(TrayFrame frame, bool wide = false)
    {
        var width = wide ? 60 : MenuBarIconPixels;
        var bitmap = new SKBitmap(width, wide ? 48 : MenuBarIconPixels, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(bitmap.Height / 20f);
        if (wide)
        {
            canvas.Translate(2.5f, 0);
        }
        var glow = frame.Glow / (float)TrayFrame.Peak;
        var hover = frame.Hover / (float)TrayFrame.Lift;
        var accent = Accent(frame);
        using var face = new SKPaint { IsAntialias = true, Color = accent };
        using var outline = new SKPaint
        {
            IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f,
            StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round, Color = Ink,
        };
        using var path = new SKPath();
        canvas.Save();
        canvas.Translate(0, frame.Running ? 0 : -.3f * hover);
        DrawGlyph(canvas, frame, face, outline, path, wide, glow, hover);
        canvas.Restore();
        return bitmap;
    }

    private static SKColor Accent(TrayFrame frame)
    {
        var screen = frame.Visual.Display && frame.Running;
        var accent = frame.Theme switch
        {
            "dark" => screen ? new SKColor(105, 227, 255) : new SKColor(196, 173, 255),
            "sunset" => screen ? new SKColor(255, 196, 123) : new SKColor(255, 139, 151),
            "forest" => screen ? new SKColor(187, 242, 119) : new SKColor(102, 230, 186),
            "newyear" => screen ? new SKColor(200, 228, 255) : new SKColor(132, 186, 255),
            "glass" => screen ? new SKColor(165, 221, 255) : new SKColor(181, 202, 240),
            "aurora" => screen ? new SKColor(169, 237, 218) : new SKColor(174, 178, 246),
            "ocean" => screen ? new SKColor(172, 238, 233) : new SKColor(120, 206, 232),
            "sakura" => screen ? new SKColor(255, 219, 231) : new SKColor(239, 177, 213),
            "dunes" => screen ? new SKColor(255, 222, 169) : new SKColor(240, 182, 134),
            "cosmos" => screen ? new SKColor(218, 198, 250) : new SKColor(188, 161, 231),
            "city" => screen ? new SKColor(196, 209, 234) : new SKColor(163, 182, 216),
            "rain" => screen ? new SKColor(202, 220, 239) : new SKColor(153, 182, 210),
            "koi" => screen ? new SKColor(210, 242, 200) : new SKColor(151, 218, 179),
            "vinyl" => screen ? new SKColor(244, 202, 223) : new SKColor(216, 152, 187),
            "rail" => screen ? new SKColor(212, 231, 210) : new SKColor(143, 197, 197),
            "balloon" => screen ? new SKColor(195, 234, 253) : new SKColor(144, 211, 243),
            "ink" => screen ? new SKColor(246, 232, 198) : new SKColor(219, 205, 178),
            _ => screen ? new SKColor(133, 188, 255) : new SKColor(170, 153, 255),
        };
        return Mix(accent, Pearl, .17f * frame.Glow / TrayFrame.Peak + .25f * frame.Hover / TrayFrame.Lift);
    }

    private static void DrawGlyph(SKCanvas canvas, TrayFrame frame, SKPaint face, SKPaint outline,
        SKPath path, bool wide, float glow, float hover)
    {
        var visual = frame.Visual;
        switch (visual.Mark)
        {
            case TrayMark.Idle:
                // The crescent is empty through the cutout on both light and dark menu bars.
                canvas.Save();
                canvas.RotateDegrees(14 * glow * (1 - hover) - 16 * hover, 10, 10);
                path.MoveTo(12, 1.4f);
                path.CubicTo(5, .1f, 1.4f, 5.2f, 1.4f, 10);
                path.CubicTo(1.4f, 20, 15.6f, 22.4f, 18.8f, 11.6f);
                path.CubicTo(11.9f, 14.5f, 7.3f, 6.3f, 12, 1.4f);
                path.Close();
                canvas.DrawPath(path, face);
                canvas.Save();
                canvas.ClipPath(path, antialias: true);
                TrayLandscape.DrawMotif(canvas, frame, new SKRect(1.35f, 1.15f, 19, 19), glow, .8f, fill: true);
                canvas.Restore();
                canvas.DrawPath(path, outline);
                canvas.Restore();
                canvas.Translate(15, 5);
                canvas.RotateDegrees(36 * glow + 45 * hover);
                canvas.Scale(.54f + .42f * glow + .12f * hover);
                path.Reset();
                path.AddPoly([new(0, -4), new(1.3f, -1.3f), new(4, 0), new(1.3f, 1.3f),
                    new(0, 4), new(-1.3f, 1.3f), new(-4, 0), new(-1.3f, -1.3f)]);
                canvas.DrawPath(path, outline);
                canvas.DrawPath(path, face);
                break;
            case TrayMark.Paused:
                for (var x = 2; x <= 12; x += 10)
                {
                    var bar = new SKRect(x, 2, x + 6, 18);
                    canvas.DrawRoundRect(bar, 2, 2, face);
                    canvas.DrawRoundRect(bar, 2, 2, outline);
                }
                break;
            case TrayMark.Process:
            case TrayMark.Timed:
            case TrayMark.Unlimited:
                canvas.Save();
                if (visual.Lid)
                {
                    DrawClosedLid(canvas, frame, face, outline, path, wide, glow, hover);
                }
                else
                {
                    DrawActive(canvas, frame, face, outline, glow, hover, wide);
                }
                canvas.Restore();
                if (visual.Partial)
                {
                    // Reserve the upper-right rim for the warning. Keep the centre at full scale.
                    canvas.Translate(wide ? 15.75f : 13.25f, .5f);
                    canvas.Scale(.86f, .77f);
                    outline.Color = Ink;
                    outline.StrokeWidth = 1.8f;
                    DrawWarning(canvas, face, outline);
                }
                break;
            case TrayMark.Pending:
                canvas.DrawRoundRect(new SKRect(1, 4, 19, 16), 6, 6, face);
                canvas.DrawRoundRect(new SKRect(1, 4, 19, 16), 6, 6, outline);
                face.Color = Ink;
                for (var x = 5; x <= 15; x += 5)
                {
                    canvas.DrawCircle(x, 10 + (x - 10) * (glow - .5f) * .68f, 1.45f, face);
                }
                break;
            case TrayMark.Failed:
            case TrayMark.Recovery:
                face.Color = Mix(new SKColor(255, 139, 143), Pearl, .25f * hover);
                path.AddPoly([new(6, 1), new(14, 1), new(19, 6), new(19, 14),
                    new(14, 19), new(6, 19), new(1, 14), new(1, 6)]);
                canvas.DrawPath(path, face);
                canvas.DrawPath(path, outline);
                outline.StrokeWidth = 2.3f;
                if (visual.Mark == TrayMark.Recovery)
                {
                    path.Reset();
                    path.MoveTo(8.5f, 4.5f);
                    path.LineTo(5, 8);
                    path.LineTo(8.5f, 11.5f);
                    path.MoveTo(5, 8);
                    path.LineTo(11.5f, 8);
                    path.CubicTo(16.2f, 8, 16.2f, 14.5f, 11.5f, 14.5f);
                    path.LineTo(9, 14.5f);
                    canvas.DrawPath(path, outline);
                }
                else
                {
                    canvas.DrawLine(6.6f, 6.6f, 13.4f, 13.4f, outline);
                    canvas.DrawLine(13.4f, 6.6f, 6.6f, 13.4f, outline);
                }
                break;
        }
    }

    private static SKColor Mix(SKColor start, SKColor end, float t) =>
        new((byte)(start.Red + (end.Red - start.Red) * t),
            (byte)(start.Green + (end.Green - start.Green) * t),
            (byte)(start.Blue + (end.Blue - start.Blue) * t));

    private static void DrawWarning(SKCanvas canvas, SKPaint face, SKPaint outline)
    {
        face.Color = new SKColor(255, 149, 53);
        var alert = new SKRect(2, 2, 5.9f, 11.6f);
        canvas.DrawRoundRect(alert, 1.8f, 1.8f, outline);
        canvas.DrawRoundRect(alert, 1.8f, 1.8f, face);
        canvas.DrawCircle(3.95f, 15.9f, 2.05f, outline);
        canvas.DrawCircle(3.95f, 15.9f, 2.05f, face);
    }

    /// <summary>Draw a monitor or a standalone symbol. Power contacts replace the stand.</summary>
    private static void DrawActive(SKCanvas canvas, TrayFrame frame, SKPaint face, SKPaint outline,
        float glow, float hover, bool wide)
    {
        var visual = frame.Visual;
        var mains = frame.Mains;
        var half = wide ? 12.5f : 10;
        var center = visual.Display || mains ? 7.9f : 10;
        var radius = mains ? 7 : 9;
        var accent = face.Color;
        if (visual.Display)
        {
            if (!mains)
            {
                outline.StrokeWidth = 5;
                canvas.DrawLine(10, 14, 10, 17.7f, outline);
                outline.StrokeWidth = 2.8f;
                outline.Color = Mix(accent, Pearl, .55f);
                canvas.DrawLine(10, 14, 10, 17.7f, outline);
                outline.Color = Ink;
                outline.StrokeWidth = 3.3f;
                canvas.DrawLine(5.35f, 18.2f, 14.65f, 18.2f, outline);
                outline.Color = Mix(accent, Pearl, .55f);
                outline.StrokeWidth = 1.4f;
                canvas.DrawLine(5.35f, 18.2f, 14.65f, 18.2f, outline);
            }
            var screen = new SKRect(10 - half + .85f, .9f, 10 + half - .85f, 15);
            if (frame.Theme == "glass")
            {
                using var lens = GlassGradient(screen.Top, screen.Bottom, accent);
                face.Shader = lens;
                canvas.DrawRoundRect(screen, 2.5f, 2.5f, face);
                face.Shader = null;
            }
            else
            {
                canvas.DrawRoundRect(screen, 2.5f, 2.5f, face);
            }
            canvas.Save();
            using var clip = new SKRoundRect(screen, 2.5f);
            canvas.ClipRoundRect(clip, antialias: true);
            // A translucent reflection travels across the glass without covering the symbol.
            var x = 10 - half - 4 + (2 * half + 14) * (glow * (1 - hover) + .66f * hover);
            outline.Color = Pearl.WithAlpha(125);
            outline.StrokeWidth = 5;
            canvas.DrawLine(x, 0, x - 7, 16, outline);
            if (visual.Mark != TrayMark.Timed)
            {
                TrayLandscape.DrawMotif(canvas, frame,
                    new SKRect(screen.Left + 1.05f, 3.2f, 8.75f, 12.35f), glow, .62f);
            }
            canvas.Restore();
            outline.Color = Ink;
            outline.StrokeWidth = 1.55f;
            canvas.DrawRoundRect(screen, 2.5f, 2.5f, outline);
        }
        else if (visual.Mark != TrayMark.Unlimited)
        {
            canvas.DrawCircle(10, center, radius, face);
            if (visual.Mark == TrayMark.Process)
            {
                using var clip = new SKPath();
                clip.AddCircle(10, center, radius - .75f);
                canvas.Save();
                canvas.ClipPath(clip, antialias: true);
                TrayLandscape.DrawMotif(canvas, frame,
                    new SKRect(10 - radius + 1, center - 4.8f, 8.4f, center + 4.8f), glow, .62f);
                canvas.Restore();
            }
            canvas.DrawCircle(10, center, radius, outline);
        }

        if (mains)
        {
            for (float x = 5.5f; x < 14; x += 6)
            {
                var pin = new SKRect(x, 14, x + 3, 19.45f);
                outline.StrokeWidth = 1;
                canvas.DrawRoundRect(pin, 1, 1, face);
                canvas.DrawRoundRect(pin, 1, 1, outline);
            }
        }

        canvas.Translate(10, center);
        if (visual.Mark == TrayMark.Process)
        {
            canvas.Translate(-.65f + 1.4f * glow * (1 - hover) + 1.4f * hover, 0);
            canvas.Scale(.94f + .08f * glow + .12f * hover);
            using var triangle = new SKPath();
            triangle.AddPoly([new(-2.8f, -4.1f), new(4.5f, 0), new(-2.8f, 4.1f)]);
            face.Color = Ink;
            canvas.DrawPath(triangle, face);
        }
        else if (visual.Mark == TrayMark.Timed)
        {
            var level = frame.Level;
            outline.StrokeWidth = 2.45f + .3f * hover;
            var angle = (40 * glow - 36 * hover) * MathF.PI / 180;
            var tip = new SKPoint(4.1f * MathF.Sin(angle), -4.1f * MathF.Cos(angle));
            var hourAngle = (30 - 36 * hover) * MathF.PI / 180;
            var hour = new SKPoint(4 * MathF.Cos(hourAngle), 4 * MathF.Sin(hourAngle));
            var h = (visual.Display ? 7 : radius) - 2.15f;
            var y = h * (1 - 2f * level / TrayFrame.Steps);
            if (level < TrayFrame.Steps)
            {
                canvas.Save();
                canvas.ClipRect(new SKRect(-half, -10, half, y));
                face.Color = Ink;
                if (visual.Display)
                {
                    canvas.DrawRoundRect(new SKRect(2.75f - half, -h, half - 2.75f, h), 1, 1, face);
                }
                else
                {
                    canvas.DrawCircle(0, 0, h, face);
                }
                canvas.Restore();
            }
            TrayLandscape.DrawDial(canvas, frame, h, half, glow);
            DrawHands(canvas, outline, tip, hour);
            if (level < TrayFrame.Steps)
            {
                // Invert the hands over the elapsed part so they stay visible at every level.
                canvas.ClipRect(new SKRect(-half, -10, half, y));
                if (frame.Theme == "newyear" || TrayLandscape.HasLandscapeDial(frame.Theme))
                {
                    // Keep the hands legible where a bright feature enters the elapsed part.
                    outline.StrokeWidth += 1.25f;
                    DrawHands(canvas, outline, tip, hour);
                    outline.StrokeWidth -= 1.25f;
                }
                outline.Color = Pearl;
                DrawHands(canvas, outline, tip, hour);
            }
        }
        else
        {
            var standalone = !visual.Display;
            var motion = glow * (1 - hover);
            var a = half - (standalone ? 2.8f : wide ? 4.7f : 3.65f);
            var b = (standalone ? 4.4f : 3.45f) + .65f * motion + .35f * hover;
            if (standalone)
            {
                // A faint halo leaves the standalone symbol distinct from the filled monitor.
                TrayLandscape.DrawMotif(canvas, frame, new SKRect(-8.1f, -8.2f, 2.2f, -2.35f), motion, .34f);
            }
            canvas.RotateDegrees((standalone ? 8 : 6) * motion - 11 * hover);
            using var ribbon = new SKPath();
            ribbon.MoveTo(0, 0);
            for (var side = -1; side <= 1; side += 2)
            {
                var x = a * side;
                ribbon.CubicTo(.5f * x, -1.52f * b, x, -1.18f * b, x, 0);
                ribbon.CubicTo(x, 1.18f * b, .5f * x, 1.52f * b, 0, 0);
            }
            ribbon.Close();
            outline.StrokeWidth = standalone ? 5.25f : 2.45f;
            canvas.DrawPath(ribbon, outline);
            if (standalone)
            {
                outline.Color = accent;
                outline.StrokeWidth = 3.35f;
                canvas.DrawPath(ribbon, outline);
                canvas.Translate(0, -.5f);
                outline.Color = Mix(accent, Pearl, .81f);
                outline.StrokeWidth = 2.25f;
                canvas.DrawPath(ribbon, outline);
            }
        }
    }

    /// <summary>The foreground edge is wider than the hinge. Its central cutout exposes the seam.</summary>
    private static void DrawClosedLid(SKCanvas canvas, TrayFrame frame, SKPaint face, SKPaint outline,
        SKPath path, bool wide, float glow, float hover)
    {
        var lit = frame.Visual.Display;
        var accent = face.Color;
        var front = wide ? 10.7f : 8.95f;
        var hinge = front - 2.7f;
        const float top = 3.55f;
        const float edge = 15.65f;
        const float lip = 18.1f;
        var left = 10 - front;
        var right = 10 + front;

        face.Color = new SKColor(21, 28, 43);
        canvas.DrawRoundRect(new SKRect(left, edge - 1.9f, right, lip), 2.1f, 2.1f, face);
        outline.Color = Mix(accent, Pearl, .36f);
        outline.StrokeWidth = .9f;
        canvas.DrawLine(left + 2.1f, lip - .55f, right - 2.1f, lip - .55f, outline);

        path.MoveTo(10 - hinge + 1.6f, top);
        path.LineTo(10 + hinge - 1.6f, top);
        path.QuadTo(10 + hinge - .15f, top, 10 + hinge + .38f, top + 1.35f);
        path.LineTo(right, edge - 2.2f);
        path.QuadTo(right + .8f, edge, right - 1.4f, edge);
        path.LineTo(12.4f, edge);
        path.CubicTo(11.45f, edge, 11.6f, edge - 1.2f, 10.62f, edge - 1.2f);
        path.LineTo(9.38f, edge - 1.2f);
        path.CubicTo(8.4f, edge - 1.2f, 8.55f, edge, 7.6f, edge);
        path.LineTo(left + 1.4f, edge);
        path.QuadTo(left - .8f, edge, left, edge - 2.2f);
        path.LineTo(10 - hinge - .38f, top + 1.35f);
        path.QuadTo(10 - hinge + .15f, top, 10 - hinge + 1.6f, top);
        path.Close();
        using (var shade = frame.Theme == "glass" && lit
            ? GlassGradient(top, edge, accent)
            : SKShader.CreateLinearGradient(new SKPoint(7, top), new SKPoint(14, edge),
                lit ? [Mix(accent, Pearl, .69f), accent, Mix(accent, Ink, .17f)]
                    : [Mix(Ink, accent, .29f), Mix(Ink, accent, .08f), new SKColor(13, 19, 34)], SKShaderTileMode.Clamp))
        {
            face.Shader = shade;
            canvas.DrawPath(path, face);
            face.Shader = null;
        }
        canvas.Save();
        canvas.ClipPath(path, antialias: true);
        TrayLandscape.DrawMotif(canvas, frame, new SKRect(left + 1.45f, 5.4f, 8.25f, edge - 1.2f),
            glow, lit ? .59f : .45f);
        canvas.Restore();
        outline.Color = lit ? Ink : Mix(accent, Pearl, .37f);
        outline.StrokeWidth = 1.15f;
        canvas.DrawPath(path, outline);

        outline.Color = lit ? Pearl.WithAlpha(180) : Mix(accent, Pearl, .42f).WithAlpha(122);
        outline.StrokeWidth = .67f;
        var reflection = (wide ? 8.45f : 7.1f) + 1.65f * glow + hover;
        canvas.DrawLine(10 - hinge + 1.45f, top + 1.18f, reflection, top + 1.18f, outline);

        if (frame.Visual.Mark == TrayMark.Timed)
        {
            var start = left + 2;
            var remaining = (right - left - 4) * frame.Level / TrayFrame.Steps;
            if (remaining > 0)
            {
                outline.Color = Mix(accent, Pearl, .62f);
                outline.StrokeWidth = 1;
                canvas.DrawLine(start, edge + .83f, start + remaining, edge + .83f, outline);
            }
        }
        if (frame.Mains)
        {
            face.Color = Mix(accent, Pearl, .6f);
            outline.Color = Ink;
            outline.StrokeWidth = .72f;
            for (float x = 4.65f; x < 14; x += 7.2f)
            {
                var contact = new SKRect(x, 16.7f, x + 3.5f, 19.7f);
                canvas.DrawRoundRect(contact, .75f, .75f, outline);
                canvas.DrawRoundRect(contact, .75f, .75f, face);
            }
        }

        canvas.Translate(10, 9.35f);
        var symbol = lit ? Ink : Mix(accent, Pearl, .87f);
        outline.Color = symbol;
        var motion = glow * (1 - hover);
        path.Reset();
        switch (frame.Visual.Mark)
        {
            case TrayMark.Unlimited:
                outline.StrokeWidth = 2.17f;
                var width = (wide ? 7.3f : 5.7f) + .25f * hover;
                var height = 2.75f + .24f * motion;
                path.MoveTo(0, 0);
                for (var side = -1; side <= 1; side += 2)
                {
                    var x = width * side;
                    path.CubicTo(.54f * x, -1.42f * height, x, -1.29f * height, x, 0);
                    path.CubicTo(x, 1.29f * height, .54f * x, 1.42f * height, 0, 0);
                }
                path.Close();
                canvas.DrawPath(path, outline);
                break;
            case TrayMark.Timed:
                outline.StrokeWidth = 1.22f;
                canvas.DrawCircle(0, 0, 3.85f, outline);
                outline.StrokeWidth = 1.48f;
                var angle = .62f * motion - .48f * hover;
                DrawHands(canvas, outline, new(2.42f * MathF.Sin(angle), -2.42f * MathF.Cos(angle)), new(2.22f, 1.26f));
                break;
            case TrayMark.Process:
                face.Color = symbol;
                var offset = .62f * motion + .55f * hover;
                path.MoveTo(-2.6f + offset, -3.55f);
                path.QuadTo(-2.6f + offset, -4.25f, -1.9f + offset, -3.85f);
                path.LineTo(4.05f + offset, -.52f);
                path.QuadTo(4.85f + offset, 0, 4.05f + offset, .52f);
                path.LineTo(-1.9f + offset, 3.85f);
                path.QuadTo(-2.6f + offset, 4.25f, -2.6f + offset, 3.55f);
                path.Close();
                canvas.DrawPath(path, face);
                break;
        }
    }

    private static SKShader GlassGradient(float top, float bottom, SKColor accent) =>
        SKShader.CreateLinearGradient(new SKPoint(4, top), new SKPoint(17, bottom),
            [new(246, 251, 255), new(185, 222, 251), new(241, 228, 254), Mix(accent, new(95, 155, 218), .4f)],
            [0, .35f, .65f, 1], SKShaderTileMode.Clamp);

    private static void DrawHands(SKCanvas canvas, SKPaint outline, SKPoint tip, SKPoint hour)
    {
        canvas.DrawLine(tip, SKPoint.Empty, outline);
        canvas.DrawLine(SKPoint.Empty, hour, outline);
    }
}
