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
