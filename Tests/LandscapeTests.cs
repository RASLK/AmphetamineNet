using AmphetamineNet.Views;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SkiaSharp;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class LandscapeTests
{
    [Theory]
    [InlineData("light")]
    [InlineData("dark")]
    [InlineData("sunset")]
    [InlineData("forest")]
    [InlineData("glass")]
    public Task AtmosphereMovesWithinOneSecondInEveryModeAndLoops(string theme) => WithScene(theme, (window, scene) =>
    {
        foreach (var (awake, remaining) in new (bool, double?)[] { (false, null), (true, null), (true, .5) })
        {
            scene.SetAwake(awake);
            scene.SetScene(theme, remaining);
            scene.Animate(0);
            using var start = Capture(window);
            scene.Animate(1);
            using var moving = Capture(window);
            var distance = ChangedPixels(start, moving);
            Assert.True(distance >= 120, $"{theme} changed only {distance} pixels in the first second, remaining {remaining}, awake {awake}.");

            scene.Animate(35.99);
            using var beforeSeam = Capture(window);
            scene.Animate(36);
            using var nextCycle = Capture(window);
            Assert.True(ChangedPixels(beforeSeam, nextCycle) < distance / 4);
            Assert.Equal(start.Pixels, nextCycle.Pixels);
        }
    });

    [Theory]
    [InlineData("light")]
    [InlineData("dark")]
    public Task SunAndMoonRiseWhileTheirAmbientClockIsStopped(string theme) => WithScene(theme, (window, scene) =>
    {
        scene.SetScene(theme, 1);
        using var start = Capture(window);
        scene.SetScene(theme, .5);
        using var middle = Capture(window);
        scene.SetScene(theme, 0);
        using var end = Capture(window);

        var first = BodyHeight(start, theme);
        var halfway = BodyHeight(middle, theme);
        var final = BodyHeight(end, theme);
        Assert.True(first > halfway + 15 && halfway > final + 15,
            $"Expected {theme} to rise with a fixed scene clock: {first:F1}, {halfway:F1}, {final:F1}.");
    });

    [Fact]
    public Task MesaHidesTheSettingSunInTheRenderedScene() => WithScene("sunset", (window, scene) =>
    {
        scene.SetScene("sunset", 1);
        using var start = Capture(window);
        scene.SetScene("sunset", .5);
        using var middle = Capture(window);
        scene.SetScene("sunset", 0);
        using var end = Capture(window);
        var body = new SKRectI(172, 28, 207, 123);
        static bool Sun(SKColor pixel) => pixel.Red >= 235 && pixel.Green >= 180;
        var visible = CountMatching(start, body, Sun);
        var half = CountMatching(middle, body, Sun);
        var hidden = CountMatching(end, body, Sun);
        Assert.True(visible > half + 100 && half > hidden + 100, $"Visible sun area: {visible}, {half}, {hidden}.");
        Assert.Equal(0, hidden);
        Assert.Equal(start.GetPixel(194, 110), end.GetPixel(194, 110));
    });

    [Fact]
    public Task ForestRevealsLightAndFirefliesWithoutAmbientMotion() => WithScene("forest", (window, scene) =>
    {
        scene.SetScene("forest", 1);
        using var start = Capture(window);
        scene.SetScene("forest", .5);
        using var middle = Capture(window);
        scene.SetScene("forest", 0);
        using var end = Capture(window);
        var clearing = new SKRectI(126, 67, 210, 145);
        static bool Glow(SKColor pixel) => pixel.Green > 125 && pixel.Green >= pixel.Blue + 32;
        var dim = CountMatching(start, clearing, Glow);
        var half = CountMatching(middle, clearing, Glow);
        var lit = CountMatching(end, clearing, Glow);
        Assert.True(dim < half && half < lit, $"Bright pixels in the clearing: {dim}, {half}, {lit}.");
    });

    [Fact]
    public Task TheGlassHighlightFollowsTheDeadlineWithoutAmbientMotion() => WithScene("glass", (window, scene) =>
    {
        scene.SetScene("glass", 1);
        using var start = Capture(window);
        scene.SetScene("glass", .5);
        using var middle = Capture(window);
        scene.SetScene("glass", 0);
        using var end = Capture(window);
        Assert.True(ChangedPixels(start, middle) > 400);
        Assert.True(ChangedPixels(middle, end) > 400);
    });

    private static Task WithScene(string theme, Action<Window, Landscape> test) => PanelTestSession.RunAsync(() =>
    {
        var landscape = new Landscape();
        var window = new Window { Width = 210, Height = 148, Content = landscape };
        window.Styles.Add(new StyleInclude(new Uri("avares://AmphetamineNet/Views/"))
        {
            Source = new Uri("avares://AmphetamineNet/Views/SessionPanelStyles.axaml"),
        });
        PanelTheme.Apply(window, theme, false);
        landscape.SetScene(theme, null);
        window.Show();
        try
        {
            test(window, landscape);
        }
        finally
        {
            window.Close();
        }
    });

    private static double BodyHeight(SKBitmap frame, string theme)
    {
        var count = 0;
        var total = 0;
        for (var y = 16; y < 111; y++)
        {
            for (var x = 155; x < 207; x++)
            {
                var pixel = frame.GetPixel(x, y);
                var body = theme == "light" ? pixel.Red > 222 && pixel.Red >= pixel.Blue + 26
                    : pixel.Red > 198 && pixel.Blue > 227;
                if (body)
                {
                    count++;
                    total += y;
                }
            }
        }
        Assert.True(count >= 110, $"Only {count} bright pixels for the body in {theme}.");
        return (double)total / count;
    }

    private static int CountMatching(SKBitmap frame, SKRectI area, Func<SKColor, bool> match)
    {
        var count = 0;
        for (var y = area.Top; y < area.Bottom; y++)
        {
            for (var x = area.Left; x < area.Right; x++)
            {
                if (match(frame.GetPixel(x, y)))
                {
                    count++;
                }
            }
        }
        return count;
    }

    private static int ChangedPixels(SKBitmap left, SKBitmap right) => left.Pixels.Zip(right.Pixels).Count(pair =>
        Math.Abs(pair.First.Red - pair.Second.Red) + Math.Abs(pair.First.Green - pair.Second.Green)
        + Math.Abs(pair.First.Blue - pair.Second.Blue) >= 24);

    private static SKBitmap Capture(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        using var rendered = Assert.IsAssignableFrom<Bitmap>(window.CaptureRenderedFrame());
        using var png = new MemoryStream();
        rendered.Save(png, PngBitmapEncoderOptions.Default);
        png.Position = 0;
        return SKBitmap.Decode(png);
    }
}
