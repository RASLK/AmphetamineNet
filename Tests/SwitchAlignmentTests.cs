using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SkiaSharp;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class SwitchAlignmentTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task AllMenuMotifsStayCenteredAndClearOfTheKnob(int scale) => WithPanel(scale, (panel, model) =>
    {
        foreach (var state in new[] { false, true })
        {
            model.PreventDisplaySleep = model.AllowClosedLid = model.OnlyOnMains = state;
            foreach (var theme in Appearance.Themes.Where(theme => theme != "system"))
            {
                model.Theme = theme;
                Dispatcher.UIThread.RunJobs();
                var switches = new[] { "Power", "Display", "Lid" }.Select(kind => FindSwitch(panel, kind)).ToArray();
                foreach (var item in switches)
                {
                    Assert.Equal(state, item.Toggle.IsChecked);
                    var track = InPanel(item.Track, panel);
                    var row = InPanel(item.Row, panel);
                    Assert.True(Math.Abs(track.Center.Y - row.Center.Y) <= 0.5,
                        $"{theme} {item.Toggle.Name} at {scale}×: track center is {track.Center.Y - row.Center.Y:0.##} DIP from the row center.");
                    // Measure the entire motif, including any ink the thumb could hide.
                    item.Knob.Opacity = 0;
                }

                using var idle = Capture(panel);
                foreach (var item in switches)
                {
                    item.Mark.Update(OptionArt.ThemeIndex(theme), 1, 1, state ? 1 : 0);
                }
                using var hover = Capture(panel);
                foreach (var item in switches)
                {
                    item.Mark.Opacity = 0;
                }
                using var unmarked = Capture(panel);
                foreach (var item in switches)
                {
                    var track = InPanel(item.Track, panel);
                    var knob = InPanel(item.Knob.Children.Single(child => child.Opacity == 1), panel);
                    CheckPose(idle);
                    CheckPose(hover);
                    item.Mark.Update(OptionArt.ThemeIndex(theme), 0, 0, state ? 1 : 0);
                    item.Mark.Opacity = 1;
                    item.Knob.Opacity = 1;

                    void CheckPose(SKBitmap marked)
                    {
                        var ink = FindInk(marked, unmarked, track, scale);
                        var context = $"{theme} {item.Toggle.Name} ({state}) at {scale}×";
                        Assert.True(ink.Width >= 4 && ink.Height >= 2, $"{context}: mark is too small or missing ({ink}).");
                        Assert.True(Math.Abs(ink.Center.X - track.Center.X) <= 0.75 &&
                            Math.Abs(ink.Center.Y - track.Center.Y) <= 0.75,
                            $"{context}: ink center is {ink.Center - track.Center} DIP from the track center.");
                        Assert.True(state ? ink.Right <= knob.Left : knob.Right <= ink.Left,
                            $"{context}: mark {ink} crosses knob {knob}.");
                    }
                }
            }
        }
    });

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task PowerMotifClearsTheKnobDuringDrag(int scale) => WithPanel(scale, (panel, model) =>
    {
        model.Theme = "newyear";
        Dispatcher.UIThread.RunJobs();
        var item = FindSwitch(panel, "Power");
        var track = InPanel(item.Track, panel);
        var start = InPanel(item.Knob.Children.Single(child => child.Opacity == 1), panel).Center;
        panel.MouseMove(start);
        panel.MouseDown(start, MouseButton.Left);
        try
        {
            panel.MouseMove(track.Center, RawInputModifiers.LeftMouseButton);
            Dispatcher.UIThread.RunJobs();
            var knob = InPanel(item.Knob.Children.Single(child => child.Opacity == 1), panel);
            Assert.True(knob.Center == track.Center, $"Knob drag stopped at {knob.Center - track.Center} DIP from the track center.");
            // Hide the thumb for both captures to detect any ink it would otherwise cover.
            item.Knob.Opacity = 0;
            using var dragged = Capture(panel);
            item.Mark.Opacity = 0;
            using var unmarked = Capture(panel);
            Assert.Equal(default, FindInk(dragged, unmarked, track, scale));
        }
        finally
        {
            item.Knob.Opacity = 1;
            item.Mark.Opacity = 1;
            panel.MouseUp(track.Center, MouseButton.Left);
        }
    });

    private static Task WithPanel(int scale, Action<SessionPanel, MainViewModel> test) => PanelTestSession.RunAsync(async () =>
    {
        var path = Path.Combine(Path.GetTempPath(), $"amphetamine-switch-{Guid.NewGuid():N}.json");
        using var model = new MainViewModel(new FakeProvider(), new AppSettings(path)
        {
            Language = "ru", AnimationsEnabled = false,
        }) { ReadPower = () => true };
        var panel = new SessionPanel(model, () => { }, () => { });
        try
        {
            panel.AttachToTray(new PixelRect(450, 0, 22, 24), menuBarTimer: true);
            panel.SetRenderScaling(scale);
            test(panel, model);
        }
        finally
        {
            panel.Close();
            await model.CloseAsync().WaitAsync(TimeSpan.FromSeconds(8));
            File.Delete(path);
        }
    });

    private static (Grid Row, ToggleSwitch Toggle, Border Track, Panel Knob, OptionArt.SwitchMark Mark) FindSwitch(
        SessionPanel panel, string kind)
    {
        var row = panel.FindControl<Grid>(kind + "Row")!;
        var toggle = panel.FindControl<ToggleSwitch>(kind + "Switch")!;
        var descendants = toggle.GetVisualDescendants().OfType<Control>().ToArray();
        return (row, toggle, (Border)descendants.Single(child => child.Name == "SwitchKnobBounds"),
            (Panel)descendants.Single(child => child.Name == "PART_MovingKnobs"),
            descendants.OfType<OptionArt.SwitchMark>().Single());
    }

    private static Rect InPanel(Control control, SessionPanel panel) =>
        new(control.TranslatePoint(default, panel)!.Value, control.Bounds.Size);

    private static SKBitmap Capture(SessionPanel panel)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = panel.CaptureRenderedFrame();
        Assert.NotNull(frame);
        using var stream = new MemoryStream();
        frame.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        return SKBitmap.Decode(stream);
    }

    private static Rect FindInk(SKBitmap marked, SKBitmap unmarked, Rect track, int scale)
    {
        var left = int.MaxValue;
        var top = int.MaxValue;
        var right = 0;
        var bottom = 0;
        for (var y = (int)(track.Top * scale); y < track.Bottom * scale; y++)
        {
            for (var x = (int)(track.Left * scale); x < track.Right * scale; x++)
            {
                var a = marked.GetPixel(x, y);
                var b = unmarked.GetPixel(x, y);
                if (Math.Abs(a.Red - b.Red) + Math.Abs(a.Green - b.Green) + Math.Abs(a.Blue - b.Blue) < 12)
                {
                    continue;
                }

                left = Math.Min(left, x);
                top = Math.Min(top, y);
                right = Math.Max(right, x + 1);
                bottom = Math.Max(bottom, y + 1);
            }
        }

        return right == 0 ? default : new Rect(left / (double)scale, top / (double)scale,
            (right - left) / (double)scale, (bottom - top) / (double)scale);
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
