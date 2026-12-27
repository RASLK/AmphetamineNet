using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AmphetamineNet.Services;
using AmphetamineNet.Views;
using SkiaSharp;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class OptionArtTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task AllOptionsShowTheirStateAndAnimateOnHover(int scale) => WithArt(scale, (window, art) =>
    {
        foreach (var kind in Enum.GetValues<OptionKind>())
        {
            var designs = new HashSet<string>();
            foreach (var theme in Appearance.Themes.Where(theme => theme != "system"))
            {
                art.Update(theme, kind, false, 0, 0);
                var idle = Capture(window, scale);
                var background = idle[0];
                Assert.True(idle.Count(pixel => Difference(pixel, background) >= 55) >= 100 * scale * scale,
                    $"{theme} {kind}: not enough visible artwork at {scale}×.");
                Assert.True(designs.Add(Fingerprint(idle)), $"{theme} {kind} introduces no palette variation.");
                if (kind == OptionKind.Lid)
                {
                    AssertOrnamentLeavesOpenSpace(idle, scale, theme);
                }

                art.Update(theme, kind, true, 0, 0);
                var enabled = Capture(window, scale);
                Assert.True(Changed(idle, enabled) >= 10 * scale * scale,
                    $"{theme} {kind}: no visible enabled state at {scale}×.");

                foreach (var isOn in new[] { false, true })
                {
                    art.Update(theme, kind, isOn, 1, 0.1);
                    var hover = Capture(window, scale);
                    art.Update(theme, kind, isOn, 1, 0.9);
                    var moving = Capture(window, scale);
                    // Power also animates its cable. Require motion in the motif above it.
                    var motifRows = (kind == OptionKind.Power ? 23 : 30) * scale;
                    Assert.True(Changed(hover, moving, motifRows * 50 * scale) >= 2 * scale * scale,
                        $"{theme} {kind} ({isOn}): no visible movement in the motif at {scale}×.");
                    AssertMarginIsClear(moving, scale);
                }

                art.Update(theme, kind, true, 0, 2);
                Assert.Equal(enabled, Capture(window, scale));
                art.Update(theme, kind, false, 0, 3);
                Assert.Equal(idle, Capture(window, scale));
            }
        }
    });

    [Fact]
    public Task HoverSettlesAndReversesFromTheLastDrawnPose() => WithArt(1, (window, art) =>
    {
        const string theme = "rail";
        var toggle = new ToggleSwitch { IsChecked = false };
        var motion = new SessionPanel.OptionMotion(OptionKind.Lid, art, toggle);
        motion.Reset(theme);
        var idle = Capture(window, 1);
        var now = 0d;

        void Advance(int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                now += 0.04;
                motion.Animate(theme, now);
            }
        }

        motion.Aim(true, now);
        Advance(9);
        var entering = Capture(window, 1);
        Assert.True(Changed(idle, entering) > 0);
        motion.Aim(false, now);
        motion.Animate(theme, now);
        Assert.Equal(entering, Capture(window, 1));
        Advance(2);
        var leaving = Capture(window, 1);
        Assert.True(Changed(entering, leaving) > 0);

        motion.Aim(true, now);
        motion.Animate(theme, now);
        Assert.Equal(leaving, Capture(window, 1));
        Advance(30);
        Assert.False(motion.Moving);
        Assert.Equal(1, art.Hover);
        var settled = Capture(window, 1);
        Advance(10);
        Assert.Equal(settled, Capture(window, 1));

        motion.Aim(false, now);
        Advance(12);
        Assert.False(motion.Moving);
        Assert.Equal(idle, Capture(window, 1));
    });

    [Fact]
    public Task SwitchMarksConfirmedStateAndCanFinishImmediatelyWhenMotionIsOff() => WithArt(1, (window, art) =>
    {
        const string theme = "vinyl";
        var toggle = new ToggleSwitch { IsChecked = false };
        var motion = new SessionPanel.OptionMotion(OptionKind.Power, art, toggle);
        motion.Reset(theme);
        var idle = Capture(window, 1);

        toggle.IsChecked = true;
        motion.ChangePower(theme, true, 0);
        Assert.True(art.IsOn);
        Assert.Equal(idle, Capture(window, 1));
        motion.Animate(theme, 0.05);
        var transition = Capture(window, 1);
        Assert.True(Changed(idle, transition) > 0);

        toggle.IsChecked = false;
        motion.ChangePower(theme, true, 0.05);
        motion.Animate(theme, 0.05);
        Assert.False(art.IsOn);
        Assert.Equal(transition, Capture(window, 1));
        motion.Animate(theme, 0.09);
        Assert.NotEqual(Fingerprint(transition), Fingerprint(Capture(window, 1)));

        toggle.IsChecked = true;
        motion.Reset(theme);
        var enabled = Capture(window, 1);
        Assert.False(motion.Moving);
        Assert.True(Changed(transition, enabled) > 0);
        toggle.IsChecked = false;
        motion.ChangePower(theme, false, 1);
        Assert.False(art.IsOn);
        Assert.False(motion.Moving);
        Assert.Equal(idle, Capture(window, 1));
    });

    [Fact]
    public Task SwitchMotifsHaveDistinctSilhouettesEvenWithOnePalette() => WithSwitch((window, toggle, motion, mark) =>
    {
        var off = new HashSet<string>();
        var on = new HashSet<string>();
        Assert.False(mark.IsHitTestVisible);

        foreach (var theme in Appearance.Themes.Where(theme => theme != "system"))
        {
            toggle.IsChecked = false;
            motion.Reset(theme);
            Assert.True(off.Add(Fingerprint(CaptureMark(window, mark))), $"{theme} has a repeated off motif.");

            toggle.IsChecked = true;
            motion.Reset(theme);
            Assert.True(on.Add(Fingerprint(CaptureMark(window, mark))), $"{theme} has a repeated on motif.");
        }

        toggle.IsEnabled = false;
        Assert.False(mark.IsEffectivelyEnabled);
        Assert.Equal(0, mark.Opacity);
        var disabled = CaptureMark(window, mark);
        motion.Reset("sakura");
        Assert.Equal(disabled, CaptureMark(window, mark));
        toggle.IsEnabled = true;
        Assert.Equal(1, mark.Opacity);
    });

    [Fact]
    public Task SwitchMotifReturnsThroughTheSamePoseWithoutMovingItsTrack() => WithSwitch((window, toggle, motion, mark) =>
    {
        const string theme = "ocean";
        motion.Reset(theme);
        var idle = Capture(window, 1);
        var bounds = mark.Bounds;
        var toggleBounds = toggle.Bounds;

        motion.Aim(true, 0);
        for (var frame = 1; frame <= 5; frame++)
        {
            motion.Animate(theme, frame * 0.04);
        }

        var entering = Capture(window, 1);
        Assert.True(Changed(idle, entering) > 0);
        motion.Aim(false, 0.2);
        motion.Animate(theme, 0.2);
        Assert.Equal(entering, Capture(window, 1));

        motion.Animate(theme, 0.24);
        var leaving = Capture(window, 1);
        Assert.NotEqual(Fingerprint(entering), Fingerprint(leaving));
        motion.Aim(true, 0.24);
        motion.Animate(theme, 0.24);
        Assert.Equal(leaving, Capture(window, 1));

        motion.Aim(false, 0.24);
        for (var frame = 1; frame <= 10; frame++)
        {
            motion.Animate(theme, 0.24 + frame * 0.04);
        }

        Assert.False(motion.Moving);
        Assert.Equal(idle, Capture(window, 1));
        Assert.Equal(bounds, mark.Bounds);
        Assert.Equal(toggleBounds, toggle.Bounds);
        Assert.False(toggle.IsChecked);
    });

    [Fact]
    public Task AnUnchangingClockKeepsTheWinterArtworkStill() => WithArt(1, (window, art) =>
    {
        foreach (var kind in Enum.GetValues<OptionKind>())
        {
            art.Update("newyear", kind, true, 1, 0);
            var frame = Capture(window, 1);
            art.Update("newyear", kind, true, 1, 0);
            Assert.Equal(frame, Capture(window, 1));
        }
    });

    private static Task WithArt(int scale, Action<Window, OptionArt> test) => PanelTestSession.RunAsync(() =>
    {
        var art = new OptionArt
        {
            Width = 44,
            Height = 40,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var window = new Window
        {
            Width = 50,
            Height = 46,
            Background = new SolidColorBrush(Color.FromUInt32(0xFFB6C7DB)),
            Content = art,
        };
        window.SetRenderScaling(scale);
        window.Show();
        try
        {
            test(window, art);
        }
        finally
        {
            window.Close();
        }
    });

    private static Task WithSwitch(Action<Window, ToggleSwitch, SessionPanel.OptionMotion, OptionArt.SwitchMark> test) =>
        PanelTestSession.RunAsync(() =>
        {
            var art = new OptionArt { Opacity = 0 };
            var toggle = new ToggleSwitch { IsChecked = false, OnContent = "", OffContent = "" };
            var motion = new SessionPanel.OptionMotion(OptionKind.Power, art, toggle);
            var window = new Window
            {
                Width = 50,
                Height = 46,
                Background = new SolidColorBrush(Color.FromUInt32(0xFFB6C7DB)),
                Content = new Grid { Children = { art, toggle } },
            };
            var source = new Uri("avares://AmphetamineNet/Views/SessionPanelStyles.axaml");
            window.Styles.Add(new StyleInclude(source) { Source = source });
            PanelTheme.Apply(window, "light", motion: false);
            window.SetRenderScaling(1);
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                var mark = Assert.Single(toggle.GetVisualDescendants().OfType<OptionArt.SwitchMark>());
                var grid = Assert.IsType<Grid>(mark.GetVisualParent());
                var track = grid.Children.OfType<Border>().Single(child => child.Name == "SwitchKnobBounds");
                var knob = grid.Children.OfType<Canvas>().Single(child => child.Name == "PART_SwitchKnob");
                Assert.Equal(track.Bounds, mark.Bounds);
                Assert.True(grid.Children.IndexOf(track) < grid.Children.IndexOf(mark));
                Assert.True(grid.Children.IndexOf(mark) < grid.Children.IndexOf(knob));
                test(window, toggle, motion, mark);
            }
            finally
            {
                window.Close();
            }
        });

    private static SKColor[] CaptureMark(Window window, OptionArt.SwitchMark mark)
    {
        // The native border and its antialiased edge can repaint independently of the mark.
        var center = mark.TranslatePoint(new Point(mark.Bounds.Width / 2, mark.Bounds.Height / 2), window)!.Value;
        const int radius = 7;
        const int diameter = radius * 2 + 1;
        var pixels = Capture(window, 1);
        var region = new SKColor[diameter * diameter];
        var stride = (int)window.ClientSize.Width;
        var first = ((int)center.Y - radius) * stride + (int)center.X - radius;
        for (var y = 0; y < diameter; y++)
        {
            Array.Copy(pixels, first + y * stride, region, y * diameter, diameter);
        }

        return region;
    }

    private static SKColor[] Capture(Window window, int scale)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        using var png = new MemoryStream();
        frame.Save(png, PngBitmapEncoderOptions.Default);
        png.Position = 0;
        using var image = SKBitmap.Decode(png);
        Assert.Equal((50 * scale, 46 * scale), (image.Width, image.Height));
        return image.Pixels;
    }

    private static string Fingerprint(SKColor[] pixels) =>
        Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(pixels.AsSpan())));

    private static int Changed(SKColor[] first, SKColor[] second, int maximum = int.MaxValue) => first.Zip(second).Take(maximum).Count(pair =>
        Difference(pair.First, pair.Second) >= 22);

    private static int Difference(SKColor a, SKColor b) =>
        Math.Abs(a.Red - b.Red) + Math.Abs(a.Green - b.Green) + Math.Abs(a.Blue - b.Blue);

    private static void AssertOrnamentLeavesOpenSpace(SKColor[] pixels, int scale, string theme)
    {
        var background = pixels[0];
        var width = 50 * scale;
        var covered = 0;
        for (var y = 6 * scale; y < 24 * scale; y++)
        {
            for (var x = 8 * scale; x < 42 * scale; x++)
            {
                if (Difference(background, pixels[y * width + x]) >= 55)
                {
                    covered++;
                }
            }
        }

        Assert.True(covered <= 320 * scale * scale,
            $"{theme}: the artwork above the closed lid fills too much of the space at {scale}×.");
    }

    private static void AssertMarginIsClear(SKColor[] pixels, int scale)
    {
        var background = pixels[0];
        var width = 50 * scale;
        for (var y = 0; y < 46 * scale; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (y < 3 * scale || y >= 43 * scale || x < 3 * scale || x >= 47 * scale)
                {
                    Assert.Equal(background, pixels[y * width + x]);
                }
            }
        }
    }
}
