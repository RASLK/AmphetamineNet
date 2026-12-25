using SkiaSharp;

namespace AmphetamineNet.Services;

/// <summary>Draws the theme details within the existing tray silhouettes.</summary>
internal static class TrayLandscape
{
    private static readonly SKColor[] SceneFade = [SKColors.Transparent, SKColors.White, SKColors.White, SKColors.Transparent];
    private static readonly float[] SceneFadeStops = [0, .13f, .82f, 1];
    private static readonly SKShader HorizontalFade = MakeFade(new SKPoint(16, 0));
    private static readonly SKShader VerticalFade = MakeFade(new SKPoint(0, 12));

    internal static bool HasLandscapeDial(string theme) =>
        theme is "aurora" or "ocean" or "sakura" or "dunes" or "cosmos" or "city"
            or "rain" or "koi" or "vinyl" or "rail" or "balloon" or "ink";

    internal static void DrawMotif(SKCanvas canvas, TrayFrame frame, SKRect bounds, float glow, float opacity,
        bool fill = false)
    {
        canvas.Save();
        canvas.Translate(bounds.Left, bounds.Top);
        canvas.Scale(bounds.Width / 16, bounds.Height / 12);
        var scene = new SKRect(0, 0, 16, 12);
        canvas.ClipRect(scene);
        using var layer = new SKPaint { Color = SKColors.White.WithAlpha((byte)(255 * opacity)) };
        canvas.SaveLayer(scene, layer);
        using var paint = new SKPaint
        {
            IsAntialias = true, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round,
        };
        using var path = new SKPath();
        var elapsed = 1 - (float)frame.Level / TrayFrame.Steps;
        switch (frame.Theme)
        {
            case "aurora":
                Aurora(canvas, paint, path, glow, elapsed);
                break;
            case "ocean":
                Ocean(canvas, paint, path, glow, elapsed);
                break;
            case "sakura":
                Sakura(canvas, paint, path, glow, elapsed);
                break;
            case "dunes":
                Dunes(canvas, paint, path, glow, elapsed);
                break;
            case "cosmos":
                Cosmos(canvas, paint, glow, elapsed);
                break;
            case "city":
                City(canvas, paint, glow, elapsed);
                break;
            case "rain":
                Rain(canvas, paint, path, glow, elapsed);
                break;
            case "koi":
                Koi(canvas, paint, path, glow, elapsed);
                break;
            case "vinyl":
                Vinyl(canvas, paint, path, glow, elapsed);
                break;
            case "rail":
                Rail(canvas, paint, path, glow, elapsed);
                break;
            case "balloon":
                Balloon(canvas, paint, path, glow, elapsed);
                break;
            case "ink":
                InkWash(canvas, paint, path, glow, elapsed);
                break;
            default:
                ClassicMotif(canvas, paint, path, frame.Theme, glow, elapsed);
                break;
        }
        if (!fill)
        {
            // Fade the miniature into the glyph surface and keep the negative space around the symbols.
            paint.BlendMode = SKBlendMode.DstIn;
            paint.Color = SKColors.White;
            paint.Shader = HorizontalFade;
            canvas.DrawRect(scene, paint);
            paint.Shader = VerticalFade;
            canvas.DrawRect(scene, paint);
        }
        canvas.Restore();
        canvas.Restore();
    }

    private static SKShader MakeFade(SKPoint end) =>
        SKShader.CreateLinearGradient(SKPoint.Empty, end, SceneFade, SceneFadeStops, SKShaderTileMode.Clamp);

    private static void Aurora(SKCanvas canvas, SKPaint paint, SKPath path, float glow, float elapsed)
    {
        Sky(canvas, paint, new(36, 36, 95), new(71, 86, 147));
        var arch = 2.5f * glow - 2.4f * elapsed;
        path.MoveTo(-1, 8.8f);
        path.CubicTo(3.1f, 4.8f + arch, 5.4f, 6.5f + arch, 9.2f, 4.5f + arch);
        path.CubicTo(12.1f, 3.2f + arch, 13.3f, .8f, 17, .7f);
        path.LineTo(17, 3.3f);
        path.CubicTo(12, 3.6f, 11.6f, 6.4f + arch, 8.1f, 7.1f + arch);
        path.CubicTo(4.2f, 7.9f + arch, 2.1f, 6.5f + arch, -1, 10.8f);
        path.Close();
        paint.Color = new SKColor(131, 255, 202);
        canvas.DrawPath(path, paint);

        path.Reset();
        path.MoveTo(0, 6.5f);
        path.CubicTo(4.2f, 1.2f + arch, 9.2f, 5.3f + arch, 13.3f, .2f);
        paint.Color = new SKColor(152, 187, 255);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = .85f;
        canvas.DrawPath(path, paint);
        paint.Style = SKPaintStyle.Fill;

        path.Reset();
        path.AddPoly([new(-1, 10.8f), new(2.2f, 9), new(4.3f, 10.4f), new(8.7f, 6.9f),
            new(11.5f, 9.4f), new(13.4f, 8.2f), new(17, 10.3f), new(17, 12), new(-1, 12)]);
        paint.Color = new SKColor(24, 31, 69);
        canvas.DrawPath(path, paint);
    }

    private static void Ocean(SKCanvas canvas, SKPaint paint, SKPath path, float glow, float elapsed)
    {
        Sky(canvas, paint, new(231, 251, 247), new(112, 199, 222));
        var swell = 2f * glow;
        DrawRidge(canvas, paint, path, 7.8f, 1.35f, swell, new(40, 159, 181));
        DrawRidge(canvas, paint, path, 9.5f, 1.4f, -swell, new(25, 99, 150));
        DrawRidge(canvas, paint, path, 11.4f, 1.25f, swell, new(18, 60, 122));

        var x = 5.4f + 4.8f * elapsed;
        var y = 8.3f - 1.3f * glow;
        path.Reset();
        path.AddPoly([new(x - .35f, y - 5.6f), new(x - .35f, y - 1), new(x - 3.3f, y - 1)]);
        path.AddPoly([new(x + .25f, y - 4.7f), new(x + 2.9f, y - 1), new(x + .25f, y - 1)]);
        paint.Color = new SKColor(255, 255, 237);
        canvas.DrawPath(path, paint);
        path.Reset();
        path.AddPoly([new(x - 3.8f, y - .6f), new(x + 3.5f, y - .6f), new(x + 2, y + .65f), new(x - 2.8f, y + .65f)]);
        paint.Color = new SKColor(19, 61, 110);
        canvas.DrawPath(path, paint);
    }

    private static void Sakura(SKCanvas canvas, SKPaint paint, SKPath path, float glow, float elapsed)
    {
        Sky(canvas, paint, new(255, 232, 241), new(241, 150, 188));
        var sway = glow * 1.45f;
        path.MoveTo(-1, 11.2f);
        path.CubicTo(5.1f, 9.6f, 4.6f, 5.3f + sway, 13.7f, 2.55f + sway);
        path.MoveTo(4.6f, 8.7f);
        path.QuadTo(8.4f, 9, 10.5f, 7.3f + sway);
        path.MoveTo(7, 5.9f + sway);
        path.QuadTo(7.7f, 3.6f, 6.1f, 2 + sway);
        paint.Color = new SKColor(102, 52, 94);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 1.05f;
        canvas.DrawPath(path, paint);
        paint.Style = SKPaintStyle.Fill;

        Blossom(canvas, paint, 6.1f, 2 + sway);
        Blossom(canvas, paint, 10.5f, 7.3f + sway);
        Blossom(canvas, paint, 13.7f, 2.55f + sway);

        paint.Color = new SKColor(255, 226, 238);
        for (var i = 0; i < 2 + (int)(3 * elapsed); i++)
        {
            var x = 1.8f + (i * 3.8f + 2.35f * glow) % 12;
            var y = 2.8f + (i * 2.6f + elapsed * 4 + .9f * glow) % 7.8f;
            canvas.DrawOval(x, y, .72f, .95f, paint);
        }
    }

    private static void Blossom(SKCanvas canvas, SKPaint paint, float x, float y)
    {
        paint.Color = new SKColor(255, 219, 236);
        canvas.DrawCircle(x - .65f, y, .95f, paint);
        canvas.DrawCircle(x + .6f, y - .3f, .9f, paint);
        canvas.DrawCircle(x + .05f, y + .57f, .87f, paint);
        paint.Color = new SKColor(187, 65, 120);
        canvas.DrawCircle(x, y, .4f, paint);
    }

    private static void Dunes(SKCanvas canvas, SKPaint paint, SKPath path, float glow, float elapsed)
    {
        Sky(canvas, paint, new(255, 235, 182), new(255, 189, 128));
        paint.Color = new SKColor(242, 113, 48);
        canvas.DrawCircle(6.8f + 1.25f * elapsed, 3 + 3.1f * elapsed, 2.45f + .18f * glow, paint);
        var drift = 2.3f * glow;
        DrawRidge(canvas, paint, path, 7.2f, 2.4f, drift, new(227, 147, 80));
        DrawRidge(canvas, paint, path, 9.7f, -2.35f, -drift, new(197, 98, 63));
        DrawRidge(canvas, paint, path, 11.5f, 1.45f, drift, new(149, 67, 54));
        var crown = 3.6f + .62f * glow;
        path.Reset();
        path.MoveTo(2.3f, 10);
        path.QuadTo(crown, 7.8f, crown, 4.4f);
        path.QuadTo(2, 2.8f, .8f, 4.3f);
        path.MoveTo(crown, 4.4f);
        path.QuadTo(2, 4.3f, 1.7f, 6.1f);
        path.MoveTo(crown, 4.4f);
        path.QuadTo(crown, 2.9f, crown + .98f, 2);
        path.MoveTo(crown, 4.4f);
        path.QuadTo(5.8f, 3.1f, 6.5f, 4.8f);
        path.MoveTo(crown, 4.4f);
        path.QuadTo(5.1f, 4.5f, 5.6f, 6.4f);
        paint.Color = new SKColor(105, 50, 48);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = .88f;
        canvas.DrawPath(path, paint);
        paint.Style = SKPaintStyle.Fill;
    }

    private static void Cosmos(SKCanvas canvas, SKPaint paint, float glow, float elapsed)
    {
        Sky(canvas, paint, new(39, 23, 81), new(87, 59, 138));
        for (var i = 0; i < 6; i++)
        {
            var light = .4f + .6f * (i % 2 == 0 ? glow : 1 - glow);
            paint.Color = new SKColor(247, 225, 255).WithAlpha((byte)(255 * light));
            canvas.DrawCircle(1.4f + i * 2.55f, 1.2f + (i * 5 % 7) * 1.52f, .44f + .19f * light, paint);
        }
        canvas.Save();
        canvas.Translate(7.25f + 2.2f * elapsed, 6.7f - 1.65f * elapsed + .45f * glow);
        canvas.RotateDegrees(-30 + 13 * glow);
        var ring = new SKRect(-6, -1.65f, 6, 1.65f);
        paint.Color = new SKColor(231, 200, 246);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = .78f;
        canvas.DrawOval(ring, paint);
        paint.Style = SKPaintStyle.Fill;
        paint.Color = new SKColor(198, 155, 240);
        canvas.DrawCircle(0, 0, 3.05f, paint);
        paint.Color = new SKColor(239, 211, 255);
        canvas.DrawOval(-.88f, -1.2f, 1.34f, .66f, paint);
        paint.Style = SKPaintStyle.Stroke;
        paint.Color = new SKColor(255, 222, 245);
        canvas.DrawArc(ring, 0, 180, false, paint);
        paint.Style = SKPaintStyle.Fill;
        canvas.Restore();
    }

    private static void City(SKCanvas canvas, SKPaint paint, float glow, float elapsed)
    {
        Sky(canvas, paint, new(43, 61, 96), new(107, 124, 160));
        ReadOnlySpan<float> roofs = [6.8f, 4.5f, 7.3f, 3.2f, 5.6f];
        for (var i = 0; i < roofs.Length; i++)
        {
            var x = .35f + i * 3.22f;
            var y = roofs[i];
            paint.Color = i % 2 == 0 ? new SKColor(28, 40, 66) : new SKColor(40, 50, 79);
            canvas.DrawRect(x, y, 2.8f, 12 - y, paint);
            canvas.DrawRect(x + 1.1f, y - 1.2f, .55f, 1.2f, paint);
            for (var row = 0; y + 2.2f * row < 10.4f; row++)
            {
                var sequence = (i * 3 + row * 2) % 7;
                var light = sequence < 2 + 5 * elapsed ? .85f : .28f;
                light += .15f * (sequence % 2 == 0 ? glow : 1 - glow);
                if (sequence >= 2 + 5 * elapsed)
                {
                    light -= .2f * (sequence % 2 == 0 ? 1 - glow : glow);
                }
                paint.Color = new SKColor(255, 201, 111).WithAlpha((byte)(255 * light));
                canvas.DrawRect(x + .6f + row % 2 * .65f, y + .8f + 2.2f * row, 1.02f, .92f, paint);
            }
        }
    }

    private static void Rain(SKCanvas canvas, SKPaint paint, SKPath path, float glow, float elapsed)
    {
        Sky(canvas, paint, new(36, 54, 80), new(98, 131, 155));
        paint.Color = new SKColor(44, 71, 102);
        canvas.DrawRect(0, 9.5f - .8f * elapsed, 16, 3.3f, paint);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = .58f;
        paint.Color = new SKColor(173, 212, 231, 160);
        for (var i = 0; i < 6; i++)
        {
            var x = 1.4f + 2.8f * i;
            var y = (i * 3.15f + (i % 2 == 0 ? 1.7f * glow : 1 - glow)) % 8;
            canvas.DrawLine(x, y, x - .78f, y + 1.6f + .8f * glow, paint);
        }
        canvas.DrawOval(3, 10.1f, 1 + .6f * glow + elapsed, .45f + .2f * glow, paint);
        canvas.DrawOval(12.1f, 10.6f, 1.5f + .9f * glow + elapsed, .5f + .3f * glow, paint);

        var xUmbrella = 5.75f + 3.05f * elapsed + .45f * glow;
        paint.StrokeWidth = .86f;
        paint.Color = new SKColor(255, 227, 158);
        path.MoveTo(xUmbrella, 4.8f);
        path.LineTo(xUmbrella, 9.35f);
        path.QuadTo(xUmbrella, 10.45f, xUmbrella + .95f, 10.25f);
        canvas.DrawPath(path, paint);
        paint.Style = SKPaintStyle.Fill;
        path.Reset();
        path.MoveTo(xUmbrella - 4.45f, 6);
        path.CubicTo(xUmbrella - 3.75f, 1.7f, xUmbrella + 3.8f, 1.4f, xUmbrella + 4.65f, 6);
        path.QuadTo(xUmbrella + 2.25f, 4.95f, xUmbrella, 6.05f);
        path.QuadTo(xUmbrella - 2, 4.92f, xUmbrella - 4.45f, 6);
        path.Close();
        paint.Color = new SKColor(255, 201, 88);
        canvas.DrawPath(path, paint);
        paint.Color = new SKColor(255, 231, 151);
        canvas.DrawOval(xUmbrella - 1.35f, 3.98f, 1.14f, .52f, paint);
    }

    private static void Koi(SKCanvas canvas, SKPaint paint, SKPath path, float glow, float elapsed)
    {
        Sky(canvas, paint, new(199, 236, 194), new(86, 169, 148));
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = .61f;
        paint.Color = new SKColor(235, 252, 216, 205);
        canvas.DrawOval(5.5f + 3 * elapsed, 6.7f, 3.6f + .75f * glow, 2.55f + .5f * glow, paint);
        canvas.DrawOval(10.3f - 2.3f * elapsed, 5, 3.4f - .64f * glow, 2.7f, paint);
        paint.Style = SKPaintStyle.Fill;
        Fish(canvas, paint, path, 4.7f + 3.6f * elapsed, 6.3f + .65f * glow, -43 + 15 * glow, 1);
        Fish(canvas, paint, path, 11.35f - 2.05f * elapsed, 5.35f - .65f * glow, 146 - 17 * glow, .76f);

        paint.Color = new SKColor(65, 138, 82);
        canvas.DrawArc(new SKRect(10.05f, 8.53f, 15, 11.88f), 25, 303, true, paint);
        paint.Color = new SKColor(246, 191, 194);
        canvas.DrawOval(12.55f, 9.6f, .83f, .53f, paint);
        paint.Color = new SKColor(255, 226, 190);
        canvas.DrawCircle(12.45f, 9.45f, .38f, paint);
    }

    private static void Fish(SKCanvas canvas, SKPaint paint, SKPath path, float x, float y, float angle, float scale)
    {
        canvas.Save();
        canvas.Translate(x, y);
        canvas.RotateDegrees(angle);
        canvas.Scale(scale);
        paint.Color = new SKColor(255, 247, 215);
        path.Reset();
        path.MoveTo(-1.7f, 0);
        path.QuadTo(-2.2f, -1.35f, -3.72f, -1.25f);
        path.LineTo(-3.17f, 0);
        path.LineTo(-3.62f, 1.37f);
        path.QuadTo(-2.55f, 1.24f, -1.7f, 0);
        canvas.DrawPath(path, paint);
        canvas.DrawOval(.1f, 0, 2.48f, 1.32f, paint);
        paint.Color = new SKColor(224, 89, 73);
        canvas.DrawOval(.94f, -.3f, 1.12f, .79f, paint);
        canvas.DrawOval(-.92f, .54f, .62f, .46f, paint);
        paint.Color = new SKColor(78, 70, 57);
        canvas.DrawCircle(1.86f, -.12f, .3f, paint);
        canvas.Restore();
    }

    private static void Vinyl(SKCanvas canvas, SKPaint paint, SKPath path, float glow, float elapsed)
    {
        Sky(canvas, paint, new(91, 40, 67), new(143, 71, 94));
        paint.Color = new SKColor(78, 39, 62);
        canvas.DrawRoundRect(new SKRect(.85f, 1.25f, 15.3f, 11.45f), 1.3f, 1.3f, paint);
        paint.Color = new SKColor(38, 27, 44);
        canvas.DrawCircle(6.7f, 6.25f, 4.85f, paint);
        paint.Color = new SKColor(145, 96, 123);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = .45f;
        canvas.DrawArc(new SKRect(2.45f, 2, 10.95f, 10.5f), 34 + 142 * glow, 118, false, paint);
        canvas.DrawArc(new SKRect(3.55f, 3.1f, 9.85f, 9.4f), 151 + 142 * glow, 90, false, paint);
        paint.Style = SKPaintStyle.Fill;
        paint.Color = new SKColor(246, 110, 125);
        canvas.DrawCircle(6.7f, 6.25f, 1.95f, paint);
        paint.Color = new SKColor(255, 211, 176);
        canvas.DrawCircle(6.7f, 6.25f, .47f, paint);

        var tip = new SKPoint(9.8f - 2.1f * elapsed, 9.7f - 2.3f * elapsed);
        path.MoveTo(13.45f, 2.9f);
        path.LineTo(13.25f - elapsed, tip.Y - 1.6f);
        path.LineTo(tip);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = .87f;
        canvas.DrawPath(path, paint);
        paint.Style = SKPaintStyle.Fill;
        canvas.DrawCircle(13.45f, 2.9f, .86f, paint);
        paint.Color = new SKColor(249, 149, 145);
        canvas.DrawCircle(tip, .64f, paint);
    }

    private static void Rail(SKCanvas canvas, SKPaint paint, SKPath path, float glow, float elapsed)
    {
        Sky(canvas, paint, new(57, 78, 99), new(245, 168, 95));
        paint.Color = new SKColor(251, 205, 132);
        canvas.DrawCircle(12.15f, 4.3f, 1.8f, paint);
        DrawRidge(canvas, paint, path, 10.35f, 1.7f, 1, new(48, 74, 84));
        path.Reset();
        path.MoveTo(0, 7.9f);
        path.LineTo(16, 7.9f);
        path.LineTo(16, 12);
        for (var x = 14.8f; x >= 3; x -= 4.95f)
        {
            path.LineTo(x, 12);
            path.CubicTo(x, 8.55f, x - 3.45f, 8.55f, x - 3.45f, 12);
        }
        path.LineTo(0, 12);
        path.Close();
        paint.Color = new SKColor(92, 83, 91);
        canvas.DrawPath(path, paint);
        paint.Color = new SKColor(242, 170, 114);
        canvas.DrawRect(0, 7.85f, 16, .6f, paint);

        var trainX = 5.3f + 7.1f * elapsed;
        paint.Color = new SKColor(240, 218, 183, 209);
        canvas.DrawOval(trainX - .34f - 1.65f * glow, 2.45f - .5f * glow, 1.65f + .55f * glow, .78f, paint);
        canvas.DrawOval(trainX - 2.45f - 1.9f * glow, 1.85f, 1.53f, .6f + .23f * glow, paint);
        paint.Color = new SKColor(21, 61, 71);
        canvas.DrawRoundRect(new SKRect(trainX - 4.4f, 5.45f, trainX + 2.25f, 7.5f), .58f, .58f, paint);
        canvas.DrawRect(trainX - 3.7f, 4.2f, 2.46f, 2.4f, paint);
        canvas.DrawRect(trainX + .53f, 4.1f, .89f, 2, paint);
        canvas.DrawCircle(trainX - 2.8f, 7.47f, .85f, paint);
        canvas.DrawCircle(trainX + .7f, 7.47f, .75f, paint);
        paint.Color = new SKColor(255, 213, 137);
        canvas.DrawRect(trainX - 3.12f, 4.64f, 1.17f, .91f, paint);
        canvas.DrawCircle(trainX + 1.8f, 6.15f, .49f, paint);
    }

    private static void Balloon(SKCanvas canvas, SKPaint paint, SKPath path, float glow, float elapsed)
    {
        Sky(canvas, paint, new(131, 202, 241), new(230, 246, 250));
        paint.Color = new SKColor(245, 251, 255);
        var drift = 1.6f * glow;
        canvas.DrawOval(4.1f + drift, 8.3f, 4.8f, .92f, paint);
        canvas.DrawOval(3.5f + drift, 7.78f, 2.1f, 1.05f, paint);
        canvas.DrawOval(12.9f - drift, 10.55f, 4.65f, .96f, paint);
        canvas.DrawOval(13.3f - drift, 9.9f, 2.18f, 1.02f, paint);

        canvas.Save();
        canvas.Translate(7.05f + 1.75f * glow, 6.2f - 3.12f * elapsed);
        canvas.RotateDegrees(-8 + 14 * glow);
        path.MoveTo(-1.04f, 2.75f);
        path.CubicTo(-1.28f, 1.86f, -3.5f, .93f, -3.5f, -.7f);
        path.CubicTo(-3.5f, -3.75f, 3.5f, -3.75f, 3.5f, -.7f);
        path.CubicTo(3.5f, .93f, 1.28f, 1.86f, 1.04f, 2.75f);
        path.Close();
        paint.Color = new SKColor(217, 82, 90);
        canvas.DrawPath(path, paint);
        path.Reset();
        path.MoveTo(-.53f, 2.75f);
        path.CubicTo(-.67f, 1.61f, -1.85f, -.05f, -1.14f, -2.13f);
        path.QuadTo(-.1f, -2.73f, 1.16f, -2.12f);
        path.CubicTo(1.49f, -.15f, .78f, 1.61f, .53f, 2.75f);
        path.Close();
        paint.Color = new SKColor(255, 183, 137);
        canvas.DrawPath(path, paint);
        paint.Color = new SKColor(112, 78, 91);
        canvas.DrawRect(-.73f, 2.75f, .42f, 1.15f, paint);
        canvas.DrawRect(.35f, 2.75f, .42f, 1.15f, paint);
        canvas.DrawRoundRect(new SKRect(-1.03f, 3.7f, 1.03f, 4.73f), .28f, .28f, paint);
        canvas.Restore();
    }

    private static void InkWash(SKCanvas canvas, SKPaint paint, SKPath path, float glow, float elapsed)
    {
        Sky(canvas, paint, new(249, 238, 210), new(227, 209, 176));
        paint.Color = new SKColor(190, 68, 61);
        canvas.DrawCircle(4.25f, 3.25f, 2.15f, paint);
        path.AddPoly([new(-1, 10.8f), new(3.1f, 7.2f), new(5.35f, 9), new(8.15f, 6.9f),
            new(12.35f, 10.5f), new(17, 7.6f), new(17, 12), new(-1, 12)]);
        paint.Color = new SKColor(133, 129, 128);
        canvas.DrawPath(path, paint);
        path.Reset();
        path.AddPoly([new(-1, 12), new(2.75f, 9.15f), new(5.35f, 11.03f), new(7.15f, 10.15f),
            new(11, 12), new(11, 13), new(-1, 13)]);
        paint.Color = new SKColor(63, 66, 75);
        canvas.DrawPath(path, paint);

        var x = 6.15f + 4.55f * elapsed;
        var y = 5.65f - 1.4f * elapsed;
        path.Reset();
        path.MoveTo(x - 1.05f, y + .24f);
        path.QuadTo(x - 2.45f, y + .95f, x - 4.1f, y - .42f + 2.75f * glow);
        path.QuadTo(x - 2.3f, y + .24f + 2.15f * glow, x - .8f, y - .56f);
        path.QuadTo(x + .24f, y - 1.2f, x - 1.35f, y - 2.5f + 2.8f * glow);
        path.QuadTo(x + .92f, y - 2.3f + 2.95f * glow, x + .56f, y - .42f);
        path.QuadTo(x + 1.7f, y - .54f, x + 2.11f, y - .86f);
        path.LineTo(x + 3.8f, y - .64f);
        path.LineTo(x + 2.28f, y - .29f);
        path.QuadTo(x + .12f, y + .94f, x - 1.05f, y + .24f);
        path.Close();
        paint.Color = new SKColor(55, 59, 66);
        canvas.DrawPath(path, paint);
        paint.Color = new SKColor(247, 244, 220);
        canvas.DrawOval(x + .65f, y - .24f, 1.05f, .32f, paint);
        paint.Color = new SKColor(195, 72, 66);
        canvas.DrawCircle(x + 2.2f, y - .65f, .41f, paint);
    }

    private static void ClassicMotif(SKCanvas canvas, SKPaint paint, SKPath path, string theme, float glow, float elapsed)
    {
        var (top, bottom, ground) = theme switch
        {
            "dark" => (new SKColor(48, 47, 105), new SKColor(89, 84, 157), new SKColor(43, 41, 96)),
            "sunset" => (new SKColor(147, 70, 127), new SKColor(249, 167, 127), new SKColor(128, 62, 115)),
            "forest" => (new SKColor(118, 182, 149), new SKColor(54, 114, 94), new SKColor(34, 87, 71)),
            "newyear" => (new SKColor(69, 111, 168), new SKColor(181, 222, 246), new SKColor(235, 251, 255)),
            "glass" => (new SKColor(185, 225, 249), new SKColor(222, 196, 241), new SKColor(193, 221, 251)),
            _ => (new SKColor(176, 198, 250), new SKColor(249, 220, 199), new SKColor(104, 119, 191)),
        };
        Sky(canvas, paint, top, bottom);
        switch (theme)
        {
            case "dark":
                Moon(canvas, paint, path, 5.85f + 1.4f * glow, 6 - 3.2f * elapsed, 2.46f);
                DrawRidge(canvas, paint, path, 9.4f, 2.2f, 1, ground);
                break;
            case "forest":
            case "newyear":
                DrawRidge(canvas, paint, path, 9.2f - 1.8f * elapsed, 1.55f, glow, ground);
                paint.Color = theme == "forest" ? new SKColor(25, 76, 64) : new SKColor(49, 102, 137);
                path.Reset();
                for (var i = 0; i < 3; i++)
                {
                    var x = 2.8f + 4.35f * i;
                    var topY = 3.85f + i % 2 * 1.3f;
                    path.MoveTo(x, topY);
                    path.LineTo(x + 2.05f, 9.6f - .74f * i);
                    path.LineTo(x - 2.05f, 9.6f - .74f * i);
                    path.Close();
                }
                canvas.DrawPath(path, paint);
                paint.Color = theme == "forest" ? new SKColor(242, 255, 139) : new SKColor(241, 252, 255);
                for (var i = 0; i < 3 + (int)(3 * elapsed); i++)
                {
                    var x = 1.22f + (i * 3.23f + 1.4f * glow) % 14;
                    var y = 2.65f + (i * 4.15f + (theme == "forest" ? 0 : glow * 2)) % 8;
                    canvas.DrawCircle(x, y, .49f + .2f * (i % 2 == 0 ? glow : 1 - glow), paint);
                }
                break;
            case "glass":
                DrawRidge(canvas, paint, path, 8.5f, 1.5f, 1.8f * glow, ground);
                paint.Style = SKPaintStyle.Stroke;
                paint.Color = new SKColor(242, 252, 255);
                paint.StrokeWidth = 2.45f;
                var reflection = 5.1f + 6.1f * glow + 3.15f * elapsed;
                canvas.DrawLine(reflection, 1.1f, reflection - 4.5f, 10.9f, paint);
                paint.StrokeWidth = .73f;
                canvas.DrawLine(reflection + 2, 1.15f, reflection - 2.5f, 10.6f, paint);
                paint.Style = SKPaintStyle.Fill;
                break;
            default:
                paint.Color = new SKColor(255, 241, 174);
                var height = theme == "sunset" ? 3.8f + 5.4f * elapsed : 7.6f - 5.35f * elapsed;
                canvas.DrawCircle(5.85f + glow, height, 2.33f, paint);
                DrawRidge(canvas, paint, path, 9.1f, 2.4f, 1.2f * glow, ground);
                break;
        }
    }

    private static void DrawRidge(SKCanvas canvas, SKPaint paint, SKPath path, float y, float depth, float drift,
        SKColor tone)
    {
        path.Reset();
        path.MoveTo(-1, y - .36f * depth);
        path.CubicTo(4 + drift, y - depth * 1.7f, 8 + drift, y + depth * 1.6f, 17, y - depth * .4f);
        path.LineTo(17, 12);
        path.LineTo(-1, 12);
        path.Close();
        paint.Color = tone;
        canvas.DrawPath(path, paint);
    }

    private static void Sky(SKCanvas canvas, SKPaint paint, SKColor top, SKColor bottom)
    {
        using var shader = SKShader.CreateLinearGradient(new(1, 0), new(14, 12),
            [top.WithAlpha(173), bottom.WithAlpha(184)], SKShaderTileMode.Clamp);
        paint.Shader = shader;
        canvas.DrawRect(0, 0, 16, 12, paint);
        paint.Shader = null;
    }

    private static void Moon(SKCanvas canvas, SKPaint paint, SKPath path, float x, float y, float r)
    {
        path.Reset();
        path.MoveTo(x + .35f * r, y - r);
        path.CubicTo(x - 1.4f * r, y - r, x - 1.4f * r, y + 1.35f * r, x + .2f * r, y + r);
        path.QuadTo(x + r, y + .8f * r, x + r, y + .2f * r);
        path.CubicTo(x + .2f * r, y + .55f * r, x - .3f * r, y - .5f * r, x + .35f * r, y - r);
        path.Close();
        paint.Color = new SKColor(255, 249, 223);
        canvas.DrawPath(path, paint);
    }

    /// <summary>Time sets the height of the landmark. Ambient motion never
    /// advances it. The hands, fill and option marks remain separate layers.</summary>
    internal static void DrawDial(SKCanvas canvas, TrayFrame frame, float h, float half, float glow)
    {
        using var paint = new SKPaint { IsAntialias = true };
        using var path = new SKPath();
        var elapsed = 1 - (float)frame.Level / TrayFrame.Steps;
        var display = frame.Visual.Display;
        var reach = display ? half - 2.6f : h;
        var x = display ? -reach * .64f : -h * .52f;
        var radius = display ? 1.9f : h * .29f;
        if (HasLandscapeDial(frame.Theme))
        {
            canvas.Save();
            if (display)
            {
                canvas.ClipRect(new SKRect(-reach, -h, reach, h));
            }
            else
            {
                path.AddCircle(0, 0, h + .55f);
                canvas.ClipPath(path, antialias: true);
            }
            DrawMotif(canvas, frame, new SKRect(-reach, -.81f * h, -.22f * h, .88f * h), glow, .63f);
            canvas.Restore();
        }
        else if (frame.Theme == "newyear")
        {
            canvas.Save();
            if (display)
            {
                canvas.ClipRect(new SKRect(-reach, -h, reach, h));
            }
            else
            {
                path.AddCircle(0, 0, h + .55f);
                canvas.ClipPath(path, antialias: true);
                path.Reset();
            }
            var line = h + .3f - elapsed * (h * .72f);
            path.MoveTo(-reach, line - 1.5f);
            path.QuadTo(-reach * .5f, line + 1, 0, line);
            path.QuadTo(reach * .6f, line - 1, reach, line - 1.7f);
            path.LineTo(reach, h + 1);
            path.LineTo(-reach, h + 1);
            path.Close();
            paint.Color = new SKColor(235, 251, 255);
            canvas.DrawPath(path, paint);
            for (var i = 0; i < 2 + 5 * elapsed; i++)
            {
                // The glint reverses direction. Use it for sideways flutter only.
                var drift = MathF.Sin(glow * MathF.PI + i * 2) * .6f;
                var fall = (i * 7.8f + elapsed * h * 2 + 2) % (2 * h);
                canvas.DrawCircle((i * 11 % 7 - 3) * reach / 4 + drift, fall - h, .67f, paint);
            }
            canvas.Restore();
        }
        else if (frame.Theme == "dark")
        {
            Moon(canvas, paint, path, x + .62f * glow, (.5f - elapsed) * h, radius);
        }
        else if (frame.Theme == "forest")
        {
            paint.Color = new SKColor(235, 255, 133);
            for (int i = 0; i < 1 + elapsed * 3; i++)
            {
                var drift = 1.2f * MathF.Sin(i * 2 + glow * 2);
                var shine = .7f + .28f * (i % 2 == 0 ? glow : 1 - glow);
                canvas.DrawCircle(x + drift, h * (.58f - i * .38f), shine, paint);
            }
        }
        else if (frame.Theme == "glass")
        {
            paint.Color = new SKColor(223, 246, 255);
            var y = (.38f - elapsed * .72f) * h;
            var reflection = x + 1.22f * glow;
            canvas.DrawRoundRect(new SKRect(reflection - radius, y - .52f, reflection + radius, y + .52f), .52f, .52f, paint);
        }
        else
        {
            var y = (frame.Theme == "sunset" ? elapsed - .5f : .5f - elapsed) * h;
            paint.Color = new SKColor(255, 244, 181);
            canvas.DrawCircle(x + .52f * glow, y, radius, paint);
        }
    }
}
