using AmphetamineNet.Services;
using AmphetamineNet.Views;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class PanelAirDetailTests
{
    private const int Scale = 2;

    public static IEnumerable<object[]> Themes => Appearance.Themes.Where(theme => theme != "system")
        .Select(theme => new object[] { theme });

    [Theory]
    [MemberData(nameof(Themes))]
    public Task ThemedAccentsStaySmallOnRealPaperAtTwoTimesScale(string theme) => PanelTestSession.RunAsync(() =>
    {
        var paper = new PanelSurround();
        var air = new PanelAir { IsVisible = false };
        var window = new Window { Width = 408, Height = 460, Content = new Grid { Children = { paper, air } } };
        window.SetRenderScaling(Scale);
        window.Show();
        try
        {
            paper.SetTheme(theme);
            air.SetTheme(theme);
            using var bare = Capture(window);

            air.IsVisible = true;
            air.Opacity = .72;
            using var rest = Capture(window);
            air.Animate(2.4);
            using var standard = Capture(window);
            air.Opacity = 1;
            using var vivid = Capture(window);

            var edge = (int)PanelSurround.EdgeWidth * Scale;
            var left = new SKRectI(0, 152 * Scale, edge, rest.Height - 45 * Scale);
            var right = new SKRectI(rest.Width - edge, left.Top, rest.Width, left.Bottom);
            var body = new SKRectI(edge, 0, rest.Width - edge, rest.Height);
            var top = new SKRectI(0, 0, rest.Width, left.Top);
            var bottom = new SKRectI(0, left.Bottom, rest.Width, rest.Height);

            foreach (var strip in new[] { left, right })
            {
                var changed = Compare(rest, standard, strip).Pixels;
                Assert.InRange(changed, 12, 340);
                var standardStrength = Compare(bare, standard, strip).Strength;
                var vividStrength = Compare(bare, vivid, strip).Strength;
                Assert.InRange((double)vividStrength / standardStrength, 1.15, 1.65);
            }

            foreach (var region in new[] { body, top, bottom })
            {
                Assert.Equal(0, Compare(bare, vivid, region).Strength);
            }
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData("glass", 2.88)]
    [InlineData("rain", 8.28)]
    [InlineData("newyear", 16.56)]
    [InlineData("rail", 16.56)]
    [InlineData("sakura", 33.12)]
    public Task MarksFadeAtBothEndsOfTheirTravel(string theme, double wrapSecond) => PanelTestSession.RunAsync(() =>
    {
        var air = new PanelAir();
        var window = new Window { Width = 408, Height = 460, Background = Brushes.DimGray, Content = air };
        window.SetRenderScaling(Scale);
        window.Show();
        try
        {
            // Sample just before and after the first left accent wraps.
            air.SetTheme(theme);
            air.Animate(wrapSecond - .045);
            using var before = Capture(window);
            air.Animate(wrapSecond + .045);
            using var after = Capture(window);
            var strip = air.Children[0].Bounds;
            foreach (var endpoint in new[] { .06, .94 })
            {
                var center = (int)Math.Round((strip.Y + strip.Height * endpoint) * Scale);
                var edge = new SKRectI(0, center - 4, (int)strip.Width * Scale, center + 5);
                Assert.Equal(0, Compare(before, after, edge).Pixels);
            }
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task SubsampledTicksAndMotionResetDoNotChangeTheRestingArtwork() => PanelTestSession.RunAsync(() =>
    {
        var air = new PanelAir();
        var window = new Window { Width = 408, Height = 460, Background = Brushes.DimGray, Content = air };
        window.SetRenderScaling(Scale);
        window.Show();
        try
        {
            air.SetTheme("rain");
            using var rest = Capture(window);
            var all = new SKRectI(0, 0, rest.Width, rest.Height);
            air.Animate(2.4);
            using var animated = Capture(window);
            air.Animate(2.44);
            using var belowInterval = Capture(window);
            air.Animate(2.484);
            using var aboveInterval = Capture(window);
            air.Animate(0);
            using var reduced = Capture(window);

            Assert.Equal(0, Compare(animated, belowInterval, all).Strength);
            Assert.True(Compare(animated, aboveInterval, all).Pixels >= 10);
            Assert.Equal(0, Compare(rest, reduced, all).Strength);
        }
        finally
        {
            window.Close();
        }
    });

    private static SKBitmap Capture(Window window)
    {
        using var rendered = Assert.IsAssignableFrom<Bitmap>(window.CaptureRenderedFrame());
        using var stream = new MemoryStream();
        rendered.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        return SKBitmap.Decode(stream);
    }

    private static (int Pixels, int Strength) Compare(SKBitmap first, SKBitmap second, SKRectI region)
    {
        var pixels = 0;
        var strength = 0;
        for (var y = region.Top; y < region.Bottom; y++)
        {
            for (var x = region.Left; x < region.Right; x++)
            {
                var a = first.GetPixel(x, y);
                var b = second.GetPixel(x, y);
                var difference = Math.Max(Math.Abs(a.Red - b.Red),
                    Math.Max(Math.Abs(a.Green - b.Green), Math.Abs(a.Blue - b.Blue)));
                if (difference > 5)
                {
                    pixels++;
                }
                strength += difference;
            }
        }
        return (pixels, strength);
    }
}
