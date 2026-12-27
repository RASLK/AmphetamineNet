using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;
using Arc = Avalonia.Controls.Shapes.Arc;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class PanelTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(8);

    [Fact]
    public Task AllThemeChoicesPreserveTheSessionAndMatchTheTimerDialog() => OnPanelAsync(async (main, panel, provider) =>
    {
        main.Language = "ru";
        main.AnimationsEnabled = false;
        await main.StartWithDurationCommand.ExecuteAsync(30);
        var deadline = main.Session.EndsAt;
        var preview = Find<Image>(panel, "TrayPreview").Source;
        Activate(panel, "AppearanceButton");
        var choices = Find<Grid>(panel, "ThemeChoices");
        var system = Find<Button>(panel, "SystemTheme");
        var next = Find<Button>(panel, "ThemeNextPage");
        var colors = new HashSet<Color>();
        var keys = new List<string>();
        while (true)
        {
            var buttons = choices.Children.OfType<Button>().Prepend(system).ToArray();
            foreach (var button in keys.Count == 0 ? buttons : buttons.Skip(1))
            {
                var key = Assert.IsType<string>(button.Tag);
                keys.Add(key);
                Assert.Equal(Localization.T("theme." + key), AutomationProperties.GetName(button));
                button.RaiseEvent(new(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(key, main.Theme);
                Assert.Same(button, Assert.Single(buttons, b => b.Classes.Contains("selected")));
                Assert.Equal(Localization.T("theme.selected"), AutomationProperties.GetItemStatus(button));
                var badge = button.GetVisualDescendants().OfType<Border>().Single(x => x.Classes.Contains("selection-mark"));
                var artwork = button.GetVisualDescendants().OfType<ThemeSwatch>().Single();
                Assert.True(badge.IsEffectivelyVisible);
                Assert.False(new Rect(badge.TranslatePoint(default, button)!.Value, badge.Bounds.Size)
                    .Intersects(new Rect(artwork.TranslatePoint(default, button)!.Value, artwork.Bounds.Size)));
                Assert.Equal(key == "newyear", Find<WinterScene>(panel, "Winter").IsEffectivelyVisible);
                var dialog = new CustomDurationWindow(45);
                PanelTheme.Apply(dialog, main.Theme, main.AnimationsEnabled);
                dialog.Show();
                try
                {
                    var paper = Assert.IsAssignableFrom<ISolidColorBrush>(panel.Background).Color;
                    Assert.Equal(paper, Assert.IsAssignableFrom<ISolidColorBrush>(dialog.Background).Color);
                    if (key != "system")
                    {
                        Assert.True(colors.Add(paper));
                    }
                    AssertVisibleTextFits(panel, "ru");
                }
                finally
                {
                    dialog.Close();
                }
            }
            if (!next.IsEnabled)
            {
                break;
            }
            Activate(panel, "ThemeNextPage");
        }
        Assert.Equal(Appearance.Themes, keys);
        panel.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.True(Find<Button>(panel, "AppearanceButton").IsEffectivelyVisible);
        Assert.NotSame(preview, Find<Image>(panel, "TrayPreview").Source);
        Assert.Equal(deadline, main.Session.EndsAt);
        Assert.Equal(1, provider.ApplyCalls);
    });

    [Fact]
    public Task SystemPreviewFollowsOsWhileThePanelKeepsAnExplicitPalette() => OnPanelAsync(async (main, panel, _) =>
    {
        var application = Avalonia.Application.Current!;
        var previous = application.RequestedThemeVariant;
        try
        {
            application.RequestedThemeVariant = ThemeVariant.Light;
            main.AnimationsEnabled = false;
            main.Theme = "forest";
            Assert.Empty(Find<Grid>(panel, "ThemeChoices").Children);
            panel.ShowAppearance(true);
            Dispatcher.UIThread.RunJobs();
            var choices = Find<Grid>(panel, "ThemeChoices");
            Assert.Equal(Appearance.Themes.Skip(1).Take(6), choices.Children.Select(button => button.Tag));
            var systemPreview = Find<Button>(panel, "SystemTheme").GetVisualDescendants().OfType<ThemeSwatch>().Single();
            var system = Assert.IsType<ThemeVariantScope>(systemPreview.Child);
            var glyph = system.GetVisualDescendants().OfType<Image>().Single();
            var before = glyph.Source;
            Assert.NotNull(before);
            Assert.Equal(ThemeVariant.Light, system.ActualThemeVariant);
            application.RequestedThemeVariant = ThemeVariant.Dark;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(ThemeVariant.Dark, system.ActualThemeVariant);
            Assert.NotSame(before, glyph.Source);
            Assert.Equal(PanelTheme.Forest, panel.ActualThemeVariant);
            var idle = glyph.Source;
            await main.StartWithDurationCommand.ExecuteAsync(60);
            panel.ShowAppearance(true);
            Assert.NotSame(idle, glyph.Source);
        }
        finally
        {
            application.RequestedThemeVariant = previous;
        }
    });

    [Fact]
    public Task GalleryPageTransitionHonorsReducedMotion() => OnPanelAsync((main, panel, _) =>
    {
        main.Theme = "light";
        main.AnimationsEnabled = true;
        panel.ShowAppearance(true);
        Dispatcher.UIThread.RunJobs();
        var choices = Find<Grid>(panel, "ThemeChoices");
        var tiles = choices.Children.ToArray();
        var previews = choices.GetVisualDescendants().OfType<ThemeSwatch>().ToArray();
        Assert.Equal(6, previews.Length);
        Activate(panel, "ThemeNextPage");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(tiles, choices.Children);
        Assert.Equal(previews, choices.GetVisualDescendants().OfType<ThemeSwatch>());
        Assert.IsType<TranslateTransform>(choices.RenderTransform);
        Assert.Equal("light", main.Theme);
        main.SetReducedMotion(true);
        Assert.True(main.AnimationsEnabled);
        Assert.Null(choices.RenderTransform);
        Activate(panel, "ThemeNextPage");
        Assert.Equal("3 / 3", Find<TextBlock>(panel, "ThemePageIndicator").Text);
        Assert.Equal(tiles, choices.Children);
        Assert.Equal(previews, choices.GetVisualDescendants().OfType<ThemeSwatch>());
        Assert.Null(choices.RenderTransform);
        Activate(panel, "ThemePreviousPage");
        Assert.Equal("2 / 3", Find<TextBlock>(panel, "ThemePageIndicator").Text);
        Assert.Equal(tiles, choices.Children);
        Assert.Null(choices.RenderTransform);
        Assert.Equal("light", main.Theme);
        return Task.CompletedTask;
    });

    [Fact]
    public Task RapidPaletteChangesDoNotRecaptureThePanelOrRestartTheFade() => OnPanelAsync(async (main, panel, _) =>
    {
        panel.SetRenderScaling(2);
        main.AnimationsEnabled = false;
        main.Theme = "dark";
        main.AnimationsEnabled = true;
        panel.ShowAppearance(true);
        Dispatcher.UIThread.RunJobs();
        main.Theme = "sunset";
        var overlay = panel.OutgoingTheme;
        var first = overlay.Source;
        Assert.NotNull(first);
        await WaitForFrameAsync(() => overlay.IsVisible && overlay.Opacity < 1);
        var opacity = overlay.Opacity;
        main.Theme = "forest";
        main.Theme = "newyear";
        Assert.Same(first, overlay.Source);
        Assert.Equal(opacity, overlay.Opacity);
        Assert.Equal(PanelTheme.NewYear, panel.RequestedThemeVariant);
        await WaitForFrameAsync(() => !overlay.IsVisible);
        Assert.Null(overlay.Source);
        Assert.True(panel.Winter.IsEffectivelyVisible);
    });

    [Fact]
    public Task PaletteCrossfadeSamplesTheEntireRetinaFrame() => OnPanelAsync(async (main, panel, _) =>
    {
        panel.SetRenderScaling(2);
        main.AnimationsEnabled = false;
        main.Theme = "dark";
        main.AnimationsEnabled = true;
        using var prior = panel.CaptureRenderedFrame();
        Assert.NotNull(prior);
        main.Theme = "sunset";
        var overlay = Find<Image>(panel, "OutgoingTheme");
        Assert.NotNull(overlay.Source);
        Assert.Equal(prior.PixelSize.Width, overlay.Source.Size.Width);
        Assert.Equal(prior.PixelSize.Height, overlay.Source.Size.Height);
        Assert.Equal(panel.Bounds.Width, overlay.Width);
        Assert.Equal(panel.Bounds.Height, overlay.Height);
        main.AnimationsEnabled = false;
        Assert.Null(overlay.Source);
        await Task.CompletedTask;
    });

    [Fact]
    public Task WinterAnimationRespectsMotionPreferenceCompactModeAndClosing() => OnPanelAsync(async (main, panel, _) =>
    {
        Activate(panel, "AppearanceButton");
        var winter = Find<WinterScene>(panel, "Winter");
        var outgoing = Find<Image>(panel, "OutgoingTheme");
        main.Theme = "sunset";
        main.Theme = "forest";
        main.Theme = "newyear";
        Assert.True(outgoing.IsVisible);
        await WaitForFrameAsync(() => winter.TimeSeconds > 0 && !outgoing.IsVisible);
        Assert.Null(outgoing.Source);
        var motion = Find<ToggleSwitch>(panel, "MotionSwitch");
        motion.IsChecked = false;
        Assert.False(main.AnimationsEnabled);
        var still = winter.TimeSeconds;
        await Task.Delay(100);
        Assert.Equal(still, winter.TimeSeconds);
        Activate(panel, "AppearanceDone");
        await main.StartWithDurationCommand.ExecuteAsync(30);
        Assert.True(winter.IsAwake);
        Assert.InRange(winter.Progress!.Value, .9, 1);
        main.AnimationsEnabled = true;
        await WaitForFrameAsync(() => winter.TimeSeconds > still);
        panel.SetCompact(true);
        var compact = winter.TimeSeconds;
        await Task.Delay(100);
        Assert.Equal(compact, winter.TimeSeconds);
        panel.SetCompact(false);
        await WaitForFrameAsync(() => winter.TimeSeconds > compact);
        panel.Close();
        var last = winter.TimeSeconds;
        await Task.Delay(100);
        Assert.Equal(last, winter.TimeSeconds);
        Assert.Null(outgoing.Source);
    });

    private static async Task WaitForFrameAsync(Func<bool> ready)
    {
        using var limit = new CancellationTokenSource(Timeout);
        while (!ready())
        {
            await Task.Delay(15, limit.Token);
        }
    }

    [Fact]
    public Task CompactModeKeepsTimeAndControlsAndReturnsToFullSizeOnStop() => OnPanelAsync(async (main, panel, provider) =>
    {
        panel.SetCompact(true);
        Assert.False(panel.Topmost);
        await main.StartWithDurationCommand.ExecuteAsync(30);
        var deadline = main.Session.EndsAt;
        var fullHeight = panel.Bounds.Height;
        Activate(panel, "Compact");
        Dispatcher.UIThread.RunJobs();
        Assert.True(panel.Topmost);
        Assert.True(panel.Bounds.Height < fullHeight);
        Assert.True(Find<Button>(panel, "Expand").IsEffectivelyVisible);
        Assert.False(Find<ToggleSwitch>(panel, "DisplaySwitch").IsEffectivelyVisible);
        Assert.Equal(main.DetailText, Find<TextBlock>(panel, "SessionDetail").Text);
        Activate(panel, "ExtendSession");
        Assert.Equal(deadline!.Value.AddMinutes(15), main.Session.EndsAt);
        Assert.True(panel.Topmost);
        panel.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        panel.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.False(panel.Topmost);
        Assert.True(Find<ToggleSwitch>(panel, "DisplaySwitch").IsEffectivelyVisible);
        Activate(panel, "Compact");
        Activate(panel, "Expand");
        Assert.False(panel.Topmost);
        Activate(panel, "Compact");
        Activate(panel, "StopSession");
        await main.StopSessionCommand.ExecutionTask!.WaitAsync(Timeout);
        Assert.False(panel.Topmost);
        Assert.True(Find<Button>(panel, "Start15").IsEffectivelyVisible);
        Assert.Equal(1, provider.ApplyCalls);
    });

    [Fact]
    public Task ExtraDurationsAndRecentCustomTimeStartWithOneSelection() => OnPanelAsync(async (main, panel, _) =>
    {
        Assert.False(Find<Button>(panel, "StartRecent").IsVisible);
        Activate(panel, "More");
        foreach (var minutes in new[] { 5, 120, 300, 480 })
        {
            var button = Find<Button>(panel, $"Start{minutes}");
            Assert.True(button.IsEffectivelyVisible);
            Assert.Equal(minutes, button.CommandParameter);
            Assert.Equal(Localization.FormatDuration(minutes), AutomationProperties.GetName(button));
        }
        Activate(panel, "Start480");
        await main.StartWithDurationCommand.ExecutionTask!.WaitAsync(Timeout);
        Assert.Equal(480, main.SelectedDurationMinutes);
        await main.StopSessionCommand.ExecuteAsync(null);
        await main.SetCustomDurationAndStartAsync(47);
        await main.StopSessionCommand.ExecuteAsync(null);
        Activate(panel, "StartRecent");
        await main.StartWithDurationCommand.ExecutionTask!.WaitAsync(Timeout);
        Assert.Equal(47, main.SelectedDurationMinutes);
        Assert.InRange(main.Session.Remaining!.Value.TotalMinutes, 46, 47);
        await main.StopSessionCommand.ExecuteAsync(null);
        await main.SetCustomDurationAndStartAsync(15);
        await main.StopSessionCommand.ExecuteAsync(null);
        Assert.False(Find<Button>(panel, "StartRecent").IsVisible);
    });

    [Theory]
    [InlineData(12)]
    [InlineData(23)]
    public Task PendingDisplayDoesNotBounceOrMoveTheControlUnderThePointer(int startHour) =>
        OnPanelAsync(async (main, panel, provider) =>
        {
            main.AnimationsEnabled = false;
            await main.StartWithDurationCommand.ExecuteAsync(30);
            main.AnimationsEnabled = true;
            var toggle = Find<ToggleSwitch>(panel, "DisplaySwitch");
            var values = new List<bool?>();
            toggle.IsCheckedChanged += (_, _) => values.Add(toggle.IsChecked);
            using var finish = new ManualResetEventSlim();
            provider.BeforeApply = token => finish.Wait(Timeout, token);
            Dispatcher.UIThread.RunJobs();
            var position = toggle.TranslatePoint(default, panel);
            try
            {
                toggle.IsChecked = true;
                Dispatcher.UIThread.RunJobs();
                Assert.True(main.IsBusy);
                Assert.False(main.EffectiveDisplay);
                Assert.NotEmpty(main.TrayTimer);
                Assert.True(toggle.IsChecked);
                Assert.Equal(position, toggle.TranslatePoint(default, panel));
            }
            finally
            {
                finish.Set();
            }
            await WaitForFrameAsync(() => !main.IsBusy);
            Dispatcher.UIThread.RunJobs();
            Assert.True(main.EffectiveDisplay);
            Assert.Equal(position, toggle.TranslatePoint(default, panel));
            Assert.Equal(new bool?[] { true }, values);
            Assert.Null(Find<StackPanel>(panel, "Contents").RenderTransform);
        }, clock: new FixedClock(startHour));

    [Fact]
    public Task ChangingTheSwitchWithoutClickAndRetryingPreservesTheTimer() => OnPanelAsync(async (main, panel, provider) =>
    {
        var toggle = Find<ToggleSwitch>(panel, "DisplaySwitch");
        toggle.IsChecked = true;
        Assert.True(main.PreventDisplaySleep);
        Assert.False(main.EffectiveDisplay);
        Assert.Equal(0, provider.ApplyCalls);
        provider.DisplayResult = false;
        await main.StartWithDurationCommand.ExecuteAsync(30);
        Assert.False(toggle.IsChecked);
        Assert.True(main.IsPartial);
        var deadline = main.Session.EndsAt;
        panel.SetCompact(true);
        Assert.False(panel.Topmost);
        provider.DisplayResult = true;
        toggle.IsChecked = true;
        await main.RetryCommand.ExecutionTask!.WaitAsync(Timeout);
        Assert.Equal(deadline, main.Session.EndsAt);
        Assert.True(main.EffectiveDisplay);
        Assert.True(toggle.IsChecked);
        Assert.False(main.IsPartial);
        Assert.Equal(2, provider.ApplyCalls);
    });

    [Fact]
    public Task TimerCanBeExtendedAndAFailedStopCanBeRetried() => OnPanelAsync(async (main, panel, provider) =>
    {
        Assert.False(Find<Grid>(panel, "LidRow").IsVisible);
        Assert.True(Find<Button>(panel, "Start15").IsEffectivelyVisible);
        Activate(panel, "Start15");
        await main.StartWithDurationCommand.ExecutionTask!.WaitAsync(Timeout);

        Assert.True(main.IsTimedSession);
        Assert.Equal(15, main.SelectedDurationMinutes);
        Assert.False(Find<Button>(panel, "Start15").IsEffectivelyVisible);
        Assert.Equal(main.RemainingText, Find<TextBlock>(panel, "SessionHeading").Text);
        Assert.Equal(main.DetailText, Find<TextBlock>(panel, "SessionDetail").Text);
        Assert.True(Find<Arc>(panel, "ProgressRing").IsVisible);
        Assert.InRange(Find<Arc>(panel, "ProgressRing").SweepAngle, 350, 360);

        var endsAt = main.Session.EndsAt;
        Activate(panel, "ExtendSession");
        Assert.Equal(endsAt!.Value.AddMinutes(15), main.Session.EndsAt);

        provider.FailRelease = true;
        Activate(panel, "StopSession");
        await main.StopSessionCommand.ExecutionTask!.WaitAsync(Timeout);

        Assert.True(main.NeedsRecovery);
        Assert.False(Find<Button>(panel, "Start15").IsEffectivelyVisible);
        Assert.True(Find<Border>(panel, "SessionNotice").IsVisible);
        Assert.Equal(Localization.T("panel.recover"), Find<TextBlock>(panel, "RetryText").Text);

        provider.FailRelease = false;
        Activate(panel, "RetrySession");
        await main.RetryCommand.ExecutionTask!.WaitAsync(Timeout);

        Assert.True(main.CanStart);
        Assert.False(Find<Border>(panel, "SessionNotice").IsVisible);
        Assert.Equal(Localization.T("detail.restored"), Find<TextBlock>(panel, "SessionDetail").Text);
    });

    [Fact]
    public Task RepeatingEnterAfterAStopDoesNotStartANewSession() => OnPanelAsync(async (main, panel, provider) =>
    {
        Activate(panel, "Start30");
        await main.StartWithDurationCommand.ExecutionTask!.WaitAsync(Timeout);
        Activate(panel, "StopSession");
        await main.StopSessionCommand.ExecutionTask!.WaitAsync(Timeout);
        Dispatcher.UIThread.RunJobs();
        panel.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        panel.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Assert.False(main.IsBusy);
        Assert.False(main.IsSessionActive);
        Assert.Equal(1, provider.ApplyCalls);
    });

    [Fact]
    public Task CancelDuringStartKeepsPresetsUnavailableUntilTheRequestHasBeenReleased() => OnPanelAsync(async (main, panel, provider) =>
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        provider.BeforeApply = token =>
        {
            entered.SetResult();
            using var untilCancelled = new ManualResetEventSlim();
            untilCancelled.Wait(Timeout, token);
        };

        var start = Find<Button>(panel, "Start15");
        Activate(panel, "Start15");
        await entered.Task.WaitAsync(Timeout);
        Assert.True(main.IsBusy);
        Assert.True(Find<Button>(panel, "CancelSession").IsVisible);
        Assert.False(start.IsEffectivelyEnabled);
        panel.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Assert.Equal(1, provider.ApplyCalls);

        panel.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        await main.StartWithDurationCommand.ExecutionTask!.WaitAsync(Timeout);
        Assert.False(main.IsSessionActive);
        Assert.False(main.IsBusy);
        Assert.False(Find<Button>(panel, "CancelSession").IsVisible);
        Assert.True(start.IsEffectivelyEnabled);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task LanguageAndThemeUpdateInPlaceAndOptionsIndicatePartialFailure(bool requestedDisplay) => OnPanelAsync(async (main, panel, provider) =>
    {
        var languagePicker = Find<ComboBox>(panel, "LanguagePicker");
        languagePicker.SelectedItem = Localization.Languages.Single(language => language.Code == "ru");
        Assert.Equal("ru", main.Language);
        Assert.Equal(Localization.T("panel.start_for"), Find<TextBlock>(panel, "SessionHeading").Text);
        Assert.Equal(Localization.T("menu.language"), AutomationProperties.GetName(languagePicker));

        panel.RequestedThemeVariant = ThemeVariant.Light;
        var light = Assert.IsAssignableFrom<ISolidColorBrush>(panel.Background).Color;
        panel.RequestedThemeVariant = ThemeVariant.Dark;
        var dark = Assert.IsAssignableFrom<ISolidColorBrush>(panel.Background).Color;
        Assert.Equal(Color.Parse("#FAFAFE"), light);
        Assert.Equal(Color.Parse("#161722"), dark);

        var display = Find<ToggleSwitch>(panel, "DisplaySwitch");
        if (requestedDisplay)
        {
            Assert.True(display.Focus());
            panel.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
            panel.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
        }
        Assert.Equal(requestedDisplay, main.PreventDisplaySleep);
        provider.DisplayResult = !requestedDisplay;
        Activate(panel, "StartIndefinite");
        await main.StartWithDurationCommand.ExecutionTask!.WaitAsync(Timeout);
        Assert.True(main.IsPartial);
        Assert.False(main.IsTimedSession);
        Assert.Equal(main.ActiveOptionsText, Find<TextBlock>(panel, "SessionDetail").Text);
        Assert.Equal(main.EffectiveDisplay, display.IsChecked);
        Assert.True(Find<TextBlock>(panel, "DisplayWarning").IsVisible);
        Assert.Equal(Localization.T(requestedDisplay ? "panel.unavailable" : "panel.still_on"), AutomationProperties.GetHelpText(display));
        Assert.True(Find<Button>(panel, "StopSession").IsVisible);

        var heading = Find<TextBlock>(panel, "SessionHeading");
        var closedHeading = heading.Text;
        panel.Close();
        Localization.SetLanguage("en");
        Assert.Equal(closedHeading, heading.Text);
    });

    [Fact]
    public Task SuccessfulTrayChangeKeepsTheMiniPanelAndEscapeDuringAnUpdateExplicitlyEndsTheSession() =>
        OnPanelAsync(async (main, panel, provider) =>
        {
            await main.StartWithDurationCommand.ExecuteAsync(30);
            panel.SetCompact(true);
            var originalDeadline = main.Session.EndsAt;
            var applied = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            main.MenuChanged += () =>
            {
                if (!main.IsBusy && main.EffectiveDisplay)
                {
                    applied.TrySetResult();
                }
                if (main.CanStart)
                {
                    ended.TrySetResult();
                }
            };
            main.ToggleOption(display: true);
            await applied.Task.WaitAsync(Timeout);
            Assert.True(main.EffectiveDisplay);
            Assert.Equal(originalDeadline, main.Session.EndsAt);
            Assert.True(panel.Topmost);
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            provider.BeforeApply = token =>
            {
                entered.SetResult();
                using var wait = new ManualResetEventSlim();
                wait.Wait(Timeout, token);
            };
            main.ToggleOption(display: true);
            await entered.Task.WaitAsync(Timeout);
            Assert.Equal(Localization.T("panel.stop_pending"), Find<TextBlock>(panel, "CancelText").Text);
            Assert.True(Find<Button>(panel, "CancelSession").IsEffectivelyVisible);
            panel.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            await ended.Task.WaitAsync(Timeout);
            Assert.False(main.IsSessionActive);
            Assert.Null(main.Session.EndsAt);
            Assert.False(panel.Topmost);
        });

    [Fact]
    public Task CustomDurationAndExitUseTheirWindowActionsAndMacCanOfferTheLidOption() => PanelTestSession.RunAsync(async () =>
    {
        using var settings = new PanelSettings();
        using var main = new MainViewModel(new TestProvider { SupportsClosedLid = true }, settings.Value);
        var customRequests = 0;
        var exits = 0;
        var panel = new SessionPanel(main, () => customRequests++, () => exits++);
        panel.Show();
        try
        {
            Assert.True(Find<Grid>(panel, "LidRow").IsVisible);
            Activate(panel, "CustomDuration");
            Activate(panel, "ExitApplication");
            Assert.Equal(1, customRequests);
            Assert.Equal(1, exits);
            Assert.False(main.IsSessionActive);
        }
        finally
        {
            panel.Close();
            await main.CloseAsync().WaitAsync(Timeout);
        }
    });

    [Theory]
    [InlineData(false, 1)]
    [InlineData(false, 1.5)]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    [InlineData(true, 1.5)]
    [InlineData(true, 2)]
    public Task AllLanguagesFitThePanelAndTheDurationForm(bool dark, double scale) => OnPanelAsync(async (main, panel, _) =>
    {
        var theme = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        panel.RequestedThemeVariant = theme;
        panel.SetRenderScaling(scale);
        await main.SetCustomDurationAndStartAsync(1439);
        await main.StopSessionCommand.ExecuteAsync(null);
        Activate(panel, "More");

        var dialog = new CustomDurationWindow(null) { RequestedThemeVariant = theme };
        dialog.Show();
        try
        {
            dialog.SetRenderScaling(scale);
            dialog.KeyTextInput("0");
            dialog.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            var input = Assert.Single(dialog.GetVisualDescendants().OfType<TextBox>());
            var label = Assert.IsType<Label>(AutomationProperties.GetLabeledBy(input));
            Assert.Same(input, label.Target);

            foreach (var language in Localization.Languages)
            {
                Localization.SetLanguage(language.Code);
                Dispatcher.UIThread.RunJobs();
                var direction = language.Code is "ar" or "he" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
                Assert.Equal(direction, panel.FlowDirection);
                Assert.Equal(direction, dialog.FlowDirection);
                Assert.Equal(FlowDirection.LeftToRight, input.FlowDirection);
                Assert.Equal(Localization.T("custom.prompt"), AutomationProperties.GetName(label));
                Assert.Equal(Localization.T("custom.invalid"), AutomationProperties.GetHelpText(input));
                Assert.Equal(Assert.IsAssignableFrom<ISolidColorBrush>(panel.Background).Color,
                    Assert.IsAssignableFrom<ISolidColorBrush>(dialog.Background).Color);
                // A horizontal stack can measure its content beyond the button:
                // the text fits its own bounds while the arrow is clipped.
                foreach (var child in new Control[] { panel.MoreText, panel.Chevron })
                {
                    // RTL text and the expanded chevron have a reversed local X axis.
                    foreach (var edge in new[] { 0, child.Bounds.Width })
                    {
                        var x = child.TranslatePoint(new Point(edge, 0), panel.More)!.Value.X;
                        Assert.True(x >= -1 && x <= panel.More.Bounds.Width + 1,
                            $"{language.Code}: {child.Name} edge {x} outside {panel.More.Bounds.Width}");
                    }
                }
                AssertVisibleTextFits(panel, language.Code);
                AssertVisibleTextFits(dialog, language.Code);
            }
        }
        finally
        {
            dialog.Close();
        }

        main.AllowClosedLid = true;
        main.PreventDisplaySleep = true;
        await main.StartWithDurationCommand.ExecuteAsync(1440).WaitAsync(Timeout);
        foreach (var language in Localization.Languages)
        {
            Localization.SetLanguage(language.Code);
            Dispatcher.UIThread.RunJobs();
            AssertVisibleTextFits(panel, language.Code);
        }
        panel.SetCompact(true);
        foreach (var language in Localization.Languages)
        {
            Localization.SetLanguage(language.Code);
            Dispatcher.UIThread.RunJobs();
            AssertVisibleTextFits(panel, language.Code);
        }
    }, supportsClosedLid: true);

    private static void AssertVisibleTextFits(Window window, string language)
    {
        foreach (var text in window.GetVisualDescendants().OfType<TextBlock>().Where(text =>
            text.IsEffectivelyVisible && text.TemplatedParent is null && !string.IsNullOrEmpty(text.Text)))
        {
            Assert.True(text.TextLayout.Width <= text.Bounds.Width + 1 && text.TextLayout.Height <= text.Bounds.Height + 1,
                $"Clipped text '{text.Text}' in {language} at {window.RenderScaling}x in {window.ActualThemeVariant}.");
        }
    }

    private static Task OnPanelAsync(Func<MainViewModel, SessionPanel, TestProvider, Task> test,
        bool supportsClosedLid = false, TimeProvider? clock = null) => PanelTestSession.RunAsync(async () =>
    {
        using var settings = new PanelSettings();
        var provider = new TestProvider { SupportsClosedLid = supportsClosedLid };
        using var main = new MainViewModel(provider, settings.Value, clock);
        var panel = new SessionPanel(main, () => { }, () => { });
        panel.Show();
        try
        {
            await test(main, panel, provider);
        }
        finally
        {
            if (panel.IsVisible)
            {
                panel.Close();
            }
            await main.CloseAsync().WaitAsync(Timeout);
        }
    });

    private static void Activate(SessionPanel panel, string name)
    {
        Dispatcher.UIThread.RunJobs();
        Assert.True(Find<Button>(panel, name).Focus());
        panel.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        panel.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
    }

    private static T Find<T>(SessionPanel panel, string name) where T : Control =>
        panel.FindControl<T>(name) ?? throw new InvalidOperationException($"Missing panel control {name}.");

    private sealed class FixedClock(int hour) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 25, hour, 35, 0, TimeSpan.Zero);
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private sealed class PanelSettings : IDisposable
    {
        private readonly string _path = Path.Combine(Path.GetTempPath(), $"amphetamine-panel-{Guid.NewGuid():N}.json");

        public AppSettings Value => new(_path);

        public void Dispose() => File.Delete(_path);
    }

    private sealed class TestProvider : IKeepAwakeProvider
    {
        public bool SupportsClosedLid { get; init; }
        public bool FailRelease { get; set; }
        public bool? DisplayResult { get; set; }
        public Action<CancellationToken>? BeforeApply { get; set; }
        public int ApplyCalls { get; private set; }

        public AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken cancellationToken)
        {
            ApplyCalls++;
            BeforeApply?.Invoke(cancellationToken);
            return new(options.AllowClosedLid && SupportsClosedLid, DisplayResult ?? options.PreventDisplaySleep);
        }

        public void Release()
        {
            if (FailRelease)
            {
                throw new InvalidOperationException("Simulated release failure.");
            }
        }

        public void Dispose() { }
    }
}
