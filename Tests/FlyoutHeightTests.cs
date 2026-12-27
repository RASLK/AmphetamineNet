using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class FlyoutHeightTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task KeyboardExpansionAndCollapseKeepTheTrayEdgeFixed(bool below) => WithPanel(below, async (vm, panel, anchor) =>
    {
        var closed = panel.Bounds.Height;
        var frames = new List<(PixelPoint Position, PixelSize Size)>();
        var scale = OperatingSystem.IsMacOS() ? 1 : panel.Screens.Primary!.Scaling;
        panel.SizeChanged += (_, e) => frames.Add((panel.Position, PixelSize.FromSize(e.NewSize, scale)));

        // Establish the exact target in the same layout without relying on fixed text metrics.
        vm.SetReducedMotion(true);
        Press(panel, "More");
        var open = panel.Bounds.Height;
        Assert.True(open > closed);
        Press(panel, "More");
        Assert.Equal(closed, panel.Bounds.Height);
        vm.SetReducedMotion(false);

        frames.Clear();
        Press(panel, "More");
        await WaitFor(() => panel.Bounds.Height == open);
        AssertFrames(frames, closed, open, scale, anchor, below, growing: true);
        Assert.True(panel.FindControl<Button>("More")!.IsFocused);

        frames.Clear();
        Press(panel, "More");
        await WaitFor(() => panel.Bounds.Height == closed);
        AssertFrames(frames, closed, open, scale, anchor, below, growing: false);
    });

    [Fact]
    public Task PageChangeCanReverseMidTransitionAndStillHonorsReducedMotion() => WithPanel(true, async (vm, panel, _) =>
    {
        var mainHeight = panel.Bounds.Height;
        vm.SetReducedMotion(true);
        panel.ShowAppearance(true);
        using var renderedPage = panel.CaptureRenderedFrame();
        var pageHeight = panel.Bounds.Height;
        Assert.NotEqual(mainHeight, pageHeight);
        panel.ShowAppearance(false);
        using var renderedMain = panel.CaptureRenderedFrame();
        vm.SetReducedMotion(false);

        panel.ShowAppearance(true);
        FlushLayout(panel);
        Assert.Equal(mainHeight, panel.Bounds.Height);
        await WaitFor(() => Between(panel.Bounds.Height, mainHeight, pageHeight));
        var mid = panel.Bounds.Height;
        panel.ShowAppearance(false);
        FlushLayout(panel);
        Assert.Equal(mid, panel.Bounds.Height);
        Assert.True(panel.FindControl<Button>("AppearanceButton")!.IsFocused);
        await WaitFor(() => panel.Bounds.Height == mainHeight);

        panel.ShowAppearance(true);
        FlushLayout(panel);
        Assert.Equal(mainHeight, panel.Bounds.Height);
        vm.SetReducedMotion(true);
        using var settledPage = panel.CaptureRenderedFrame();
        Assert.Equal(pageHeight, panel.Bounds.Height);
    });

    [Fact]
    public Task ReopeningDuringAnExpansionStartsAtTheCollapsedHeight() => WithPanel(true, async (_, panel, anchor) =>
    {
        var closed = panel.Bounds.Height;
        Press(panel, "More");
        await WaitFor(() => panel.Bounds.Height > closed);
        panel.DismissFlyout();
        Assert.False(panel.IsVisible);

        panel.AttachToTray(anchor, menuBarTimer: true);
        using var firstFrame = panel.CaptureRenderedFrame();
        Assert.Equal(PixelSize.FromSize(new Size(panel.Width, closed), panel.RenderScaling), firstFrame?.PixelSize);
        Assert.Equal(closed, panel.Bounds.Height);
        Assert.False(panel.FindControl<Grid>("MoreDurations")!.IsVisible);
        var resized = false;
        panel.SizeChanged += (_, _) => resized = true;
        await Task.Delay(250);
        Assert.False(resized);
    });

    [Fact]
    public Task AShortWorkingAreaKeepsTheFooterAndKeyboardScrollReachable() => WithPanel(true, (vm, panel, _) =>
    {
        vm.SetReducedMotion(true);
        panel.MaxHeight = 350;
        Press(panel, "More");
        var surface = panel.FindControl<ScrollViewer>("Surface")!;
        var power = panel.FindControl<ToggleSwitch>("PowerSwitch")!;
        var footer = panel.FindControl<StackPanel>("Footer")!;
        Assert.Equal(350, panel.Bounds.Height);
        Assert.True(surface.Extent.Height > surface.Viewport.Height);
        Assert.True(footer.IsEffectivelyVisible && footer.Bounds.Bottom <= panel.Bounds.Height);

        Assert.True(power.Focus(NavigationMethod.Tab));
        power.BringIntoView();
        FlushLayout(panel);
        Assert.True(surface.Offset.Y > 0);
        Assert.True(power.IsFocused);
        return Task.CompletedTask;
    });

    private static void AssertFrames(List<(PixelPoint Position, PixelSize Size)> frames, double closed, double open,
        double scale, PixelRect anchor, bool below, bool growing)
    {
        var from = growing ? closed : open;
        var to = growing ? open : closed;
        var previous = PixelSize.FromSize(new Size(0, from), scale).Height;
        var last = PixelSize.FromSize(new Size(0, to), scale).Height;
        Assert.Contains(frames, frame => Between(frame.Size.Height / scale, closed, open));
        var left = frames[0].Position.X;
        foreach (var (position, size) in frames)
        {
            Assert.Equal(left, position.X);
            Assert.Equal(below ? anchor.Bottom : anchor.Y, below ? position.Y : position.Y + size.Height);
            Assert.InRange(size.Height, Math.Min(previous, last), Math.Max(previous, last));
            previous = size.Height;
        }
        Assert.Equal(last, previous);
    }

    private static bool Between(double value, double a, double b) => value > Math.Min(a, b) && value < Math.Max(a, b);

    private static void Press(SessionPanel panel, string name)
    {
        Assert.True(panel.FindControl<Button>(name)!.Focus(NavigationMethod.Tab));
        panel.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        panel.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        FlushLayout(panel);
    }

    private static void FlushLayout(SessionPanel panel)
    {
        panel.UpdateLayout();
        // Headless posts the window's resize notification on Send, like X11.
        Dispatcher.UIThread.RunJobs(DispatcherPriority.Send);
        panel.UpdateLayout();
    }

    private static async Task WaitFor(Func<bool> ready)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(4));
        while (!ready())
        {
            await Task.Delay(10, limit.Token);
        }
    }

    private static Task WithPanel(bool below, Func<MainViewModel, SessionPanel, PixelRect, Task> test) =>
        PanelTestSession.RunAsync(async () =>
        {
            var dir = Directory.CreateTempSubdirectory("flyout-height-");
            var settings = new AppSettings(Path.Combine(dir.FullName, "settings.json"))
            {
                Theme = "light", Language = "en", AnimationsEnabled = true,
            };
            using var vm = new MainViewModel(new FakePower(), settings) { ReadPower = () => false };
            var panel = new SessionPanel(vm, () => { }, () => { }) { ReuseFlyout = true };
            var work = panel.Screens.Primary!.WorkingArea;
            var anchor = new PixelRect(work.Center.X - 11, below ? work.Y + 1 : work.Bottom - 25, 22, 24);
            try
            {
                panel.PrepareFlyout();
                panel.AttachToTray(anchor, menuBarTimer: true);
                using var firstFrame = panel.CaptureRenderedFrame();
                Assert.Equal(PixelSize.FromSize(panel.DesiredSize, panel.RenderScaling), firstFrame?.PixelSize);
                await test(vm, panel, anchor);
            }
            finally
            {
                panel.Close();
                await vm.CloseAsync().WaitAsync(TimeSpan.FromSeconds(8));
                dir.Delete(true);
            }
        });

    private sealed class FakePower : IKeepAwakeProvider
    {
        public bool SupportsClosedLid => false;
        public AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken token) => throw new InvalidOperationException();
        public void Release() { }
        public void Dispose() { }
    }
}
