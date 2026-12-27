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

    [PanelPerformance("interactions")]
    public Task MeasuresRenderedInteractions() => WithPanel(async (main, panel, _) =>
    {
        panel.SetRenderScaling(2);
        panel.AttachToTray(Anchor, menuBarTimer: true);
        RenderPanel();
        main.Theme = "newyear";
        await Settle();
        Batch("editor", 20, _ => Click(panel.RestartTimer));
        Batch("first-gallery", 1, _ => panel.ShowAppearance(true));
        await Settle();
        Batch("page", 24, i => Click(i % 2 == 0 ? panel.ThemeNextPage : panel.ThemePreviousPage));
        await Settle();
        Batch("palette", 24, i => main.Theme = i % 2 == 0 ? "forest" : "newyear");
        await Settle();
        Assert.Equal("newyear", main.Theme);

        // Include the intentional dwell and dispatch. The first pointer entry
        // is separate from movement within a gallery already being previewed.
        var hover = new double[12];
        for (var i = 0; i <= hover.Length; i++)
        {
            var key = i % 2 == 0 ? "forest" : "sunset";
            var target = panel.ThemeChoices.Children.OfType<Button>().Single(tile => Equals(tile.Tag, key));
            var center = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), panel)!.Value;
            var start = Stopwatch.GetTimestamp();
            panel.MouseMove(center);
            while (panel.RequestedThemeVariant != PanelTheme.Variant(key))
            {
                Assert.True(Stopwatch.GetElapsedTime(start) < Timeout, key);
                await Task.Delay(10);
            }
            RenderPanel();
            var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (i == 0)
            {
                output.WriteLine(FormattableString.Invariant($"interaction first-hover {elapsed:F2} ms"));
            }
            else
            {
                hover[i - 1] = elapsed;
            }
            await Settle();
        }
        Report("adjacent-hover", hover);
        Assert.Equal("newyear", main.Theme);
        panel.ShowAppearance(false);
        await Settle();
        Batch("gallery", 24, i => panel.ShowAppearance(i % 2 == 0));
        await Settle();
        Batch("reopen", 30, _ =>
        {
            panel.DismissFlyout();
            panel.AttachToTray(Anchor, menuBarTimer: true);
        });
        panel.DismissFlyout();
        await main.SettingsWritten.WaitAsync(Timeout);

        static void Click(Button button) => button.RaiseEvent(new(Button.ClickEvent));

        static async Task Settle()
        {
            await Task.Delay(420);
            RenderPanel();
        }

        void Batch(string name, int count, Action<int> act)
        {
            var samples = new double[count];
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < count; i++)
            {
                var start = Stopwatch.GetTimestamp();
                act(i);
                RenderPanel();
                samples[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
            Report(name, samples, (GC.GetAllocatedBytesForCurrentThread() - before) / count);
        }

        void Report(string name, double[] samples, long? uiBytes = null)
        {
            Array.Sort(samples);
            var p95 = samples[(int)Math.Ceiling(samples.Length * .95) - 1];
            output.WriteLine(FormattableString.Invariant(
                $"interaction {name} n={samples.Length} p50={samples[(samples.Length - 1) / 2]:F2} p95={p95:F2} peak={samples[^1]:F2} ui-bytes={uiBytes}"));
        }
    });

    [PanelPerformance("first-frame")]
    public Task MeasuresFirstHeadlessFrame() => WithPanel((_, panel, _) =>
    {
        using var process = Process.GetCurrentProcess();
        var cpuBefore = process.TotalProcessorTime;
        var attach = 0d;
        var first = OpenAndCapture();
        var firstAttach = attach;
        var firstCpu = (process.TotalProcessorTime - cpuBefore).TotalMilliseconds;
        var reopens = new double[20];
        for (var index = 0; index < reopens.Length; index++)
        {
            reopens[index] = OpenAndCapture();
        }
        Array.Sort(reopens);
        var median = (reopens[9] + reopens[10]) / 2;
        output.WriteLine(FormattableString.Invariant(
            $"prepared first frame {first:F2} ms, 20 reopens median {median:F2} ms, p95 {reopens[18]:F2} ms"));
        output.WriteLine(FormattableString.Invariant(
            $"first open: attach {firstAttach:F2} ms, capture {first - firstAttach:F2} ms, process CPU including dismissal {firstCpu:F2} ms"));
        return Task.CompletedTask;

        double OpenAndCapture()
        {
            var start = Stopwatch.GetTimestamp();
            panel.AttachToTray(Anchor, menuBarTimer: true);
            attach = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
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
        var openDuration = ReadDuration("AMPHETAMINE_PANEL_PERF_MINUTES", TimeSpan.FromDays(1));
        var hiddenDuration = ReadDuration("AMPHETAMINE_PANEL_PERF_HIDDEN_MINUTES", TimeSpan.FromSeconds(2));
        main.Theme = "newyear";
        panel.AttachToTray(Anchor, menuBarTimer: true);
        await main.SettingsWritten.WaitAsync(Timeout);
        await Task.Delay(TimeSpan.FromSeconds(2));

        var path = Path.Combine(Path.GetTempPath(), $"amphetamine-panel-duration-{Guid.NewGuid():N}.csv");
        using var process = Process.GetCurrentProcess();
        using var report = new StreamWriter(path) { AutoFlush = true };
        report.WriteLine("elapsed_seconds,interval_panel_ticks,interval_tray_frames,interval_ui_allocated_bytes,interval_process_allocated_bytes,managed_live_bytes,working_set_bytes,interval_cpu_ms,interval_seconds,panel_visible");
        report.WriteLine($"0,0,0,0,0,{Retained()},{process.WorkingSet64},0,0,1");
        var elapsed = Stopwatch.StartNew();
        await RecordPhase(openDuration, visible: true);
        panel.DismissFlyout();
        await RecordPhase(hiddenDuration, visible: false);
        output.WriteLine($"Duration report in the temporary directory: {Path.GetFileName(path)}");

        static TimeSpan ReadDuration(string variable, TimeSpan fallback)
        {
            if (Environment.GetEnvironmentVariable(variable) is not { } value)
            {
                return fallback;
            }
            Assert.True(double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var minutes)
                && minutes is >= .05 and <= 10080, $"Set {variable} between 0.05 and 10080.");
            return TimeSpan.FromMinutes(minutes);
        }

        async Task RecordPhase(TimeSpan duration, bool visible)
        {
            var remaining = duration;
            while (remaining > TimeSpan.Zero)
            {
                // Include a short tail in the current sample so it contains at least one tray update.
                var interval = remaining < TimeSpan.FromSeconds(62) ? remaining : TimeSpan.FromMinutes(1);
                var previous = tray.Updates;
                process.Refresh();
                var before = process.TotalProcessorTime;
                var sample = await Measure(panel, interval);
                process.Refresh();
                var cpu = process.TotalProcessorTime - before;
                var workingSet = process.WorkingSet64;
                Assert.Equal(visible, panel.IsVisible);
                Assert.Equal(visible, sample.Ticks > 0);
                Assert.True(tray.Updates > previous);
                report.WriteLine(FormattableString.Invariant(
                    $"{elapsed.Elapsed.TotalSeconds:F3},{sample.Ticks},{tray.Updates - previous},{sample.UiBytes},{sample.ProcessBytes},{Retained()},{workingSet},{cpu.TotalMilliseconds:F3},{sample.Seconds:F3},{(visible ? 1 : 0)}"));
                remaining -= interval;
            }
        }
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
        // A hidden window must not acquire an artificial 60 Hz render loop from the probe.
        using var render = panel.IsVisible ? DispatcherTimer.Run(() =>
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            return true;
        }, TimeSpan.FromMilliseconds(16), DispatcherPriority.Background) : null;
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
