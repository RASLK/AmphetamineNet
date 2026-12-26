using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit.Abstractions;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class AppearanceLayoutTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task GalleryKeepsPressedTileUntilRelease(bool useMouse) => WithFlyout(1, (main, panel) =>
    {
        Click(panel, Find<Button>(panel, "AppearanceButton"));
        var choices = Find<Grid>(panel, "ThemeChoices");
        var tile = (Button)choices.Children[0];
        var indicator = Find<TextBlock>(panel, "ThemePageIndicator");
        var pages = Appearance.Themes.Skip(1).Chunk(6).ToArray();
        for (var index = 0; index + 1 < pages.Length; index++)
        {
            var original = pages[index][0];
            var point = tile.TranslatePoint(new Point(4, tile.Bounds.Height / 2), panel)!.Value;
            if (useMouse)
            {
                panel.MouseMove(point);
                panel.MouseDown(point, MouseButton.Left);
            }
            else
            {
                Assert.True(tile.Focus());
                panel.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
            }
            Assert.True(tile.IsPressed);
            Key(panel, PhysicalKey.PageDown);
            Assert.Equal($"{index + 1} / {pages.Length}", indicator.Text);
            Assert.Equal(original, tile.Tag);
            if (useMouse)
            {
                panel.MouseUp(point, MouseButton.Left);
            }
            else
            {
                panel.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
            }
            Assert.Equal(original, main.Theme);
            Key(panel, PhysicalKey.PageDown);
            Assert.Same(tile, choices.Children[0]);
            Assert.Equal(pages[index + 1][0], tile.Tag);
            Assert.Equal(original, main.Theme);
        }
        Key(panel, PhysicalKey.PageUp);
        Assert.Same(tile, choices.Children[0]);
        Assert.Equal(pages[^2][0], tile.Tag);
        Assert.Equal(pages[^2][0], main.Theme);
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData("ru")]
    [InlineData("ar")]
    [InlineData("he")]
    public Task GalleryArrowsFollowTheVisualOrder(string language) => WithFlyout(1, (main, panel) =>
    {
        Localization.SetLanguage(language);
        Click(panel, Find<Button>(panel, "AppearanceButton"));
        var previous = Find<Button>(panel, "ThemePreviousPage");
        var next = Find<Button>(panel, "ThemeNextPage");
        var indicator = Find<TextBlock>(panel, "ThemePageIndicator");
        var nextIsLeft = next.TranslatePoint(default, panel)!.Value.X < previous.TranslatePoint(default, panel)!.Value.X;
        var forward = nextIsLeft ? PhysicalKey.ArrowLeft : PhysicalKey.ArrowRight;
        var backward = nextIsLeft ? PhysicalKey.ArrowRight : PhysicalKey.ArrowLeft;
        var selected = main.Theme;
        Assert.True(next.Focus());
        Key(panel, forward);
        Assert.Equal("2 / 3", indicator.Text);
        Assert.True(next.IsFocused);
        Assert.True(previous.IsEnabled);
        Assert.True(next.IsEnabled);
        Key(panel, forward);
        Assert.Equal("3 / 3", indicator.Text);
        Assert.False(next.IsEnabled);
        Assert.True(previous.IsFocused);
        Key(panel, forward);
        Assert.Equal("3 / 3", indicator.Text);
        Key(panel, backward);
        Assert.Equal("2 / 3", indicator.Text);
        Assert.True(previous.IsFocused);
        Assert.True(next.IsEnabled);
        Key(panel, backward);
        Assert.Equal("1 / 3", indicator.Text);
        Assert.False(previous.IsEnabled);
        Assert.True(next.IsFocused);
        Assert.Equal(selected, main.Theme);
        return Task.CompletedTask;
    });

    [Fact]
    public Task KeyboardEntryAndPageKeysAnimateTheFocusedSlot() => WithFlyout(1, async (main, panel) =>
    {
        main.AnimationsEnabled = true;
        panel.MouseMove(new Point(5, 5));
        Assert.True(Find<Button>(panel, "AppearanceButton").Focus(NavigationMethod.Tab));
        Key(panel, PhysicalKey.Enter);
        var choices = Find<Grid>(panel, "ThemeChoices");
        var tile = choices.Children.OfType<Button>().Single(button => Equals(button.Tag, main.Theme));
        var swatch = tile.GetVisualDescendants().OfType<ThemeSwatch>().Single();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        for (var page = 1; page <= 3; page++)
        {
            if (page > 1)
            {
                Key(panel, PhysicalKey.PageDown);
            }
            Assert.Equal($"{page} / 3", Find<TextBlock>(panel, "ThemePageIndicator").Text);
            Assert.True(tile.IsFocused);
            var start = swatch.PhaseSeconds;
            while (swatch.PhaseSeconds == start)
            {
                await Task.Delay(16, limit.Token);
            }
            Assert.Equal("newyear", main.Theme);
        }
    });

    [Fact]
    public Task GalleryAnimatesOnlyHoveredOrKeyboardFocusedArtwork() => WithFlyout(1, async (main, panel) =>
    {
        main.Theme = "dark";
        main.AnimationsEnabled = true;
        Click(panel, Find<Button>(panel, "AppearanceButton"));
        var choices = Find<Grid>(panel, "ThemeChoices");
        var winterTile = choices.Children.OfType<Button>().Single(button => Equals(button.Tag, "newyear"));
        var lightTile = choices.Children.OfType<Button>().Single(button => Equals(button.Tag, "light"));
        var winter = winterTile.GetVisualDescendants().OfType<WinterScene>().Single();
        var winterPreview = winterTile.GetVisualDescendants().OfType<ThemeSwatch>().Single();
        var lightPreview = lightTile.GetVisualDescendants().OfType<ThemeSwatch>().Single();
        var glyph = winterTile.GetVisualDescendants().OfType<Image>().Single().Source;
        var lightGlyph = lightTile.GetVisualDescendants().OfType<Image>().Single().Source;
        var done = Find<Button>(panel, "AppearanceDone");
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(8));

        await WaitUntil(() => Find<Control>(panel, "PanelBody").RenderTransform is null);
        panel.MouseMove(Center(panel, done));
        // Input dispatch can include rendering on a loaded host. Record the phases at
        // the actual focus/hover boundary, then verify progression on subsequent ticks.
        double? winterAtFocus = null, lightAtEntry = null, winterAtExit = null;
        winterTile.GotFocus += (_, _) => winterAtFocus = winter.TimeSeconds;
        lightTile.PointerEntered += (_, _) => lightAtEntry = lightPreview.PhaseSeconds;
        lightTile.PointerExited += (_, _) => winterAtExit = winter.TimeSeconds;
        Assert.True(winterTile.Focus(NavigationMethod.Tab));
        Assert.Equal(0d, winterAtFocus);
        await WaitUntil(() => winter.TimeSeconds > 0);
        Assert.Equal(0, lightPreview.PhaseSeconds);
        Assert.Equal("dark", main.Theme);

        panel.MouseMove(Center(panel, lightTile));
        Assert.True(lightTile.IsPointerOver);
        var pausedWinter = winter.TimeSeconds;
        Assert.Equal(0d, lightAtEntry);
        await WaitUntil(() => lightPreview.PhaseSeconds > 0);
        Assert.Equal(pausedWinter, winter.TimeSeconds);
        Assert.True(winterTile.IsFocused);

        panel.MouseMove(Center(panel, done));
        var pausedLight = lightPreview.PhaseSeconds;
        Assert.Equal(pausedWinter, winterAtExit);
        await WaitUntil(() => winter.TimeSeconds > pausedWinter);
        Assert.Equal(pausedLight, lightPreview.PhaseSeconds);
        Assert.Same(glyph, winterTile.GetVisualDescendants().OfType<Image>().Single().Source);
        Assert.Same(lightGlyph, lightTile.GetVisualDescendants().OfType<Image>().Single().Source);

        main.SetReducedMotion(true);
        var still = winter.TimeSeconds;
        await Task.Delay(150, limit.Token);
        Assert.Equal(still, winter.TimeSeconds);
        winterPreview.AdvanceMotion(100);
        Assert.Equal(still, winter.TimeSeconds);
        winterPreview.PauseMotion();
        main.SetReducedMotion(false);
        await WaitUntil(() => winter.TimeSeconds > still);

        Key(panel, PhysicalKey.Escape);
        Assert.False(Find<Control>(panel, "AppearancePage").IsVisible);
        still = winter.TimeSeconds;
        await Task.Delay(150, limit.Token);
        Assert.Equal(still, winter.TimeSeconds);

        async Task WaitUntil(Func<bool> ready)
        {
            while (!ready())
            {
                await Task.Delay(16, limit.Token);
            }
        }
    });

    [Theory]
    [InlineData(1, null)]
    [InlineData(2, null)]
    [InlineData(1, 0)]
    [InlineData(2, 0)]
    [InlineData(1, 30)]
    [InlineData(2, 30)]
    public Task FlyoutFitsTheWholeAppearancePage(double scale, int? minutes) => WithFlyout(scale, async (main, panel) =>
    {
        if (minutes is not null)
        {
            await main.StartWithDurationCommand.ExecuteAsync(minutes).WaitAsync(TimeSpan.FromSeconds(8));
        }
        Assert.Equal(minutes is not null, main.IsSessionActive);
        Assert.Equal(scale, panel.RenderScaling);
        var deadline = main.Session.EndsAt;
        Click(panel, Find<Button>(panel, "AppearanceButton"));

        var surface = Find<ScrollViewer>(panel, "Surface");
        var page = Find<StackPanel>(panel, "AppearancePage");
        var header = Find<Grid>(panel, "Header");
        Assert.True(page.IsVisible);
        var choices = Find<Grid>(panel, "ThemeChoices");
        var system = Find<Button>(panel, "SystemTheme");
        var previous = Find<Button>(panel, "ThemePreviousPage");
        var next = Find<Button>(panel, "ThemeNextPage");
        var pageIndicator = Find<TextBlock>(panel, "ThemePageIndicator");
        var done = Find<Button>(panel, "AppearanceDone");
        Control[] fixedControls = [system, previous, next, pageIndicator, choices,
            Find<Grid>(panel, "MotionRow"), Find<Grid>(panel, "TrayTimerRow"), done];
        var expectedPages = Appearance.Themes.Skip(1).Chunk(6).ToArray();
        var overflow = 0d;
        var maxExtent = 0d;
        var clipped = new List<string>();

        foreach (var language in Localization.Languages)
        {
            Localization.SetLanguage(language.Code);
            var firstPageGeometry = new Dictionary<string, (Size Window, PixelPoint Position, Point[] Controls)>();
            for (var index = 0; index < expectedPages.Length; index++)
            {
                Assert.Equal(expectedPages[index], choices.Children.OfType<Button>().Select(button => button.Tag));
                Assert.Equal($"{index + 1} / {expectedPages.Length}", pageIndicator.Text);
                var controls = fixedControls.Concat(choices.Children).ToArray();

                foreach (var theme in Appearance.Themes)
                {
                    main.Theme = theme;
                    Dispatcher.UIThread.RunJobs();
                    var scenario = $"{language.Code}/{theme}, {pageIndicator.Text}";
                    maxExtent = Math.Max(maxExtent, surface.Extent.Height);
                    var extra = surface.Extent.Height - surface.Viewport.Height;
                    overflow = Math.Max(overflow, extra);
                    if (extra > 0.5 || surface.Offset.Y != 0)
                    {
                        clipped.Add($"{scenario}: extent {surface.Extent.Height:0.##}, viewport {surface.Viewport.Height:0.##}");
                    }

                    var positions = fixedControls.Select(control => control.TranslatePoint(default, surface)!.Value).ToArray();
                    if (index == 0)
                    {
                        firstPageGeometry[theme] = (panel.Bounds.Size, panel.Position, positions);
                    }
                    else
                    {
                        var before = firstPageGeometry[theme];
                        Assert.Equal(before.Window, panel.Bounds.Size);
                        Assert.Equal(before.Position, panel.Position);
                        Assert.Equal(before.Controls, positions);
                    }

                    foreach (var control in controls)
                    {
                        var top = control.TranslatePoint(default, surface)!.Value.Y;
                        if (!control.IsEffectivelyVisible || top < -0.5 || top + control.Bounds.Height > surface.Viewport.Height + 0.5)
                        {
                            clipped.Add($"{scenario} {control.Name ?? control.Tag}: [{top:0.##}, {top + control.Bounds.Height:0.##}] of {surface.Viewport.Height:0.##}");
                        }
                    }
                    foreach (var text in header.GetVisualDescendants().Concat(page.GetVisualDescendants()).OfType<TextBlock>()
                                 .Where(text => text.IsEffectivelyVisible && !string.IsNullOrEmpty(text.Text)))
                    {
                        if (text.TextLayout.Width > text.Bounds.Width + 1 || text.TextLayout.Height > text.Bounds.Height + 1)
                        {
                            clipped.Add($"{scenario} {text.Name ?? text.Text} does not fit.");
                        }
                    }
                }
                if (index + 1 < expectedPages.Length)
                {
                    Click(panel, next);
                    Assert.Equal(Appearance.Themes[^1], main.Theme);
                }
            }
            while (previous.IsEnabled)
            {
                Click(panel, previous);
            }
        }

        output.WriteLine($"{scale:0.#}×, {minutes?.ToString() ?? "idle"}: maximum extent {maxExtent:0.##} DIP, maximum overflow {overflow:0.##} DIP.");
        Assert.True(clipped.Count == 0, string.Join(Environment.NewLine, clipped.Take(12)));
        Click(panel, system);
        Assert.Equal("system", main.Theme);
        for (var index = 0; index < expectedPages.Length; index++)
        {
            foreach (var button in choices.Children.OfType<Button>())
            {
                Click(panel, button);
                Assert.Equal(button.Tag, main.Theme);
            }
            if (index + 1 < expectedPages.Length)
            {
                Click(panel, next);
            }
        }
        var timer = main.ShowTrayTimer;
        Click(panel, Find<TextBlock>(panel, "TrayTimerText"));
        Assert.Equal(!timer, main.ShowTrayTimer);
        Click(panel, Find<TextBlock>(panel, "MotionText"));
        Assert.True(main.AnimationsEnabled);
        main.AnimationsEnabled = false;
        Click(panel, done);
        Assert.False(page.IsVisible);

        Key(panel, PhysicalKey.Enter);
        Assert.True(page.IsVisible);
        Assert.Equal($"{expectedPages.Length} / {expectedPages.Length}", pageIndicator.Text);
        Assert.True(choices.Children.OfType<Button>().Single(button => Equals(button.Tag, main.Theme)).IsFocused);
        Key(panel, PhysicalKey.PageUp);
        Assert.Equal($"{expectedPages.Length - 1} / {expectedPages.Length}", pageIndicator.Text);
        Assert.Equal(Appearance.Themes[^1], main.Theme);
        Assert.True(choices.IsKeyboardFocusWithin);
        Key(panel, PhysicalKey.PageDown);
        Assert.Equal($"{expectedPages.Length} / {expectedPages.Length}", pageIndicator.Text);
        Assert.Equal(Appearance.Themes[^1], main.Theme);
        Assert.Null(choices.RenderTransform);
        Key(panel, PhysicalKey.Escape);
        Assert.False(page.IsVisible);
        Assert.True(panel.IsVisible);
        Assert.Equal(minutes is not null, main.IsSessionActive);
        Assert.Equal(deadline, main.Session.EndsAt);
    });

    private static Task WithFlyout(double scale, Func<MainViewModel, SessionPanel, Task> test) => PanelTestSession.RunAsync(async () =>
    {
        var path = Path.Combine(Path.GetTempPath(), $"amphetamine-appearance-{Guid.NewGuid():N}.json");
        using var main = new MainViewModel(new FakeProvider(), new AppSettings(path)
        {
            Language = "ru", Theme = "newyear", AnimationsEnabled = false,
            AllowClosedLid = true, PreventDisplaySleep = true, OnlyOnMains = true,
        }) { ReadPower = () => true };
        var panel = new SessionPanel(main, () => { }, () => { });
        panel.AttachToTray(new PixelRect(450, 0, 22, 24), menuBarTimer: true);
        var inset = Find<Border>(panel, "Shell").Margin;
        panel.MaxHeight = 600 + inset.Top + inset.Bottom;
        panel.SetRenderScaling(scale);
        try
        {
            await test(main, panel);
        }
        finally
        {
            panel.Close();
            await main.CloseAsync().WaitAsync(TimeSpan.FromSeconds(8));
            File.Delete(path);
        }
    });

    private static T Find<T>(Control parent, string name) where T : Control => parent.FindControl<T>(name)!;

    private static Point Center(Window panel, Control control) =>
        control.TranslatePoint(control.Bounds.Center - control.Bounds.Position, panel)!.Value;

    private static void Click(Window panel, Control control)
    {
        Dispatcher.UIThread.RunJobs();
        var centre = Center(panel, control);
        panel.MouseMove(centre);
        panel.MouseDown(centre, MouseButton.Left);
        panel.MouseUp(centre, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Key(Window panel, PhysicalKey key)
    {
        panel.KeyPressQwerty(key, RawInputModifiers.None);
        panel.KeyReleaseQwerty(key, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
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
