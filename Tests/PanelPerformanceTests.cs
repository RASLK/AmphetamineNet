using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;
using SkiaSharp;
using Xunit.Abstractions;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class PanelPerformanceTests(ITestOutputHelper output)
{
    private static readonly PixelRect Anchor = new(450, 0, 60, 24);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);
    private static readonly FieldInfo Frames = typeof(SessionPanel).GetField("_frames",
        BindingFlags.NonPublic | BindingFlags.Instance)!;

    [PanelPerformance("sample")]
    public Task MeasuresOpenPanel() => WithPanel(async (main, panel, tray) =>
    {
        panel.AttachToTray(Anchor, menuBarTimer: true);
        foreach (var theme in Appearance.Themes)
        {
            main.Theme = theme;
            await main.SettingsWritten.WaitAsync(Timeout);
            await Task.Delay(TimeSpan.FromSeconds(.9));
            var before = tray.Updates;
            var sample = await Measure(panel, TimeSpan.FromSeconds(1.26));
            Assert.True(sample.Ticks >= 15, FormattableString.Invariant(
                $"{theme}: only {sample.Ticks} panel ticks in {sample.Seconds:F3} seconds."));
            Assert.True(tray.Updates > before, theme);
            output.WriteLine(FormattableString.Invariant(
                $"sample {theme} {sample.Ticks} {sample.UiBytes} {sample.ProcessBytes} {sample.Seconds:F3} {sample.UiBytes / (1024d * sample.Ticks):F3} {sample.ProcessBytes / (1024 * sample.Seconds):F3}"));
        }
    });

    [PanelPerformance("first-frame")]
    public Task MeasuresFirstHeadlessFrame() => WithPanel((_, panel, _) =>
    {
        var first = OpenAndCapture();
        var reopens = new double[20];
        for (var index = 0; index < reopens.Length; index++)
        {
            reopens[index] = OpenAndCapture();
        }
        Array.Sort(reopens);
        var median = (reopens[9] + reopens[10]) / 2;
        output.WriteLine(FormattableString.Invariant(
            $"prepared first frame {first:F2} ms, 20 reopens median {median:F2} ms, p95 {reopens[18]:F2} ms"));
        return Task.CompletedTask;

        double OpenAndCapture()
        {
            var start = Stopwatch.GetTimestamp();
            panel.AttachToTray(Anchor, menuBarTimer: true);
            using var frame = panel.CaptureRenderedFrame();
            var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            Assert.True(frame is not null && frame.PixelSize.Width > 0 && frame.PixelSize.Height > 0);
            panel.DismissFlyout();
            RenderPanel();
            return elapsed;
        }
    });

    [PanelPerformance("duration")]
    public Task MeasuresManagedMemoryOverTime() => WithPanel(async (main, panel, tray) =>
    {
        var minutesText = Environment.GetEnvironmentVariable("AMPHETAMINE_PANEL_PERF_MINUTES") ?? "1440";
        Assert.True(double.TryParse(minutesText, NumberStyles.Float, CultureInfo.InvariantCulture, out var minutes)
            && minutes is >= .05 and <= 10080, "Set AMPHETAMINE_PANEL_PERF_MINUTES between 0.05 and 10080.");
        var duration = TimeSpan.FromMinutes(minutes);
        main.Theme = "newyear";
        panel.AttachToTray(Anchor, menuBarTimer: true);
        await main.SettingsWritten.WaitAsync(Timeout);
        await Task.Delay(TimeSpan.FromSeconds(2));

        var path = Path.Combine(Path.GetTempPath(), $"amphetamine-panel-duration-{Guid.NewGuid():N}.csv");
        using var report = new StreamWriter(path) { AutoFlush = true };
        report.WriteLine("elapsed_seconds,interval_panel_ticks,interval_tray_frames,interval_ui_allocated_bytes,interval_process_allocated_bytes,managed_live_bytes");
        report.WriteLine($"0,0,0,0,0,{Retained()}");
        var elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < duration)
        {
            var remaining = duration - elapsed.Elapsed;
            var interval = remaining < TimeSpan.FromMinutes(1) ? remaining : TimeSpan.FromMinutes(1);
            if (interval < TimeSpan.FromMilliseconds(50))
            {
                break;
            }
            var updates = tray.Updates;
            var sample = await Measure(panel, interval);
            Assert.True(sample.Ticks > 0);
            Assert.True(tray.Updates > updates);
            report.WriteLine(FormattableString.Invariant(
                $"{elapsed.Elapsed.TotalSeconds:F3},{sample.Ticks},{tray.Updates - updates},{sample.UiBytes},{sample.ProcessBytes},{Retained()}"));
        }

        panel.DismissFlyout();
        var hiddenUpdates = tray.Updates;
        var hidden = await Measure(panel, TimeSpan.FromSeconds(2));
        Assert.Equal(0, hidden.Ticks);
        Assert.True(tray.Updates > hiddenUpdates);
        output.WriteLine($"Duration report in the temporary directory: {Path.GetFileName(path)}");
    });

    [PanelPerformance("soak")]
    public Task OpensAndDismissesOneThousandTimes() => WithPanel(async (main, panel, tray) =>
    {
        var frames = PanelTimer(panel);
        var preview = panel.FindControl<Image>("TrayPreview")!;
        var previewChanges = 0;
        preview.PropertyChanged += (_, change) =>
        {
            if (change.Property == Image.SourceProperty)
            {
                previewChanges++;
            }
        };
        var ticks = 0;
        frames.Tick += (_, _) => ticks++;

        for (var index = 0; index < 3; index++)
        {
            panel.AttachToTray(Anchor, menuBarTimer: true);
            await SwitchThemes(main, panel, tray);
            panel.DismissFlyout();
            RenderPanel();
        }
        var retainedBefore = Retained();
        var before = GC.GetTotalAllocatedBytes(precise: true);
        var uiBefore = GC.GetAllocatedBytesForCurrentThread();
        var timer = Stopwatch.StartNew();
        for (var index = 1; index <= 1_000; index++)
        {
            panel.AttachToTray(Anchor, menuBarTimer: true);
            Assert.True(panel.IsVisible);
            Assert.True(frames.IsEnabled);
            RenderPanel();
            if (index % 100 == 0)
            {
                var openTicks = ticks;
                await SwitchThemes(main, panel, tray);
                using var timeout = new CancellationTokenSource(Timeout);
                while (ticks == openTicks)
                {
                    await Task.Delay(20, timeout.Token);
                }
            }
            panel.DismissFlyout();
            Assert.False(panel.IsVisible);
            Assert.False(frames.IsEnabled);
            RenderPanel();
            if (index % 100 == 0)
            {
                output.WriteLine($"cycles {index} retained {Retained()}");
            }
        }
        var elapsed = timer.Elapsed.TotalSeconds;
        var allocated = GC.GetTotalAllocatedBytes(precise: true) - before;
        var uiAllocated = GC.GetAllocatedBytesForCurrentThread() - uiBefore;
        var retainedAfter = Retained();
        output.WriteLine(FormattableString.Invariant(
            $"soak 1000 {elapsed:F3}s UI {uiAllocated} B process {allocated} B retained {retainedBefore} -> {retainedAfter} B (delta {retainedAfter - retainedBefore:+0;-0;0})"));

        var hiddenTicks = ticks;
        var hiddenPreviewChanges = previewChanges;
        var trayUpdates = tray.Updates;
        var hidden = await Measure(panel, TimeSpan.FromSeconds(2));
        Assert.False(panel.IsVisible);
        Assert.Equal(0, hidden.Ticks);
        Assert.Equal(hiddenTicks, ticks);
        Assert.Equal(hiddenPreviewChanges, previewChanges);
        Assert.True(tray.Updates > trayUpdates);
        output.WriteLine($"hidden {hidden.Ticks} ticks, 0 preview changes, {tray.Updates - trayUpdates} tray frames");
    });

    private static async Task SwitchThemes(MainViewModel main, SessionPanel panel, TrayProbe tray)
    {
        var previouslyRendered = tray.Updates;
        var firstPixels = tray.CopyPixels();
        var changed = false;
        foreach (var theme in Appearance.Themes)
        {
            main.Theme = theme;
            Assert.Equal(PanelTheme.Variant(theme), panel.RequestedThemeVariant);
            Assert.Equal(theme == "system" ? TrayAnimator.SystemTheme : theme, tray.LastTheme);
            if (!changed)
            {
                changed = !firstPixels.AsSpan().SequenceEqual(tray.CopyPixels());
            }
            RenderPanel();
        }
        using (var image = Assert.IsAssignableFrom<Bitmap>(panel.GetLastRenderedFrame()))
        {
            Assert.True(image.PixelSize.Width > 0);
        }
        Assert.True(tray.Updates > previouslyRendered);
        Assert.True(changed);
        await main.SettingsWritten.WaitAsync(Timeout);
    }

    private static async Task<Sample> Measure(SessionPanel panel, TimeSpan duration)
    {
        var frames = PanelTimer(panel);
        var ticks = 0;
        void OnTick(object? sender, EventArgs args) => ticks++;
        frames.Tick += OnTick;
        // Headless renders only on request. Do not copy pixels during the sampling interval.
        using var render = DispatcherTimer.Run(() =>
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            return true;
        }, TimeSpan.FromMilliseconds(16), DispatcherPriority.Background);
        try
        {
            var before = GC.GetTotalAllocatedBytes(precise: true);
            var uiBefore = GC.GetAllocatedBytesForCurrentThread();
            var timer = Stopwatch.StartNew();
            await Task.Delay(duration);
            return new(ticks, GC.GetAllocatedBytesForCurrentThread() - uiBefore,
                GC.GetTotalAllocatedBytes(precise: true) - before, timer.Elapsed.TotalSeconds);
        }
        finally
        {
            frames.Tick -= OnTick;
        }
    }

    private static void RenderPanel()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static DispatcherTimer PanelTimer(SessionPanel panel) => (DispatcherTimer)Frames.GetValue(panel)!;

    private static long Retained() => GC.GetTotalMemory(forceFullCollection: true);

    private static Task WithPanel(Func<MainViewModel, SessionPanel, TrayProbe, Task> test) =>
        PanelTestSession.RunAsync(async () =>
        {
            var directory = Directory.CreateTempSubdirectory("amphetamine-panel-performance-");
            try
            {
                using var main = new MainViewModel(new FakeProvider(), new AppSettings(Path.Combine(directory.FullName, "settings.json"))
                {
                    Theme = "system",
                    AnimationsEnabled = true,
                }) { ReadPower = () => true };
                using var tray = new TrayProbe(main);
                var panel = new SessionPanel(main, () => { }, () => { })
                {
                    ReuseFlyout = true,
                    TrayAnimation = tray.Animator,
                };
                try
                {
                    panel.UseNativePreview(tray.Preview);
                    panel.PrepareFlyout();
                    await main.StartWithDurationCommand.ExecuteAsync(0).WaitAsync(Timeout);
                    Assert.True(main.IsSessionActive);
                    await test(main, panel, tray);
                }
                finally
                {
                    panel.Close();
                    await main.CloseAsync().WaitAsync(Timeout);
                }
            }
            finally
            {
                directory.Delete(recursive: true);
            }
        });

    private readonly record struct Sample(int Ticks, long UiBytes, long ProcessBytes, double Seconds);

    private sealed class TrayProbe : IDisposable
    {
        private SKBitmap? _pixels;

        public TrayProbe(MainViewModel main) => Animator = new TrayAnimator(main, Show, native: true);

        public TrayAnimator Animator { get; }
        public int Updates { get; private set; }
        public string? LastTheme { get; private set; }
        public SKColor[] CopyPixels() => _pixels!.Pixels;

        public Bitmap Preview(string? theme)
        {
            if (theme is not null)
            {
                return TrayIconPainter.Preview(Animator.Current!.Value with { Theme = theme });
            }
            var pixels = _pixels!;
            return new Bitmap(PixelFormat.Rgba8888, AlphaFormat.Premul, pixels.GetPixels(),
                new PixelSize(pixels.Width, pixels.Height), new Vector(96, 96), pixels.RowBytes);
        }

        private void Show(TrayFrame frame)
        {
            var pixels = TrayIconPainter.Draw(frame, wide: true);
            _pixels?.Dispose();
            _pixels = pixels;
            LastTheme = frame.Theme;
            Updates++;
        }

        public void Dispose()
        {
            Animator.Dispose();
            _pixels?.Dispose();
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

public sealed class PanelPerformanceAttribute : FactAttribute
{
    public PanelPerformanceAttribute(string mode)
    {
        if (Environment.GetEnvironmentVariable("AMPHETAMINE_PANEL_PERF") != mode)
        {
            Skip = $"Set AMPHETAMINE_PANEL_PERF={mode} to run.";
        }
    }
}
