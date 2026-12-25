using AmphetamineNet.Services;
using SkiaSharp;

namespace AmphetamineNet.Tests;

public sealed class TrayIconTests
{
    [Theory]
    [InlineData(16, 24)]
    [InlineData(16, 246)]
    [InlineData(18, 24)]
    [InlineData(18, 246)]
    [InlineData(22, 24)]
    [InlineData(22, 246)]
    public void ModesAndOptionsSurviveSmallMonochromeRendering(int size, byte background)
    {
        var variants = new List<TrayVisual>();
        foreach (var mark in Enum.GetValues<TrayMark>())
        {
            variants.Add(new(mark));
            if (mark is TrayMark.Timed or TrayMark.Unlimited or TrayMark.Process)
            {
                variants.Add(new(mark, Display: true));
                variants.Add(new(mark, Lid: true));
                variants.Add(new(mark, Display: true, Lid: true));
                variants.Add(new(mark, Partial: true));
                variants.Add(new(mark, Display: true, Partial: true));
                variants.Add(new(mark, Lid: true, Partial: true));
                variants.Add(new(mark, Display: true, Lid: true, Partial: true));
            }
        }

        foreach (var theme in Appearance.Themes.Skip(1))
        {
            Check(variants, size, background, theme, 1, 0, 0);
            Check(variants, size, background, theme, .5, TrayFrame.Breath / 2, 1);
            Check(variants, size, background, theme, .01, 0, 0);
        }
    }

    private static void Check(List<TrayVisual> variants, int size, byte background, string theme,
        double progress, double time, double hover)
    {
        var samples = variants.ToDictionary(key => key, key =>
            RenderGray(TrayFrame.Create(key, theme, progress, false).Animate(time, hover), size, background));
        for (var i = 0; i < variants.Count; i++)
        {
            var a = variants[i];
            Assert.True(samples[a].Count(x => Math.Abs(x - background) >= 70) >= size,
                $"Blank or low contrast: {a} at {size}px on {background}");
            foreach (var b in variants.Skip(i + 1))
            {
                // Ignore small differences in luminance and anti-aliasing. A symbol
                // disappearing under a lid mark must fail even if its hue changes.
                var different = samples[a].Zip(samples[b]).Count(p => Math.Abs(p.First - p.Second) >= 70);
                Assert.True(different >= 6, $"{a} and {b} differ by only {different} pixels at {size}px on {background} ({theme}, {progress})");
            }
        }
    }

    [Fact]
    public void SceneLoopsIndependentlyAndPortablePreviewUsesOneSlot()
    {
        foreach (var theme in Appearance.Themes.Skip(1))
        {
            foreach (var display in new[] { false, true })
            {
                var start = TrayFrame.Create(new(TrayMark.Unlimited, display), theme, null, false) with { Scene = 0 };
                var loop = Enumerable.Range(0, TrayFrame.SceneFrames)
                    .Select(i => start.Animate((i + .1) * TrayFrame.ScenePeriod / TrayFrame.SceneFrames, 0)).ToList();
                Assert.Equal(Enumerable.Range(0, TrayFrame.SceneFrames), loop.Select(f => f.Scene));
                Assert.Equal(start, start.Animate(TrayFrame.ScenePeriod, 0));
                var phase = loop[TrayFrame.SceneFrames / 4];
                foreach (var frame in new[] { start, phase })
                {
                    using var single = TrayIconPainter.Draw(frame, wide: true);
                    using var compact = TrayIconPainter.Draw(frame with { Scene = -1 }, wide: true);
                    Assert.Equal((60, 48), (single.Width, single.Height));
                    Assert.Equal(compact.Pixels, single.Pixels);
                }
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClosedLidHasAPerspectiveEdgeNotchAndTwoDistinctSurfaceTones(bool wide)
    {
        var frame = TrayFrame.Create(new(TrayMark.Unlimited, Lid: true), "glass", null, false);
        using var unlit = TrayIconPainter.Draw(frame, wide);
        using var lit = TrayIconPainter.Draw(frame with { Visual = frame.Visual with { Display = true } }, wide);
        Assert.Equal(wide ? (60, 48) : (66, 66), (lit.Width, lit.Height));
        Assert.Equal(lit.Info, unlit.Info);
        int At(float y) => (int)(lit.Height / 20f * y);
        int Span(float y) => Enumerable.Range(0, lit.Width).Count(x => lit.GetPixel(x, At(y)).Alpha > 180);
        Assert.True(Span(13.5f) > Span(4.5f) + lit.Width / 6);
        var center = lit.Width / 2;
        var shoulder = center - lit.Width / 4;
        var glass = lit.GetPixel(shoulder, At(14.55f)).Red;
        Assert.True(glass > unlit.GetPixel(shoulder, At(14.55f)).Red + 100);
        Assert.True(glass > lit.GetPixel(center, At(14.95f)).Red + 100);
        Assert.True(glass > lit.GetPixel(shoulder, At(16.5f)).Red + 100);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SnowAccumulatesOnTheClockWithElapsedTime(bool display)
    {
        int CountSnow(double remaining)
        {
            var frame = TrayFrame.Create(new(TrayMark.Timed, display), "newyear", remaining, false);
            using var image = TrayIconPainter.Draw(frame, wide: true);
            return image.Pixels.Count(c => c.Red > 222 && c.Green > 242 && c.Blue > 245 && c.Alpha == 255);
        }
        var mid = CountSnow(.5);
        Assert.True(CountSnow(1) < mid);
        Assert.True(mid < CountSnow(.01));
    }

    [Fact]
    public void TimeFillTracksRemainingFractionAndNeverMovesWithThePulse()
    {
        var timed = new TrayVisual(TrayMark.Timed);
        TrayFrame At(double value) => TrayFrame.Create(timed, "forest", value, false);
        Assert.Equal(16, At(double.NaN).Level);
        Assert.Equal(16, At(2).Level);
        Assert.Equal(0, At(-.1).Level);
        Assert.Equal(1, At(.001).Level);
        Assert.Equal(At(1), At(59d / 60));
        Assert.Equal(8, At(.5).Animate(TrayFrame.Breath / 2, 1).Level);
        foreach (var size in new[] { 16, 18, 22 })
        {
            var fills = new[] { 1, .75, .5, .25, .01 }
                .Select(p => RenderGray(At(p), size, 24).Count(luma => luma >= 115)).ToArray();
            Assert.All(fills.Zip(fills.Skip(1)), pair => Assert.True(pair.First > pair.Second));
        }
    }

    [Fact]
    public void ThemeMotionAndHoverHaveIndependentEffectsAndBoundedFrames()
    {
        var idle = TrayFrame.Create(new(TrayMark.Idle), "light", null, false);
        static string Png(TrayFrame frame)
        {
            using var png = TrayIconPainter.Render(frame);
            return Convert.ToBase64String(png.ToArray());
        }
        Assert.Equal(Appearance.Themes.Length - 1,
            Appearance.Themes.Skip(1).Select(key => Png(idle with { Theme = key })).Distinct().Count());
        foreach (var mark in Enum.GetValues<TrayMark>())
        {
            var start = idle with { Visual = new(mark) };
            Assert.NotEqual(Png(start), Png(start.Animate(0, 1)));
            Assert.Equal(start, start.Animate(TrayFrame.Period, 0));
            var loop = Enumerable.Range(0, 240).Select(i => start.Animate(i / 40d, 0)).Distinct().ToList();
            if (start.Pulses && mark != TrayMark.Pending)
            {
                Assert.Equal(start, start.Animate(TrayFrame.Breath + 1, 0));
                Assert.Equal(TrayFrame.Peak, start.Animate(TrayFrame.Breath / 2, 0).Glow);
            }
            Assert.Equal(start.Pulses ? TrayFrame.Peak + 1 : 1, loop.Count);
            Assert.Equal(loop.Count, loop.Select(Png).Distinct().Count());
        }
    }

    [Theory]
    [InlineData("light")]
    [InlineData("dark")]
    [InlineData("sunset")]
    [InlineData("forest")]
    [InlineData("newyear")]
    [InlineData("glass")]
    [InlineData("aurora")]
    [InlineData("ocean")]
    [InlineData("sakura")]
    [InlineData("dunes")]
    [InlineData("cosmos")]
    [InlineData("city")]
    [InlineData("rain")]
    [InlineData("koi")]
    [InlineData("vinyl")]
    [InlineData("rail")]
    [InlineData("balloon")]
    [InlineData("ink")]
    public void MotifsAnimateAndTrackElapsedTimeIndependently(string theme)
    {
        Assert.Contains(theme, Appearance.Themes);
        SKColor[] Scene(double remaining, float glow)
        {
            var frame = TrayFrame.Create(new(TrayMark.Timed, Display: true), theme, remaining, false);
            using var bitmap = new SKBitmap(32, 24);
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(new SKColor(26, 31, 52));
            TrayLandscape.DrawMotif(canvas, frame, new SKRect(0, 0, bitmap.Width, bitmap.Height), glow, 1);
            return bitmap.Pixels;
        }

        var still = Scene(1, 0);
        var animated = Scene(1, 1);
        var elapsed = Scene(.01, 0);
        var elapsedAndAnimated = Scene(.01, 1);
        static int Changed(SKColor[] first, SKColor[] second) => first.Zip(second).Count(pair =>
            Math.Abs(pair.First.Red - pair.Second.Red) + Math.Abs(pair.First.Green - pair.Second.Green)
            + Math.Abs(pair.First.Blue - pair.Second.Blue) >= 50);
        Assert.True(Changed(still, animated) >= 8, $"The {theme} motif did not move visibly");
        Assert.True(Changed(still, elapsed) >= 8, $"The {theme} motif did not change visibly in a still frame");
        Assert.True(Changed(elapsed, elapsedAndAnimated) >= 8, $"The {theme} motif stopped moving near the deadline");
        Assert.True(Changed(animated, elapsedAndAnimated) >= 8, $"The {theme} motif lost elapsed time while moving");
    }

    [Fact]
    public void RestingMotionAndHoverMoveTheGlyphAtMenuBarSize()
    {
        foreach (var mark in new[] { TrayMark.Idle, TrayMark.Timed, TrayMark.Unlimited, TrayMark.Process })
        {
            foreach (var fraction in new[] { .1, .5, 1 })
            {
                var frame = TrayFrame.Create(new(mark), "dark", fraction, false);
                var start = RenderGray(frame, 18, 24);
                var peak = RenderGray(frame.Animate(TrayFrame.Breath / 2, 0), 18, 24);
                var hover = RenderGray(frame.Animate(0, 1), 18, 24);
                // Ignore changes to hue and small differences from antialiasing.
                int Moved(int[] sample) => start.Zip(sample).Count(p => Math.Abs(p.First - p.Second) >= 55);
                Assert.True(Moved(peak) >= 7, $"{mark} resting motion only changed {Moved(peak)} pixels");
                Assert.True(Moved(hover) >= 10, $"{mark} hover only changed {Moved(hover)} pixels");
            }
        }
    }

    [Fact]
    public void RetinaFramesKeepTheSameSlotAndTheUnlimitedSilhouettesDifferWithoutColour()
    {
        foreach (var mark in Enum.GetValues<TrayMark>())
        {
            foreach (var theme in Appearance.Themes.Skip(1))
            {
                var frame = TrayFrame.Create(new(mark), theme, .5, false);
                foreach (var (phase, hover) in new[] { (0d, 0d), (TrayFrame.Breath / 2, 0d), (0d, 1d) })
                {
                    var state = frame.Animate(phase, hover);
                    using var plain = TrayIconPainter.Draw(state, wide: true);
                    Assert.Equal((60, 48), (plain.Width, plain.Height));
                    if (!frame.Running)
                    {
                        continue;
                    }
                    using var screen = TrayIconPainter.Draw(state with { Visual = new(mark, Display: true) }, wide: true);
                    Assert.Equal(plain.Info, screen.Info);
                    // A monitor's glass must be a broad solid area even on a monochrome bar.
                    var changed = plain.Pixels.Zip(screen.Pixels).Count(pair =>
                        Math.Abs(pair.First.Alpha - pair.Second.Alpha) > 160);
                    Assert.True(changed > 440, $"{mark}: only {changed} silhouette pixels changed");
                    if (mark == TrayMark.Unlimited)
                    {
                        Assert.True(changed > 900,
                            $"Infinity: only {changed} silhouette pixels changed ({theme}, {phase}, {hover})");
                    }
                }
            }
        }
    }

    [Fact]
    public void OptionsPreserveOneSquareAndDoNotObscureTheMode()
    {
        var timed = TrayFrame.Create(new(TrayMark.Timed), "sunset", .55, false);
        using var plain = TrayIconPainter.Draw(timed);
        var combinations = new HashSet<string>();
        for (var mask = 0; mask < 16; mask++)
        {
            var frame = timed with
            {
                Visual = new(TrayMark.Timed, (mask & 1) != 0, (mask & 2) != 0, (mask & 4) != 0),
                Mains = (mask & 8) != 0,
            };
            using var png = TrayIconPainter.Render(frame);
            Assert.True(combinations.Add(Convert.ToBase64String(png.ToArray())));
            using var bitmap = SKBitmap.Decode(png);
            Assert.Equal(plain.Width, bitmap.Width);
            Assert.Equal(plain.Height, bitmap.Height);
            var baseline = RenderGray(frame, 18, 24);
            foreach (var mark in new[] { TrayMark.Process, TrayMark.Unlimited })
            {
                var other = RenderGray(frame with { Visual = frame.Visual with { Mark = mark } }, 18, 24);
                Assert.True(baseline.Zip(other).Count(pair => Math.Abs(pair.First - pair.Second) >= 70) >= 6);
            }
        }
    }

    private static int[] RenderGray(TrayFrame frame, int size, byte background)
    {
        using var stream = TrayIconPainter.Render(frame);
        using var source = SKBitmap.Decode(stream);
        Assert.Equal(TrayIconPainter.MenuBarIconPixels, source.Width);
        Assert.Equal(source.Width, source.Height);
        using var image = SKImage.FromBitmap(source);
        using var bitmap = new SKBitmap(size, size);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(new SKColor(background, background, background));
        canvas.DrawImage(image, new SKRect(0, 0, size, size), new SKSamplingOptions(SKFilterMode.Linear));
        return bitmap.Pixels.Select(c => (c.Red * 2126 + c.Green * 7152 + c.Blue * 722) / 10000).ToArray();
    }
}
