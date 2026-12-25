using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using AmphetamineNet.Views;
using SkiaSharp;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class WinterSceneTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task SnowAccumulatesAndFallsMoreThicklyAsTimeRunsOut(int scale) => WithScene(scale, (window, scene) =>
    {
        scene.IsAwake = true;
        scene.Progress = 1;
        using var start = Capture(window);
        scene.Progress = 0.5;
        using var middle = Capture(window);
        scene.Progress = 0;
        using var end = Capture(window);

        // Keep the frame clock fixed and measure the artwork away from the lunar progress ring.
        AssertBrightens(start, middle, end, new SKRectI(102, 127, 208, 147), scale, 2, "snowbank");
        AssertBrightens(start, middle, end, new SKRectI(161, 92, 204, 110), scale, 5, "roof");
        AssertBrightens(start, middle, end, new SKRectI(108, 69, 157, 117), scale, 5, "boughs");
        AssertBrightens(start, middle, end, new SKRectI(84, 1, 149, 34), scale, 0.08, "falling snow");
    });

    [Fact]
    public Task PausingTheTimerKeepsTheSnowbank() => WithScene(1, (window, scene) =>
    {
        scene.IsAwake = false;
        scene.Progress = 1;
        using var start = Capture(window);
        scene.Progress = .2;
        using var paused = Capture(window);
        var area = new SKRectI(102, 127, 208, 147);
        Assert.True(AverageBrightness(paused, area, 1) > AverageBrightness(start, area, 1) + 2);
    });

    [Fact]
    public Task AnUntimedSceneMovesOnlyWhileItsClockAdvances() => WithScene(1, (window, scene) =>
    {
        scene.IsAwake = true;
        using var start = Capture(window);
        using var still = Capture(window);
        Assert.Equal(start.Pixels, still.Pixels);

        scene.TimeSeconds = 3;
        using var moving = Capture(window);
        var changed = start.Pixels.Zip(moving.Pixels).Count(pair =>
            Math.Abs(pair.First.Red - pair.Second.Red) + Math.Abs(pair.First.Green - pair.Second.Green)
            + Math.Abs(pair.First.Blue - pair.Second.Blue) >= 8);
        Assert.True(changed > 800, $"Only {changed} pixels changed during three seconds of animation.");
    });

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, null)]
    [InlineData(true, .5)]
    public Task TheSleighMovesWithinOneSecondAndIsInvisibleWhenItsRouteRepeats(bool awake, double? remaining) =>
        WithScene(1, (window, scene) =>
        {
            scene.IsAwake = awake;
            scene.Progress = remaining;
            using var start = Capture(window);
            scene.TimeSeconds = 1;
            using var moving = Capture(window);
            var before = SleighPixels(start);
            var after = SleighPixels(moving);
            Assert.True(before.Count > 10 && after.Count > 10);
            Assert.True(after.AverageX > before.AverageX + 10);

            scene.TimeSeconds = 6.74;
            using var beforeSeam = Capture(window);
            scene.TimeSeconds = 6.75;
            using var afterSeam = Capture(window);
            Assert.Equal(0, SleighPixels(beforeSeam).Count);
            Assert.Equal(0, SleighPixels(afterSeam).Count);
        });

    private static (int Count, double AverageX) SleighPixels(SKBitmap frame)
    {
        var count = 0;
        var sumX = 0;
        // The small burgundy sleigh runs above the tree's ornaments.
        for (var y = 0; y < 28; y++)
        {
            for (var x = 0; x < frame.Width; x++)
            {
                var pixel = frame.GetPixel(x, y);
                if (pixel.Red >= pixel.Green + 20 && pixel.Blue >= pixel.Green + 8)
                {
                    count++;
                    sumX += x;
                }
            }
        }
        return (count, count == 0 ? 0 : (double)sumX / count);
    }

    private static Task WithScene(int scale, Action<Window, WinterScene> test) => PanelTestSession.RunAsync(() =>
    {
        var scene = new WinterScene();
        var window = new Window
        {
            Width = 210,
            Height = 148,
            Background = new SolidColorBrush(Color.FromUInt32(0xFF294477)),
            Content = scene,
        };
        window.SetRenderScaling(scale);
        window.Show();
        try
        {
            test(window, scene);
        }
        finally
        {
            window.Close();
        }
    });

    private static SKBitmap Capture(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        using var png = new MemoryStream();
        frame.Save(png, PngBitmapEncoderOptions.Default);
        png.Position = 0;
        return SKBitmap.Decode(png);
    }

    private static void AssertBrightens(SKBitmap start, SKBitmap middle, SKBitmap end, SKRectI area, int scale, double minimum, string feature)
    {
        var first = AverageBrightness(start, area, scale);
        var second = AverageBrightness(middle, area, scale);
        var third = AverageBrightness(end, area, scale);
        Assert.True(second - first >= minimum && third - second >= minimum,
            $"Expected progressive lightening of {feature}: {first:F2} → {second:F2} → {third:F2}.");
    }

    private static double AverageBrightness(SKBitmap frame, SKRectI area, int scale)
    {
        var sum = 0;
        for (var y = area.Top * scale; y < area.Bottom * scale; y++)
        {
            for (var x = area.Left * scale; x < area.Right * scale; x++)
            {
                var pixel = frame.GetPixel(x, y);
                sum += pixel.Red + pixel.Green + pixel.Blue;
            }
        }

        return sum / (3.0 * area.Width * area.Height * scale * scale);
    }
}
