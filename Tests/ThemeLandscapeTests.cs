using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SkiaSharp;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class ThemeLandscapeTests
{
    [Theory]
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
    public Task CountdownAndAmbientMotionUpdateTheSceneIndependently(string theme) => PanelTestSession.RunAsync(() =>
    {
        var landscape = new Landscape();
        var window = CreateWindow(theme, landscape);
        landscape.SetScene(theme, 1);
        window.Show();
        try
        {
            using var start = Capture(window);
            var bounds = landscape.Bounds;
            landscape.SetScene(theme, .5);
            using var middle = Capture(window);
            landscape.Animate(1);
            using var ambient = Capture(window);
            landscape.Animate(0);
            using var restored = Capture(window);
            landscape.SetScene(theme, 0);
            using var end = Capture(window);

            Assert.True(ChangedPixels(start, middle) >= 50, "The middle reflects elapsed time.");
            Assert.True(ChangedPixels(middle, end) >= 50, "The end continues to reflect elapsed time.");
            Assert.True(ChangedPixels(middle, ambient) >= 50, "Ambient motion changes the visible artwork within one second during a countdown.");
            Assert.Equal(0, ChangedPixels(middle, restored));
            Assert.Equal(bounds, landscape.Bounds);
            if (theme == "cosmos")
            {
                // Follow the large violet disk, ignoring isolated white stars and the dark nebula.
                Assert.True(PlanetHeight(start) > PlanetHeight(middle) && PlanetHeight(middle) > PlanetHeight(end),
                    "The planet should rise along with its counterpart in the tray.");
            }

            landscape.SetScene(theme, null);
            using var indefinite = Capture(window);
            landscape.Animate(1);
            using var moving = Capture(window);
            landscape.Animate(35.999);
            using var beforeLoop = Capture(window);
            landscape.Animate(36.001);
            using var afterLoop = Capture(window);
            landscape.Animate(36);
            using var loop = Capture(window);
            Assert.True(ChangedPixels(indefinite, moving) >= 50, "The indefinite scene moves within one second.");
            var seamDifference = ChangedPixels(beforeLoop, afterLoop);
            Assert.True(seamDifference <= 40, $"The phase seam changes {seamDifference} pixels in 2 ms.");
            Assert.Equal(0, ChangedPixels(indefinite, loop));

            landscape.SetScene("dark", .5);
            Assert.False(landscape.FindControl<ThemeLandscape>("ThemeArt")!.IsVisible);
            Assert.True(landscape.FindControl<Control>("OriginalArt")!.IsVisible);
        }
        finally
        {
            window.Close();
        }
    });

    public static IEnumerable<object[]> CustomPalettes =>
        Appearance.Themes.Where(key => key != "system").Select(key => new object[] { key });

    [Theory]
    [MemberData(nameof(CustomPalettes))]
    public Task PaletteMaintainsTextContrastInItsControlStates(string theme) => PanelTestSession.RunAsync(() =>
    {
        var window = CreateWindow(theme, new Landscape());
        foreach (var (ink, background) in new (string, string)[]
        {
            ("PanelInk", "PanelPaper"), ("PanelMuted", "PanelPaper"), ("PanelAccent", "PanelPaper"),
            ("PanelInk", "PanelTint"), ("PanelMuted", "PanelTint"), ("PanelInk", "PanelSecondary"), ("PanelAccent", "PanelTint"),
            ("PanelMuted", "PanelSecondary"), ("PanelOnAccent", "PanelAccent"), ("PanelOnAccent", "PanelHover"),
            ("PanelWarning", "PanelWarningTint"), ("PanelError", "PanelErrorTint"),
        })
        {
            Assert.True(Contrast(Read(ink), Read(background)) >= 4.5, $"Contrast for {ink} on {background}.");
        }

        Color Read(string resource)
        {
            Assert.True(window.TryFindResource(resource, PanelTheme.Variant(theme), out var value), resource);
            return Assert.IsAssignableFrom<ISolidColorBrush>(value).Color;
        }
    });

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task WrappedSessionDetailsStayReadableOverTheLandscape(double scale) => PanelTestSession.RunAsync(async () =>
    {
        var path = Path.Combine(Path.GetTempPath(), $"amphetamine-theme-contrast-{Guid.NewGuid():N}.json");
        using var main = new MainViewModel(new FakeProvider(), new AppSettings(path)
        {
            Language = "ru", Theme = "aurora", AnimationsEnabled = false,
            AllowClosedLid = true, PreventDisplaySleep = true, OnlyOnMains = true,
        }) { ReadPower = () => true };
        await main.StartWithDurationCommand.ExecuteAsync(30).WaitAsync(TimeSpan.FromSeconds(8));
        var panel = new SessionPanel(main, () => { }, () => { });
        panel.AttachToTray(new PixelRect(450, 0, 22, 24), menuBarTimer: true);
        panel.SetRenderScaling(scale);
        try
        {
            var detail = panel.FindControl<TextBlock>("SessionDetail")!;
            var header = panel.FindControl<StackPanel>("HeaderText")!;
            foreach (var theme in new[] { "aurora", "ocean", "sakura", "dunes", "cosmos", "city", "rain", "koi", "vinyl", "rail", "balloon", "ink" })
            {
                main.Theme = theme;
                Dispatcher.UIThread.RunJobs();
                Assert.True(detail.IsEffectivelyVisible);
                Assert.True(detail.TextLayout.TextLines.Count > 1);
                var origin = detail.TranslatePoint(default, panel)!.Value;
                var foreground = Assert.IsAssignableFrom<ISolidColorBrush>(detail.Foreground).Color;
                header.Opacity = 0;
                using var background = Capture(panel);
                header.Opacity = 1;
                var lowest = double.PositiveInfinity;
                for (var y = (int)Math.Ceiling(origin.Y * scale); y < (origin.Y + detail.TextLayout.Height) * scale; y++)
                {
                    for (var x = (int)Math.Ceiling(origin.X * scale); x < (origin.X + detail.TextLayout.Width) * scale; x++)
                    {
                        var color = background.GetPixel(x, y);
                        lowest = Math.Min(lowest, Contrast(foreground, Color.FromRgb(color.Red, color.Green, color.Blue)));
                    }
                }
                Assert.True(lowest is >= 4.5 and < double.PositiveInfinity, $"{theme} at {scale:0.#}×: contrast {lowest:0.00}.");
            }
        }
        finally
        {
            panel.Close();
            await main.CloseAsync().WaitAsync(TimeSpan.FromSeconds(8));
            File.Delete(path);
        }
    });

    private static Window CreateWindow(string theme, Landscape landscape)
    {
        var window = new Window { Width = 210, Height = 148, Content = landscape };
        window.Styles.Add(new StyleInclude(new Uri("avares://AmphetamineNet/Views/"))
        {
            Source = new Uri("avares://AmphetamineNet/Views/SessionPanelStyles.axaml"),
        });
        PanelTheme.Apply(window, theme, false);
        return window;
    }

    private static double Contrast(Color a, Color b)
    {
        static double Linear(byte value) => value < 11 ? value / (255d * 12.92) : Math.Pow((value / 255d + .055) / 1.055, 2.4);
        static double Luminance(Color color) => .2126 * Linear(color.R) + .7152 * Linear(color.G) + .0722 * Linear(color.B);
        var first = Luminance(a) + .05;
        var second = Luminance(b) + .05;
        return Math.Max(first, second) / Math.Min(first, second);
    }

    private static double PlanetHeight(SKBitmap image)
    {
        int total = 0, count = 0;
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = image.Width * 2 / 3; x < image.Width; x++)
            {
                var pixel = image.GetPixel(x, y);
                if (pixel.Red > 150 && pixel.Blue > 155 && pixel.Red - pixel.Green > 22)
                {
                    total += y;
                    count++;
                }
            }
        }
        Assert.True(count > 100, "The planet must remain visible.");
        return (double)total / count;
    }

    private static int ChangedPixels(SKBitmap before, SKBitmap after)
    {
        var changed = 0;
        for (var y = 0; y < before.Height; y++)
        {
            for (var x = 0; x < before.Width; x++)
            {
                var a = before.GetPixel(x, y);
                var b = after.GetPixel(x, y);
                if (Math.Abs(a.Red - b.Red) + Math.Abs(a.Green - b.Green) + Math.Abs(a.Blue - b.Blue) > 24)
                {
                    changed++;
                }
            }
        }
        return changed;
    }

    private static SKBitmap Capture(Window window)
    {
        using var rendered = Assert.IsAssignableFrom<Bitmap>(window.CaptureRenderedFrame());
        using var png = new MemoryStream();
        rendered.Save(png, PngBitmapEncoderOptions.Default);
        png.Position = 0;
        return SKBitmap.Decode(png);
    }

    private sealed class FakeProvider : IKeepAwakeProvider
    {
        public bool SupportsClosedLid => true;
        public AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken token) =>
            new(options.AllowClosedLid, options.PreventDisplaySleep);
        public void Release() { }
        public void Dispose() { }
    }
}
