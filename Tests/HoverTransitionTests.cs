using System.Reflection;
using System.Runtime.InteropServices;
using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SkiaSharp;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class HoverTransitionTests
{
    public static IEnumerable<object[]> ThemeRows => Appearance.Themes
        .Select(theme => new object[] { theme, "DisplayRow", true });

    [Theory]
    [MemberData(nameof(ThemeRows))]
    [InlineData("dark", "AppearanceButton", true)]
    [InlineData("newyear", "AppearanceButton", true)]
    [InlineData("newyear", "LidRow", true)]
    [InlineData("glass", "PowerRow", true)]
    [InlineData("light", "Start15", true)]
    [InlineData("dark", "AppearanceButton", false)]
    public Task HighlightMovesDirectlyBetweenRestAndHover(string theme, string name, bool motion) =>
        WithPanel(theme, panel =>
        {
            var target = panel.FindControl<Control>(name)!;
            Animatable surface = target is Button button ? Presenter(button)
                : target.GetVisualDescendants().OfType<Border>().Single(border => border.Classes.Contains("row-fill"));
            var clock = new FrameClock(surface);
            var idlePoint = PointAt(panel, panel.FindControl<Control>("Header")!, .5, .15);
            var hoverPoint = PointAt(panel, target, .5, .5);
            var sample = target is Button ? PointAt(panel, target, .5, .15) : PointAt(panel, target, .005, .45);
            panel.MouseMove(idlePoint);
            var idle = CaptureFrames(clock, panel, sample)[^1];
            var bounds = target.Bounds;

            panel.MouseMove(hoverPoint);
            Assert.True(target.IsPointerOver);
            var entering = CaptureFrames(clock, panel, sample);
            panel.MouseMove(idlePoint);
            Assert.False(target.IsPointerOver);
            var leaving = CaptureFrames(clock, panel, sample);

            var hovered = entering[^1];
            Assert.NotEqual(idle, hovered);
            Assert.Equal(idle, leaving[^1]);
            Assert.Equal(bounds, target.Bounds);
            if (motion)
            {
                Assert.Contains(entering, frame => frame != idle && frame != hovered);
                AssertMonotonic([idle, .. entering], name, "enter");
                AssertMonotonic([hovered, .. leaving], name, "leave");

                panel.MouseMove(hoverPoint);
                var partway = CaptureFrames(clock, panel, sample, count: 4)[^1];
                Assert.NotEqual(idle, partway);
                Assert.NotEqual(hovered, partway);
                panel.MouseMove(idlePoint);
                var reversing = CaptureFrames(clock, panel, sample);
                Assert.Equal(partway, reversing[0]);
                Assert.Equal(idle, reversing[^1]);
                AssertMonotonic([partway, .. reversing], name, "reverse");
            }
            else
            {
                Assert.All(entering, frame => Assert.Equal(hovered, frame));
                Assert.All(leaving, frame => Assert.Equal(idle, frame));
            }
        }, motion: motion);

    [Theory]
    [InlineData("dark", false)]
    [InlineData("newyear", true)]
    [InlineData("glass", false)]
    public Task ARowKeepsOneHighlightWhenThePointerCrossesItsSwitch(string theme, bool isChecked) =>
        WithPanel(theme, panel =>
        {
            var row = panel.FindControl<Grid>("PowerRow")!;
            var toggle = panel.FindControl<ToggleSwitch>("PowerSwitch")!;
            Assert.Equal(isChecked, toggle.IsChecked);
            var paint = row.GetVisualDescendants().OfType<Border>().Single(border => border.Classes.Contains("row-fill"));
            var area = Part<Grid>(toggle, "SwitchAreaGrid");
            var track = Part<Border>(toggle, "SwitchKnobBounds");
            var outline = Part<Border>(toggle, "OuterBorder");
            var clock = new FrameClock(paint, track);
            var rowPoint = PointAt(panel, row, .48, .55);
            var switchPoint = PointAt(panel, area, .5, .5);
            var sample = PointAt(panel, track, .5, .24);
            panel.MouseMove(rowPoint);
            Assert.True(row.IsPointerOver);
            Assert.False(toggle.IsPointerOver);
            var stable = CaptureFrames(clock, panel, sample)[^1];
            var areaColor = area.Background;
            var trackStroke = track.BorderBrush;
            var outerStroke = outline.BorderBrush;
            if (!isChecked)
            {
                var brush = Assert.IsAssignableFrom<ISolidColorBrush>(outerStroke);
                Assert.True(brush.Color.A > 0 && brush.Opacity > 0);
                Assert.True(outline.BorderThickness.Left > 0);
            }

            panel.MouseMove(switchPoint);
            Assert.True(toggle.IsPointerOver);
            Assert.True(row.IsPointerOver);
            Assert.All(CaptureFrames(clock, panel, sample), frame => Assert.Equal(stable, frame));
            Assert.Equal(areaColor, area.Background);
            Assert.Equal(trackStroke, track.BorderBrush);
            Assert.Equal(outerStroke, outline.BorderBrush);

            panel.MouseMove(rowPoint);
            Assert.False(toggle.IsPointerOver);
            Assert.All(CaptureFrames(clock, panel, sample), frame => Assert.Equal(stable, frame));
            Assert.Equal(isChecked, toggle.IsChecked);
        }, onlyOnMains: isChecked);

    [Theory]
    [InlineData("forest", true)]
    [InlineData("sunset", false)]
    public Task SelectedProfileKeepsItsPaintUnderKeyboardFocusAndNestedHover(string theme, bool motion) =>
        PanelTestSession.RunAsync(() =>
        {
            var picker = new ProfilePicker(SessionProfile.Defaults(), true, _ => throw new InvalidOperationException(), _ => { });
            var window = new Window { Width = 400, Height = 470, Content = picker };
            var source = new Uri("avares://AmphetamineNet/Views/SessionPanelStyles.axaml");
            window.Styles.Add(new StyleInclude(source) { Source = source });
            PanelTheme.Apply(window, theme, motion: false);
            window.Show();
            try
            {
                var pane = picker.FindControl<Border>("BrowsePane")!;
                var clock = new FrameClock(pane);
                PanelTheme.Apply(window, theme, motion);
                Dispatcher.UIThread.RunJobs();
                var list = picker.FindControl<ListBox>("ProfileList")!;
                var row = Assert.IsType<ListBoxItem>(list.SelectedItem);
                var rowPaint = Presenter(row);
                var start = Assert.Single(row.GetVisualDescendants().OfType<Button>());
                var startPaint = Presenter(start);
                var rowPoint = PointAt(window, row, .15, .55);
                var sample = PointAt(window, row, .02, .5);
                var startPoint = PointAt(window, start, .5, .5);
                var outside = new Point(2, 450);
                window.MouseMove(outside);
                var selected = CaptureFrames(clock, window, sample)[^1];
                var selectedOutline = BrushColor(rowPaint.BorderBrush);
                var ink = BrushColor(rowPaint.Foreground);
                var startBackground = BrushColor(startPaint.Background);
                Assert.NotEqual(ink, selectedOutline);
                Assert.True(row.Focus(NavigationMethod.Tab));
                Assert.Equal(ink, BrushColor(rowPaint.BorderBrush));

                window.MouseMove(rowPoint);
                Assert.True(row.IsPointerOver);
                Assert.False(start.IsPointerOver);
                Assert.All(CaptureFrames(clock, window, sample), frame => Assert.Equal(selected, frame));
                window.MouseMove(startPoint);
                Assert.True(start.IsPointerOver);
                Assert.All(CaptureFrames(clock, window, sample), frame => Assert.Equal(selected, frame));
                Assert.Equal(startBackground, BrushColor(startPaint.Background));
                Assert.Equal(ink, BrushColor(rowPaint.Foreground));
                Assert.Equal(ink, BrushColor(rowPaint.BorderBrush));

                Assert.True(start.Focus(NavigationMethod.Tab));
                var actionFocus = BrushColor(startPaint.BorderBrush);
                Assert.Equal(ink, actionFocus);
                window.MouseMove(outside);
                Assert.False(row.IsPointerOver);
                Assert.Equal(selectedOutline, BrushColor(rowPaint.BorderBrush));
                Assert.Equal(actionFocus, BrushColor(startPaint.BorderBrush));
                Assert.All(CaptureFrames(clock, window, sample), frame => Assert.Equal(selected, frame));
                Assert.Same(row, list.SelectedItem);
            }
            finally
            {
                window.Close();
            }
        });

    private static SKColor[] CaptureFrames(FrameClock clock, Window panel, Point sample, int count = 15)
    {
        var frames = new SKColor[count];
        for (var frame = 0; frame < frames.Length; frame++)
        {
            clock.Advance();
            frames[frame] = Paint(panel, sample);
        }
        return frames;
    }

    private static void AssertMonotonic(SKColor[] frames, string name, string direction)
    {
        AssertChannel(frames.Select(frame => frame.Red).ToArray());
        AssertChannel(frames.Select(frame => frame.Green).ToArray());
        AssertChannel(frames.Select(frame => frame.Blue).ToArray());

        void AssertChannel(byte[] levels)
        {
            var sign = levels[^1] >= levels[0] ? 1 : -1;
            var frontier = (int)levels[0];
            foreach (var level in levels)
            {
                Assert.True(sign * (level - frontier) >= -1, $"{name} {direction}: {string.Join(", ", levels)}");
                frontier = sign > 0 ? Math.Max(level, frontier) : Math.Min(level, frontier);
            }
        }
    }

    private static T Part<T>(Control owner, string name) where T : Control =>
        owner.GetVisualDescendants().OfType<T>().Single(control => control.Name == name && control.TemplatedParent == owner);

    private static ContentPresenter Presenter(Control owner) => Part<ContentPresenter>(owner, "PART_ContentPresenter");

    private static Color BrushColor(IBrush? brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;

    private static Point PointAt(Window panel, Control control, double x, double y) =>
        control.TranslatePoint(new Point(control.Bounds.Width * x, control.Bounds.Height * y), panel)!.Value;

    private static SKColor Paint(Window window, Point point)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame()!;
        using var pixels = frame.Lock();
        int x = (int)point.X, y = (int)point.Y;
        Assert.InRange(x, 0, pixels.Size.Width - 1);
        Assert.InRange(y, 0, pixels.Size.Height - 1);
        Assert.True(pixels.Format == PixelFormat.Bgra8888 || pixels.Format == PixelFormat.Rgba8888);
        var pixel = pixels.Address + y * pixels.RowBytes + x * 4;
        var blueFirst = pixels.Format == PixelFormat.Bgra8888;
        return new SKColor(Marshal.ReadByte(pixel, blueFirst ? 2 : 0), Marshal.ReadByte(pixel, 1),
            Marshal.ReadByte(pixel, blueFirst ? 0 : 2), Marshal.ReadByte(pixel, 3));
    }

    private static Task WithPanel(string theme, Action<SessionPanel> test, bool onlyOnMains = false, bool motion = true) => PanelTestSession.RunAsync(async () =>
    {
        var directory = Directory.CreateTempSubdirectory("amphetamine-hover-");
        using var main = new MainViewModel(new FakeProvider(), new AppSettings(Path.Combine(directory.FullName, "settings.json"))
        {
            Language = "en",
            Theme = theme,
            AnimationsEnabled = false,
            OnlyOnMains = onlyOnMains,
        }) { ReadPower = () => true };
        var panel = new SessionPanel(main, () => { }, () => { });
        panel.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            PanelTheme.Apply(panel, theme, motion);
            Dispatcher.UIThread.RunJobs();
            test(panel);
        }
        finally
        {
            panel.Close();
            await main.CloseAsync().WaitAsync(TimeSpan.FromSeconds(8));
            directory.Delete(recursive: true);
        }
    });

    private sealed class FrameClock
    {
        // Headless rendering uses wall-clock timestamps. Give the tested transitions
        // their own Avalonia clock so every intermediate frame is sampled under load.
        private static readonly PropertyInfo Clock = typeof(Animatable).GetProperty("Clock", BindingFlags.Instance | BindingFlags.NonPublic)!;
        private static readonly Type ClockType = typeof(Animatable).Assembly.GetType("Avalonia.Animation.ClockBase", throwOnError: true)!;
        private static readonly MethodInfo Pulse = ClockType.GetMethod("Pulse", BindingFlags.Instance | BindingFlags.NonPublic)!;
        private readonly object _clock = Activator.CreateInstance(ClockType, nonPublic: true)!;
        private TimeSpan _time;

        public FrameClock(params Animatable[] controls)
        {
            foreach (var control in controls)
            {
                Clock.SetValue(control, _clock);
            }
        }

        public void Advance()
        {
            _time += TimeSpan.FromMilliseconds(16);
            Pulse.Invoke(_clock, [_time]);
        }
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
