using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SkiaSharp;
using Xunit.Abstractions;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class MenuReadabilityTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task LabelsAndActiveTabStandOutAgainstThePaintedMenu(int scale) => PanelTestSession.RunAsync(async () =>
    {
        var path = Path.Combine(Path.GetTempPath(), $"amphetamine-menu-{Guid.NewGuid():N}.json");
        using var main = new MainViewModel(new FakeProvider(), new AppSettings(path)
        {
            Language = "ru", Theme = "light", AnimationsEnabled = false,
            AllowClosedLid = true, PreventDisplaySleep = true, OnlyOnMains = true,
        }) { ReadPower = () => true };
        var login = LoginStartup.ForLinux(Path.GetTempPath(), null, null);
        await using var preferences = new DesktopPreferences(main, null, true, () => { }, login);
        var panel = new SessionPanel(main, () => { }, () => { }) { Preferences = preferences };
        var failures = new List<string>();
        double lowest = double.MaxValue, weakestTab = double.MaxValue, weakestSwitch = double.MaxValue;
        var count = 0;
        try
        {
            panel.AttachToTray(new PixelRect(450, 0, 22, 24), menuBarTimer: true);
            panel.SetRenderScaling(scale);
            foreach (var theme in Appearance.Themes.Skip(1))
            {
                main.Theme = theme;
                Dispatcher.UIThread.RunJobs();
                var mode = panel.FindControl<Button>("DurationMode")!;
                var other = panel.FindControl<Button>("DeadlineMode")!;
                using var background = CheckText("idle");
                CheckSwitch("DisplaySwitch", background, true);
                CheckSwitch("LidSwitch", background, true);
                CheckSwitch("PowerSwitch", background, true);
                var tab = Contrast(Sample(mode), Sample(other));
                weakestTab = Math.Min(weakestTab, tab);
                if (tab < 3)
                {
                    failures.Add($"{theme} tab {tab:0.00}");
                }

                Color Sample(Button button)
                {
                    var p = button.TranslatePoint(new Point(7, 9), panel)!.Value * scale;
                    return Pixel(background, (int)p.X, (int)p.Y);
                }
            }

            await main.StartWithDurationCommand.ExecuteAsync(30).WaitAsync(TimeSpan.FromSeconds(8));
            foreach (var theme in Appearance.Themes.Skip(1))
            {
                main.Theme = theme;
                Dispatcher.UIThread.RunJobs();
                var row = panel.FindControl<Grid>("LidRow")!;
                panel.MouseMove(row.TranslatePoint(new Point(27, 21), panel)!.Value);
                using var active = CheckText("active");
                panel.ShowAppearance(true);
                using var gallery = CheckText("gallery");
                CheckSwitch("MotionSwitch", gallery, false);
                panel.ShowAppearance(false);
            }
            panel.OpenPreferences();
            await preferences.Operation;
            foreach (var theme in Appearance.Themes.Skip(1))
            {
                main.Theme = theme;
                using var settings = CheckText("settings");
            }
            var page = Assert.IsType<PreferencesPage>(panel.PreferencesHost.Content);
            page.ControlsTab.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            foreach (var theme in Appearance.Themes.Skip(1))
            {
                main.Theme = theme;
                using var controls = CheckText("controls");
            }
            page.StatusTab.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await preferences.Operation;
            foreach (var theme in Appearance.Themes.Skip(1))
            {
                main.Theme = theme;
                using var status = CheckText("status");
            }
            output.WriteLine($"{scale}x: {count} labels. Lowest contrast {lowest:0.000}, active tab {weakestTab:0.000}, switch {weakestSwitch:0.000}.");
            Assert.True(failures.Count == 0, string.Join(" | ", failures.Distinct().Take(15)));
        }
        finally
        {
            panel.Close();
            await main.CloseAsync().WaitAsync(TimeSpan.FromSeconds(8));
            File.Delete(path);
        }

        void CheckSwitch(string name, SKBitmap bitmap, bool expected)
        {
            var toggle = panel.FindControl<ToggleSwitch>(name)!;
            Assert.Equal(expected, toggle.IsChecked);
            var track = toggle.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "SwitchKnobBounds");
            // One end of the track contains the knob. The opposite end exposes the track itself.
            Color Sample(double x)
            {
                var point = track.TranslatePoint(new Point(x, track.Bounds.Height / 2), panel)!.Value * scale;
                return Pixel(bitmap, (int)point.X, (int)point.Y);
            }
            var inset = track.Bounds.Height / 2;
            var ratio = Contrast(Sample(inset), Sample(track.Bounds.Width - inset));
            weakestSwitch = Math.Min(weakestSwitch, ratio);
            if (ratio < 3)
            {
                failures.Add($"{main.Theme} {name} {ratio:0.00}");
            }
        }

        SKBitmap CheckText(string state)
        {
            Dispatcher.UIThread.RunJobs();
            var labels = panel.GetVisualDescendants().OfType<TextBlock>()
                .Where(t => t.IsEffectivelyVisible && t.IsEffectivelyEnabled && t.Opacity == 1 &&
                    !string.IsNullOrWhiteSpace(t.Text) && t.Foreground is ISolidColorBrush && t.Bounds.Width > 0)
                .ToArray();
            Assert.True(labels.Length > 8);
            using var visible = Capture(panel);
            foreach (var label in labels)
            {
                label.Opacity = 0;
            }
            var back = Capture(panel);
            foreach (var label in labels)
            {
                label.Opacity = 1;
                var origin = label.TranslatePoint(default, panel)!.Value * scale;
                var foreground = ((ISolidColorBrush)label.Foreground!).Color;
                double ratio = double.MaxValue;
                // The glyph mask excludes whitespace. Compare the specified ink with the
                // actual layer behind each letter, not anti-aliased edges with their neighbours.
                for (var y = Math.Max(0, (int)origin.Y); y < Math.Min(back.Height, origin.Y + label.Bounds.Height * scale); y++)
                {
                    for (var x = Math.Max(0, (int)origin.X); x < Math.Min(back.Width, origin.X + label.Bounds.Width * scale); x++)
                    {
                        if (visible.GetPixel(x, y) != back.GetPixel(x, y))
                        {
                            ratio = Math.Min(ratio, Contrast(foreground, Pixel(back, x, y)));
                        }
                    }
                }
                if (ratio < 4.5 || ratio == double.MaxValue)
                {
                    failures.Add($"{main.Theme} {state} {label.Name ?? label.Text} {(ratio == double.MaxValue ? 0 : ratio):0.00}");
                }
                count++;
                lowest = Math.Min(lowest, ratio);
            }
            return back;
        }
    });

    private static Color Pixel(SKBitmap image, int x, int y)
    {
        var pixel = image.GetPixel(x, y);
        return Color.FromRgb(pixel.Red, pixel.Green, pixel.Blue);
    }

    private static double Contrast(Color first, Color second)
    {
        static double Linear(byte v) => v <= 10 ? v / 3294.6 : Math.Pow((v / 255d + .055) / 1.055, 2.4);
        static double Light(Color c) => .2126 * Linear(c.R) + .7152 * Linear(c.G) + .0722 * Linear(c.B) + .05;
        var a = Light(first);
        var b = Light(second);
        return Math.Max(a, b) / Math.Min(a, b);
    }

    private static SKBitmap Capture(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = Assert.IsAssignableFrom<Bitmap>(window.CaptureRenderedFrame());
        using var stream = new MemoryStream();
        frame.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        return SKBitmap.Decode(stream);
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
