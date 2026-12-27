using Avalonia;
using AmphetamineNet.Services;
using AmphetamineNet.Views;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class PanelAtmosphereTests
{
    public static IEnumerable<object[]> Themes => Appearance.Themes.Where(theme => theme != "system")
        .Select(theme => new object[] { theme });

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task WinterFirstFrameContainsTheLandscapeTextControlsAndShadow(int scale) =>
        PanelTestSession.RunAsync(async () =>
        {
            using var test = new AgentSessionsTests.Fixture();
            test.Main.Theme = "newyear";
            test.Main.AnimationsEnabled = false;
            var panel = new SessionPanel(test.Main, () => { }, () => { }) { ShowActivated = false };
            try
            {
                panel.SetRenderScaling(scale);
                panel.PrepareFlyout();
                panel.AttachToTray(new PixelRect(450, 0, 80, 24), true);
                CheckFrame(panel.DisplayRow);
                panel.ShowAppearance(true);
                CheckFrame(panel.ThemeChoices);
                panel.ShowAppearance(false);
                CheckFrame(panel.DisplayRow);
            }
            finally
            {
                panel.Close();
                await test.Main.CloseAsync();
            }

            void CheckFrame(Control body)
            {
                using var image = Capture(panel);
                // Visibility and layout can be correct even if the compositor
                // stopped painting after a masked layer. Inspect the final pixels.
                foreach (var control in new Control[] { panel.HeaderText, panel.HeaderArt, body })
                {
                    var origin = control.TranslatePoint(default, panel)!.Value;
                    var size = control.Bounds.Size;
                    var bright = 0;
                    for (var y = (int)(origin.Y * scale); y < (origin.Y + size.Height) * scale; y++)
                    {
                        for (var x = (int)(origin.X * scale); x < (origin.X + size.Width) * scale; x++)
                        {
                            if (image.GetPixel(x, y) is { Red: > 170, Green: > 170, Blue: > 170 })
                            {
                                bright++;
                            }
                        }
                    }
                    Assert.True(bright > 30 * scale * scale, $"Missing {control.Name} in the winter frame.");
                }
                // Headless flattens the window onto black. Inspect the transparent
                // shadow layer directly to catch tile seams and wrong source scaling.
                var layer = Assert.Single(panel.FlyoutRoot.Children.OfType<FlyoutShadow>());
                using var surface = new RenderTargetBitmap(PixelSize.FromSize(layer.Bounds.Size, scale),
                    new Vector(96 * scale, 96 * scale));
                surface.Render(layer);
                using var png = new MemoryStream();
                surface.Save(png, PngBitmapEncoderOptions.Default);
                png.Position = 0;
                using var shadow = SKBitmap.Decode(png);
                var edge = shadow.GetPixel(10 * scale, image.Height / 2).Alpha;
                Assert.InRange(edge, 5, 65);
                Assert.True(shadow.GetPixel(2 * scale, image.Height / 2).Alpha < edge);
                Assert.InRange(Math.Abs(edge - shadow.GetPixel(10 * scale, 40 * scale - 1).Alpha), 0, 3);
            }
        });

    [Theory]
    [MemberData(nameof(Themes))]
    public Task ThePaperStaysQuietBehindControlsAndTheFooter(string theme) => PanelTestSession.RunAsync(() =>
    {
        var surround = new PanelSurround();
        var window = new Window { Width = 408, Height = 560, Content = surround };
        window.SetRenderScaling(2);
        window.Show();
        try
        {
            surround.SetTheme(theme);
            surround.SetDepth(0);
            using var image = Capture(window);
            var sharpestStep = 0;
            // Horizontal gradient steps remain small. A stroke or the edge of a filled motif
            // introduces a sharper step when it crosses from the 13 px field into the body.
            for (var y = 148 * 2; y < image.Height - 9 * 2; y++)
            {
                var previous = image.GetPixel(13 * 2, y);
                for (var x = 13 * 2 + 1; x < image.Width - 13 * 2; x++)
                {
                    var next = image.GetPixel(x, y);
                    sharpestStep = Math.Max(sharpestStep, Difference(previous, next));
                    previous = next;
                }
            }
            Assert.True(sharpestStep <= 3, $"{theme}: channel step of {sharpestStep} under the controls.");

            var deviation = 0;
            foreach (var height in new[] { .34, .46, .58, .68, .78 })
            {
                var y = (int)(image.Height * height);
                var left = image.GetPixel(image.Width / 8, y);
                var right = image.GetPixel(image.Width * 7 / 8, y);
                var midpoint = new SKColor((byte)((left.Red + right.Red) / 2),
                    (byte)((left.Green + right.Green) / 2), (byte)((left.Blue + right.Blue) / 2));
                deviation = Math.Max(deviation, Difference(midpoint, image.GetPixel(image.Width / 2, y)));
            }
            Assert.True(deviation >= 4, $"{theme}: the paper has only {deviation} levels of light variation beyond a linear wash.");

            // Contours should be apparent near the header and footer as well as in the middle.
            foreach (var firstRow in new[] { 156, 275, 435 })
            {
                var detailed = CountDetailedMarginRows(image, firstRow * 2, (firstRow + 90) * 2);
                Assert.True(detailed >= 18, $"{theme}: only {detailed} rows with margin detail at y={firstRow}–{firstRow + 90}.");
            }
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [MemberData(nameof(Themes))]
    public Task AmbientAccentsStayInTheMarginsAndLoopSmoothly(string theme) => PanelTestSession.RunAsync(() =>
    {
        var air = new PanelAir();
        var window = new Window { Width = 408, Height = 460, Background = Brushes.DimGray, Content = air };
        window.SetRenderScaling(1);
        window.Show();
        try
        {
            air.SetTheme(theme);
            using var rest = Capture(window);
            air.Animate(2.4);
            using var moving = Capture(window);
            air.Animate(35.999);
            using var beforeSeam = Capture(window);
            air.Animate(0);
            using var disabled = Capture(window);
            air.Animate(36.001);
            using var afterSeam = Capture(window);
            air.Animate(36);
            using var afterLoop = Capture(window);

            var change = ChangedPixels(rest, moving);
            Assert.True(change is >= 8 and <= 280, $"{theme}: {change} changed pixels at {rest.Width} × {rest.Height}.");
            Assert.Equal(0, ChangedPixels(rest, moving, new SKRectI(13, 0, rest.Width - 13, rest.Height)));
            Assert.Equal(0, ChangedPixels(rest, moving, new SKRectI(0, 0, rest.Width, 148)));
            Assert.Equal(0, ChangedPixels(rest, moving, new SKRectI(0, rest.Height - 45, rest.Width, rest.Height)));
            Assert.InRange(ChangedPixels(beforeSeam, afterSeam, threshold: 18), 0, 3);
            Assert.Equal(0, ChangedPixels(rest, disabled));
            Assert.Equal(0, ChangedPixels(rest, afterLoop));
        }
        finally
        {
            window.Close();
        }
    });

    private static SKBitmap Capture(Window window)
    {
        using var rendered = Assert.IsAssignableFrom<Bitmap>(window.CaptureRenderedFrame());
        using var png = new MemoryStream();
        rendered.Save(png, PngBitmapEncoderOptions.Default);
        png.Position = 0;
        return SKBitmap.Decode(png);
    }

    private static int CountDetailedMarginRows(SKBitmap image, int firstRow, int lastRow)
    {
        var detailed = 0;
        for (var y = firstRow; y < lastRow; y++)
        {
            for (var x = 1; x < PanelSurround.EdgeWidth * 2; x++)
            {
                var opposite = image.Width - 1 - x;
                if (Difference(image.GetPixel(x - 1, y), image.GetPixel(x, y)) >= 8 ||
                    Difference(image.GetPixel(opposite + 1, y), image.GetPixel(opposite, y)) >= 8)
                {
                    detailed++;
                    break;
                }
            }
        }
        return detailed;
    }

    private static int ChangedPixels(SKBitmap first, SKBitmap second, SKRectI? area = null, int threshold = 5)
    {
        var region = area ?? new SKRectI(0, 0, first.Width, first.Height);
        var changed = 0;
        for (var y = region.Top; y < region.Bottom; y++)
        {
            for (var x = region.Left; x < region.Right; x++)
            {
                if (Difference(first.GetPixel(x, y), second.GetPixel(x, y)) > threshold)
                {
                    changed++;
                }
            }
        }
        return changed;
    }

    private static int Difference(SKColor first, SKColor second) => Math.Max(
        Math.Abs(first.Alpha - second.Alpha), Math.Max(Math.Abs(first.Red - second.Red),
            Math.Max(Math.Abs(first.Green - second.Green), Math.Abs(first.Blue - second.Blue))));
}
