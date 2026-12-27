using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class AppearancePersonalizationTests
{
    private static readonly PixelRect TrayAnchor = new(450, 0, 22, 24);

    [Fact]
    public Task GalleryPreviewWaitsForDwellAndRestoresWithoutChangingTheTrayOrSettings() =>
        WithFlyout(async (main, panel) =>
        {
            var changes = 0;
            main.AppearanceChanged += () => changes++;
            var tile = Tile(panel, "newyear");
            var done = Find<Button>(panel, "AppearanceDone");
            var winter = Find<WinterScene>(panel, "Winter");
            var sky = Find<Canvas>(panel, "Sky");
            var savedPalette = panel.RequestedThemeVariant;
            var savedTrayTheme = TrayAnimator.Snapshot(main).Theme;
            var savedSettings = main.SettingsWritten;

            MoveTo(panel, tile);
            Assert.Equal(savedPalette, panel.RequestedThemeVariant);
            MoveTo(panel, done);
            await Task.Delay(350);
            Assert.Equal(savedPalette, panel.RequestedThemeVariant);

            MoveTo(panel, tile);
            await WaitUntil(() => panel.RequestedThemeVariant == PanelTheme.NewYear);
            Assert.True(winter.IsVisible);
            Assert.False(sky.IsVisible);
            Assert.Equal("dark", main.Theme);
            Assert.Equal(savedTrayTheme, TrayAnimator.Snapshot(main).Theme);
            Assert.Equal(0, changes);

            MoveTo(panel, done);
            Assert.Equal(savedPalette, panel.RequestedThemeVariant);
            Assert.False(winter.IsVisible);
            Assert.True(sky.IsVisible);

            Assert.True(tile.Focus(NavigationMethod.Tab));
            await WaitUntil(() => panel.RequestedThemeVariant == PanelTheme.NewYear);
            Key(panel, PhysicalKey.PageDown);
            Assert.Same(tile, Tile(panel, "cosmos"));
            Assert.True(tile.IsFocused);
            Assert.Equal(savedPalette, panel.RequestedThemeVariant);
            await WaitUntil(() => panel.RequestedThemeVariant == PanelTheme.Cosmos);
            Key(panel, PhysicalKey.PageUp);
            Assert.Same(tile, Tile(panel, "newyear"));
            Assert.True(tile.IsFocused);
            Assert.Equal(savedPalette, panel.RequestedThemeVariant);
            await WaitUntil(() => panel.RequestedThemeVariant == PanelTheme.NewYear);
            Key(panel, PhysicalKey.Escape);
            Assert.False(Find<StackPanel>(panel, "AppearancePage").IsVisible);
            Assert.Equal(savedPalette, panel.RequestedThemeVariant);
            Assert.Equal("dark", main.Theme);
            Assert.Equal(savedTrayTheme, TrayAnimator.Snapshot(main).Theme);
            Assert.Same(savedSettings, main.SettingsWritten);
            Assert.Equal(0, changes);
        });

    [Fact]
    public Task CrossingCardsKeepsOnePreviewUntilTheNextSceneAndRestoresOnExit() => WithFlyout(async (main, panel) =>
    {
        main.AnimationsEnabled = true;
        // Headless MouseMove pumps multiple render passes before returning.
        // Control the fade clock independently of the cost of a 2x frame.
        var clock = new TransitionClock();
        panel.TransitionClock = clock;
        panel.SetRenderScaling(2);
        Dispatcher.UIThread.RunJobs();
        var saved = panel.RequestedThemeVariant;
        var winter = Tile(panel, "newyear");
        var forest = Tile(panel, "forest");
        var start = MoveTo(panel, winter);
        await WaitUntil(() => panel.RequestedThemeVariant == PanelTheme.NewYear);
        await clock.FinishFade(panel);
        var edge = winter.TranslatePoint(new Point(-3, winter.Bounds.Height / 2), panel)!.Value;
        Assert.True(edge.X < start.X);
        // Observe the actual input events, before a slow render can consume the dwell.
        var paletteAtMove = new List<Avalonia.Styling.ThemeVariant?>();
        void RecordMove(object? sender, PointerEventArgs args) => paletteAtMove.Add(panel.RequestedThemeVariant);
        panel.AddHandler(InputElement.PointerMovedEvent, RecordMove, handledEventsToo: true);
        MoveTo(panel, forest);
        panel.RemoveHandler(InputElement.PointerMovedEvent, RecordMove);
        Assert.Equal(PanelTheme.NewYear, Assert.Single(paletteAtMove));
        await WaitUntil(() => panel.RequestedThemeVariant == PanelTheme.Forest);
        Assert.Equal("dark", main.Theme);
        await clock.FinishFade(panel);
        MoveTo(panel, Find<Button>(panel, "AppearanceDone"));
        Assert.Equal(saved, panel.RequestedThemeVariant);
        Assert.True(panel.OutgoingTheme.IsVisible);
        await clock.HalfFade(panel);
        main.SetReducedMotion(true);
        Assert.Null(panel.OutgoingTheme.Source);
        MoveTo(panel, winter);
        await WaitUntil(() => panel.RequestedThemeVariant == PanelTheme.NewYear);
        Assert.False(panel.OutgoingTheme.IsVisible);
        // Test the gutter separately. Two Headless calls can be further apart
        // than the real 300 ms grace period, especially at double scale.
        paletteAtMove.Clear();
        panel.AddHandler(InputElement.PointerMovedEvent, RecordMove, handledEventsToo: true);
        panel.MouseMove(edge);
        panel.RemoveHandler(InputElement.PointerMovedEvent, RecordMove);
        Assert.Equal(PanelTheme.NewYear, Assert.Single(paletteAtMove));
        await WaitUntil(() => panel.RequestedThemeVariant == saved);
        Assert.Equal("dark", main.Theme);
    });

    [Fact]
    public Task LeavingDuringPreviewReversesFromTheCompositedFrame() => WithFlyout(async (main, panel) =>
    {
        main.AnimationsEnabled = true;
        var saved = panel.RequestedThemeVariant;
        var clock = new TransitionClock();
        panel.TransitionClock = clock;
        MoveTo(panel, Tile(panel, "newyear"));
        var overlay = panel.OutgoingTheme;
        await clock.HalfFade(panel);
        var original = overlay.Source;
        Assert.NotNull(original);
        MoveTo(panel, Find<Button>(panel, "AppearanceDone"));
        Assert.Equal(saved, panel.RequestedThemeVariant);
        Assert.NotNull(overlay.Source);
        Assert.NotSame(original, overlay.Source);
        await clock.FinishFade(panel);
        Assert.Null(overlay.Source);
        Assert.DoesNotContain("changingPalette", panel.Classes);
        Assert.Equal("dark", main.Theme);
    });

    [Fact]
    public Task HoverKeepsThePaletteAndAnimationWhenTabMovesFocusToAnotherTile() => WithFlyout(async (main, panel) =>
    {
        main.AnimationsEnabled = true;
        var winter = Tile(panel, "newyear");
        var sunset = Tile(panel, "sunset");
        var winterSwatch = winter.GetVisualDescendants().OfType<ThemeSwatch>().Single();
        var sunsetSwatch = sunset.GetVisualDescendants().OfType<ThemeSwatch>().Single();
        var savedPalette = panel.RequestedThemeVariant;
        Assert.True(Star(Tile(panel, "dark")).Focus(NavigationMethod.Tab));

        MoveTo(panel, winter);
        await WaitUntil(() => panel.RequestedThemeVariant == PanelTheme.NewYear && winterSwatch.PhaseSeconds > 0);
        Key(panel, PhysicalKey.Tab);
        Assert.True(sunset.IsFocused);
        Assert.True(winter.IsPointerOver);
        Assert.Equal(PanelTheme.NewYear, panel.RequestedThemeVariant);
        var hoveredPhase = winterSwatch.PhaseSeconds;
        await Task.Delay(350);
        Assert.Equal(PanelTheme.NewYear, panel.RequestedThemeVariant);
        Assert.True(winterSwatch.PhaseSeconds > hoveredPhase);
        Assert.Equal(0, sunsetSwatch.PhaseSeconds);

        MoveTo(panel, Find<Button>(panel, "AppearanceDone"));
        Assert.Equal(savedPalette, panel.RequestedThemeVariant);
        var pausedPhase = winterSwatch.PhaseSeconds;
        await WaitUntil(() => panel.RequestedThemeVariant == PanelTheme.Sunset && sunsetSwatch.PhaseSeconds > 0);
        Assert.Equal(pausedPhase, winterSwatch.PhaseSeconds);
        Assert.Equal("dark", main.Theme);
        Assert.Contains("selected", Tile(panel, "dark").Classes);

        Key(panel, PhysicalKey.Enter);
        Assert.Equal("sunset", main.Theme);
        Assert.Equal(PanelTheme.Sunset, panel.RequestedThemeVariant);
        var committedPhase = sunsetSwatch.PhaseSeconds;
        await WaitUntil(() => sunsetSwatch.PhaseSeconds > committedPhase);
        Click(panel, Find<Button>(panel, "ThemeSettingsTab"));
        var stoppedPhase = sunsetSwatch.PhaseSeconds;
        await Task.Delay(120);
        Assert.Equal(stoppedPhase, sunsetSwatch.PhaseSeconds);
    });

    [Fact]
    public Task GalleryPreviewStopsWhenChangingTabsOrHidingTheFlyout() => WithFlyout(async (main, panel) =>
    {
        main.AnimationsEnabled = true;
        await WaitUntil(() => panel.AppearancePage.IsEffectivelyVisible && panel.PanelBody.RenderTransform is null);
        var savedPalette = panel.RequestedThemeVariant;
        MoveTo(panel, Tile(panel, "newyear"));
        await WaitUntil(() => panel.RequestedThemeVariant == PanelTheme.NewYear);
        Assert.True(panel.OutgoingTheme.IsVisible);
        Click(panel, Find<Button>(panel, "ThemeSettingsTab"));
        Assert.Equal(savedPalette, panel.RequestedThemeVariant);
        Assert.Null(panel.OutgoingTheme.Source);
        Assert.True(panel.PersonalizationOptions.IsVisible);

        Click(panel, Find<Button>(panel, "ThemeGalleryTab"));
        MoveTo(panel, Tile(panel, "newyear"));
        Assert.Equal(savedPalette, panel.RequestedThemeVariant);
        panel.DismissFlyout();
        Assert.False(panel.IsVisible);
        await Task.Delay(350);
        Assert.Equal(savedPalette, panel.RequestedThemeVariant);

        panel.AttachToTray(TrayAnchor, menuBarTimer: true);
        panel.ShowAppearance(true);
        Dispatcher.UIThread.RunJobs();
        await Task.Delay(350);
        Assert.Equal(savedPalette, panel.RequestedThemeVariant);
        MoveTo(panel, Tile(panel, "newyear"));
        await WaitUntil(() => panel.RequestedThemeVariant == PanelTheme.NewYear);
        Assert.Equal("dark", main.Theme);
    }, reuseFlyout: true);

    [Fact]
    public Task FavoriteStarAndItsKeyboardShortcutNeverApplyTheTheme() => WithFlyout((main, panel) =>
    {
        var winter = Tile(panel, "newyear");
        Click(panel, Star(winter));
        Assert.Equal(["newyear"], main.FavoriteThemes);
        Assert.Equal("dark", main.Theme);
        Assert.True(Tile(panel, "light").Focus(NavigationMethod.Tab));
        Key(panel, PhysicalKey.F);
        Assert.Equal(["newyear", "light"], main.FavoriteThemes);
        Assert.Equal("dark", main.Theme);

        Click(panel, Find<Button>(panel, "FavoriteThemesTab"));
        var choices = Find<Grid>(panel, "ThemeChoices");
        Assert.Equal(main.FavoriteThemes, choices.Children.Select(tile => Assert.IsType<string>(tile.Tag)));
        Assert.Equal(0, choices.RowDefinitions[1].Height.Value);
        var star = Star(Tile(panel, "newyear"));
        Assert.True(star.Focus(NavigationMethod.Tab));
        Key(panel, PhysicalKey.Space);
        Assert.Equal(["light"], main.FavoriteThemes);
        Assert.Equal("dark", main.Theme);

        Click(panel, Tile(panel, "light"));
        Assert.Equal("light", main.Theme);
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task FavoritePagingKeepsFocusOnTheLastAvailableTileOrStar(bool star) => WithFlyout(async (main, panel) =>
    {
        var favorites = Appearance.Themes.Where(key => key != "system").Take(7).ToArray();
        foreach (var key in favorites)
        {
            main.ToggleFavoriteTheme(key);
        }
        Click(panel, Find<Button>(panel, "FavoriteThemesTab"));
        var prior = Tile(panel, favorites[5]);
        var savedPalette = panel.RequestedThemeVariant;
        Assert.True((star ? Star(prior) : prior).Focus(NavigationMethod.Tab));
        if (!star)
        {
            await WaitUntil(() => panel.RequestedThemeVariant == PanelTheme.Variant(favorites[5]));
        }
        Key(panel, PhysicalKey.PageDown);
        var last = Tile(panel, favorites[6]);
        Assert.True((star ? Star(last) : last).IsFocused);
        Assert.Equal(savedPalette, panel.RequestedThemeVariant);
        if (star)
        {
            await Task.Delay(350);
            Assert.Equal(savedPalette, panel.RequestedThemeVariant);
        }
        else
        {
            await WaitUntil(() => panel.RequestedThemeVariant == PanelTheme.Variant(favorites[6]));
        }
        Assert.Equal(favorites, main.FavoriteThemes);
        Assert.Equal("dark", main.Theme);
    });

    [Fact]
    public Task AppearanceControlsFitDuringAnActiveSessionAndRespectReducedMotion() => WithFlyout(async (main, panel) =>
    {
        await main.SetCustomDurationAndStartAsync(30);
        var deadline = main.Session.EndsAt;
        Assert.True(main.IsSessionActive);
        Assert.NotNull(deadline);
        panel.ShowAppearance(true);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(6, Find<Grid>(panel, "ThemeChoices").Children.Count);
        AssertFits();

        Click(panel, Find<Button>(panel, "ThemeSettingsTab"));
        AssertFits();
        main.AnimationsEnabled = true;
        main.SetReducedMotion(true);
        var landscape = Find<Viewbox>(panel, "HeaderArt");
        var rim = Find<PanelSurround>(panel, "Rim");
        var air = Find<PanelAir>(panel, "Air");
        var standard = (landscape.Opacity, rim.Height, air.IsVisible, air.Opacity);
        Click(panel, Find<Button>(panel, "CalmThemeIntensity"));
        var calm = (landscape.Opacity, rim.Height, air.IsVisible, air.Opacity);
        Assert.Equal(0, main.ThemeIntensity);
        Assert.False(air.IsVisible);
        Click(panel, Find<Button>(panel, "VividThemeIntensity"));
        var vivid = (landscape.Opacity, rim.Height, air.IsVisible, air.Opacity);
        Assert.Equal(2, main.ThemeIntensity);
        var standardPeer = ControlAutomationPeer.CreatePeerForElement(Find<Button>(panel, "StandardThemeIntensity"));
        var vividPeer = ControlAutomationPeer.CreatePeerForElement(Find<Button>(panel, "VividThemeIntensity"));
        var standardChoice = Assert.IsAssignableFrom<ISelectionItemProvider>(standardPeer);
        var vividChoice = Assert.IsAssignableFrom<ISelectionItemProvider>(vividPeer);
        Assert.False(standardChoice.IsSelected);
        Assert.True(vividChoice.IsSelected);
        standardChoice.Select();
        Assert.True(standardChoice.IsSelected);
        Assert.False(vividChoice.IsSelected);
        Assert.Equal(1, main.ThemeIntensity);
        Assert.NotEqual(standard, calm);
        Assert.NotEqual(standard, vivid);
        Assert.NotEqual(calm, vivid);
        Assert.False(main.MotionEnabled);

        var schedule = Find<ToggleSwitch>(panel, "AutomaticThemeSwitch");
        Assert.True(schedule.Focus(NavigationMethod.Tab));
        Key(panel, PhysicalKey.Space);
        Assert.True(main.AutomaticTheme);
        Assert.Contains(main.Theme, Appearance.Schedule.Select(phase => phase.Key));
        Click(panel, Find<Button>(panel, "ThemeGalleryTab"));
        Click(panel, Find<Button>(panel, "SystemTheme"));
        Assert.False(main.AutomaticTheme);
        Assert.Equal("system", main.Theme);
        Assert.Equal(deadline, main.Session.EndsAt);

        void AssertFits()
        {
            var surface = Find<ScrollViewer>(panel, "Surface");
            Assert.InRange(surface.Extent.Height - surface.Viewport.Height, double.MinValue, .5);
            Assert.Equal(0, surface.Offset.Y);
        }
    });

    private static Task WithFlyout(Func<MainViewModel, SessionPanel, Task> test, bool reuseFlyout = false) => PanelTestSession.RunAsync(async () =>
    {
        var path = Path.Combine(Path.GetTempPath(), $"amphetamine-personalization-{Guid.NewGuid():N}.json");
        using var main = new MainViewModel(new FakeProvider(), new AppSettings(path)
        {
            Language = "ru", Theme = "dark", AnimationsEnabled = false,
        });
        var panel = new SessionPanel(main, () => { }, () => { }) { ReuseFlyout = reuseFlyout };
        panel.AttachToTray(TrayAnchor, menuBarTimer: true);
        try
        {
            Assert.Empty(panel.GetVisualDescendants().OfType<ThemeSwatch>());
            Assert.DoesNotContain(panel.GetVisualDescendants(), child => child is Button { Name: "ThemeSettingsTab" });
            panel.ShowAppearance(true);
            Dispatcher.UIThread.RunJobs();
            await test(main, panel);
        }
        finally
        {
            panel.Close();
            await main.CloseAsync().WaitAsync(TimeSpan.FromSeconds(8));
            File.Delete(path);
        }
    });

    private static Button Tile(SessionPanel panel, string key) =>
        Find<Grid>(panel, "ThemeChoices").Children.OfType<Button>().Single(tile => Equals(tile.Tag, key));

    private static Button Star(Button tile) =>
        tile.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("theme-favorite"));

    private static T Find<T>(SessionPanel panel, string name) where T : Control =>
        panel.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    private static Point MoveTo(SessionPanel panel, Control control)
    {
        var center = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), panel)!.Value;
        panel.MouseMove(center);
        return center;
    }

    private static void Click(SessionPanel panel, Control control)
    {
        var point = MoveTo(panel, control);
        panel.MouseDown(point, MouseButton.Left);
        panel.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Key(SessionPanel panel, PhysicalKey key)
    {
        panel.KeyPressQwerty(key, RawInputModifiers.None);
        panel.KeyReleaseQwerty(key, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task WaitUntil(Func<bool> ready)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
        while (!ready())
        {
            await Task.Delay(20, timeout.Token);
        }
    }

    private sealed class TransitionClock : TimeProvider
    {
        private long _milliseconds;
        private long? _lastFrame;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp()
        {
            _lastFrame = _milliseconds;
            return _milliseconds;
        }

        public async Task HalfFade(SessionPanel panel)
        {
            _lastFrame = null;
            await WaitUntil(() => panel.OutgoingTheme.IsVisible && _lastFrame == _milliseconds);
            _milliseconds += 90;
            await WaitUntil(() => panel.OutgoingTheme.IsVisible && _lastFrame == _milliseconds &&
                                  panel.OutgoingTheme.Opacity is > .49 and < .51);
        }

        public async Task FinishFade(SessionPanel panel)
        {
            await HalfFade(panel);
            _milliseconds += 90;
            await WaitUntil(() => !panel.OutgoingTheme.IsVisible);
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
