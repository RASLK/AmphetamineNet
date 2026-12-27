using AmphetamineNet.Native;
using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class FlyoutTests
{
    [Fact]
    public void QueuedClickUsesTheFirstRealPositionWithoutMovingToAnotherDisplay()
    {
        var clicked = new PixelRect(-974, 0, 80, 24);
        Assert.Equal(clicked, MacStatusItem.ResolveClickAnchor(clicked,
            () => throw new InvalidOperationException("The original screen must win.")));
        Assert.Equal(clicked, MacStatusItem.ResolveClickAnchor(default, () => clicked));
        Assert.Equal(default(PixelRect), MacStatusItem.ResolveClickAnchor(default, () => null));
    }

    [Fact]
    public Task EarlyClickWaitsForRealCoordinatesOnceAndPendingClicksCanBeCancelled() =>
        PanelTestSession.RunAsync(async () =>
        {
            var anchor = new PixelRect(1241, 7, 98, 25);
            var calls = 0;
            var opened = new List<PixelRect?>();
            using var first = App.AwaitTrayButton(() => ++calls < 3 ? null : anchor, opened.Add);
            await WaitFor(() => opened.Count > 0);
            var second = App.AwaitTrayButton(() => anchor, opened.Add);
            second.Dispose();
            await Task.Delay(60);
            Assert.Equal(3, calls);
            Assert.Equal(anchor, Assert.Single(opened));
        });

    [Fact]
    public Task MissingButtonStopsPollingAfterThreeAttempts() =>
        PanelTestSession.RunAsync(async () =>
        {
            var attempts = 0;
            var completions = new List<PixelRect?>();
            using var waiting = App.AwaitTrayButton(() => { attempts++; return null; }, completions.Add);
            await WaitFor(() => completions.Count != 0);
            Assert.Null(Assert.Single(completions));
            Assert.Equal(3, attempts);
        });

    [Fact]
    public Task MissingCoordinatesKeepTheFlyoutOnTheMenuEdgeWithoutAFakePointer() =>
        WithPanel((_, panel, _) =>
        {
            panel.DismissFlyout();
            App.ResumeTrayClick(panel, null, anchor => panel.AttachToTray(anchor, menuBarTimer: true));
            Dispatcher.UIThread.RunJobs();
            var work = panel.Screens.Primary!.WorkingArea;
            Assert.True(panel.IsFlyout && panel.IsVisible);
            Assert.False(panel.ShowInTaskbar);
            Assert.Equal(WindowDecorations.None, panel.WindowDecorations);
            Assert.Equal(work.Y, panel.Position.Y);
            Assert.Equal(work.Right, panel.Position.X + (int)Math.Round(panel.ClientSize.Width));
            Assert.False(panel.AnchorTip.IsVisible);
            panel.DismissFlyout();
            panel.AttachToTray(new PixelRect(450, 0, 22, 24), menuBarTimer: true);
            Assert.True(panel.AnchorTip.IsVisible);
            return Task.CompletedTask;
        }, reuseFlyout: true);

    [Fact]
    public Task LateTrayPositionExpandsThePinnedPanelOnlyOnce() => WithPanel(async (vm, panel, _) =>
    {
        await vm.StartWithDurationCommand.ExecuteAsync(15);
        panel.SetCompact(true);
        Assert.True(panel.IsPinned);
        var bounds = new PixelRect(450, 0, 22, 24);
        using var waiting = App.AwaitTrayButton(() => bounds, position =>
            App.ResumeTrayClick(panel, position, anchor => panel.AttachToTray(anchor, menuBarTimer: true)));
        await WaitFor(() => !panel.IsPinned);
        Assert.True(panel.IsVisible && panel.AnchorTip.IsVisible);
        App.ResumeTrayClick(panel, null, _ => Assert.Fail("Do not move another open panel."));
    }, reuseFlyout: true);

    [Theory]
    [InlineData(750, 0, 0, 550, 32)]
    [InlineData(1580, 0, 0, 1168, 32)]
    [InlineData(3, 1060, 0, 0, 440)]
    [InlineData(-1460, 0, -1600, -1600, 32)]
    [InlineData(-510, 1060, -1600, -710, 440)]
    public void AnchorFollowsTheClickedScreenAndAvoidsItsTaskbar(int x, int y, int origin, int left, int top)
    {
        var anchor = new PixelRect(x, y, 32, 24);
        var work = new PixelRect(origin, 32, 1600, 1008);
        Assert.Equal(new PixelPoint(left, top), SessionPanel.FlyoutPosition(anchor, work, new PixelSize(432, 600)));
    }

    [Fact]
    public Task DismissingTheTrayFlyoutLeavesTheStartupWindowAvailable() =>
        WithPanel((vm, mainWindow, _) =>
        {
            var anchor = new PixelRect(450, 0, 22, 24);
            var decorations = mainWindow.WindowDecorations;
            var closed = false;
            mainWindow.Closed += (_, _) => closed = true;

            var flyout = App.SelectFlyout(mainWindow, mainWindow, () => new SessionPanel(vm, () => { }, () => { }));
            try
            {
                Assert.NotSame(mainWindow, flyout);
                flyout.AttachToTray(anchor, menuBarTimer: false);
                Assert.True(flyout.IsFlyout);
                Assert.True(flyout.IsVisible);
                Assert.Same(flyout, App.SelectFlyout(flyout, mainWindow, () => throw new InvalidOperationException()));
                flyout.DismissFlyout();
                Assert.False(flyout.IsVisible);
                Assert.False(closed);
                Assert.True(mainWindow.IsVisible);
                Assert.True(mainWindow.ShowInTaskbar);
                Assert.False(mainWindow.IsFlyout);
                Assert.Equal(decorations, mainWindow.WindowDecorations);
            }
            finally
            {
                if (flyout.IsVisible)
                {
                    flyout.Close();
                }
            }
            return Task.CompletedTask;
        }, attachToTray: false);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task FlyoutUsesOneActivationPerMacShowAndHonorsOptOut(bool activate) =>
        PanelTestSession.RunAsync(async () =>
        {
            using var test = new AgentSessionsTests.Fixture();
            var panel = new SessionPanel(test.Main, () => { }, () => { })
            {
                ReuseFlyout = true,
                ShowActivated = activate,
            };
            try
            {
                var activations = 0;
                panel.Activated += (_, _) => activations++;
                panel.PrepareFlyout();
                for (var attempt = 0; attempt < 2; attempt++)
                {
                    panel.AttachToTray(new PixelRect(450, 0, 80, 24), true);
                    Dispatcher.UIThread.RunJobs();
                    Assert.True(panel.IsVisible);
                    if (OperatingSystem.IsMacOS() || !activate)
                    {
                        Assert.Equal(activate ? attempt + 1 : 0, activations);
                    }
                    else
                    {
                        Assert.True(panel.IsActive);
                    }
                    panel.DismissFlyout();
                }
            }
            finally
            {
                panel.Close();
                await test.Main.CloseAsync();
            }
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task FirstVisibleFrameUsesTheCurrentSessionSize(bool timed) => PanelTestSession.RunAsync(async () =>
    {
        using var test = new AgentSessionsTests.Fixture();
        var panel = new SessionPanel(test.Main, () => { }, () => { }) { ShowActivated = false };
        try
        {
            test.Main.AnimationsEnabled = true;
            panel.SetRenderScaling(2);
            panel.PrepareFlyout();
            if (timed)
            {
                await test.Main.StartWithDurationCommand.ExecuteAsync(30);
            }
            Size? first = null;
            panel.Opened += (_, _) => first = panel.FlyoutRoot.Bounds.Size;
            panel.AttachToTray(new PixelRect(450, 0, 80, 24), true);
            using var frame = panel.CaptureRenderedFrame();
            Assert.NotNull(frame);
            Assert.Equal(first, panel.FlyoutRoot.Bounds.Size);
            var position = panel.Position;
            await WaitFor(() => panel.Header.Opacity == 1);
            using var last = panel.CaptureRenderedFrame();
            Assert.Equal(first, panel.FlyoutRoot.Bounds.Size);
            Assert.Equal(frame.PixelSize, last!.PixelSize);
            Assert.Equal(position, panel.Position);
        }
        finally
        {
            panel.Close();
            await test.Main.CloseAsync();
        }
    });

    [Fact]
    public Task ReattachingAnAlreadyVisibleMiniPanelRetainsKeyboardControl() =>
        WithPanel(async (vm, panel, _) =>
        {
            await vm.StartWithDurationCommand.ExecuteAsync(30);
            panel.SetCompact(true);
            Dispatcher.UIThread.RunJobs();
            Assert.True(panel.IsPinned);
            var end = vm.Session.EndsAt;
            var activations = 0;
            panel.Activated += (_, _) => activations++;
            panel.AttachToTray(new PixelRect(450, 0, 80, 24), true);
            Dispatcher.UIThread.RunJobs();
            Assert.False(panel.IsPinned);
            Assert.Equal(1, activations);
            Assert.True(panel.IsActive);
            Escape(panel);
            Assert.False(panel.IsVisible);
            Assert.Equal(end, vm.Session.EndsAt);
        }, reuseFlyout: true);

    [Fact]
    public Task PreparedFlyoutStaysHiddenAndReopensWithCurrentSettingsAndNoOldSelection() =>
        PanelTestSession.RunAsync(async () =>
        {
            var dir = Directory.CreateTempSubdirectory("flyout-reuse-");
            var settings = new AppSettings(Path.Combine(dir.FullName, "session.json"))
            {
                Theme = "newyear", Language = "ru", AnimationsEnabled = false,
            };
            var provider = new Fake();
            using var vm = new MainViewModel(provider, settings, new Clock(TimeZoneInfo.Utc));
            var panel = new SessionPanel(vm, () => { }, () => { })
            {
                ReuseFlyout = true,
                ListProcesses = _ => [new ProcessChoice(Environment.ProcessId + 1, "test", 42)],
            };
            var anchor = new PixelRect(450, 0, 22, 24);
            try
            {
                panel.PrepareFlyout();
                Assert.False(panel.IsVisible);
                Assert.True(panel.DesiredSize.Width > 0);
                Assert.Equal(0, provider.Count);
                panel.AttachToTray(anchor, true);
                Tap(panel, "ProcessMode");
                var list = Find<ListBox>(panel, "ProcessList");
                await WaitFor(() => list.ItemCount == 1);
                list.SelectedIndex = 0;
                panel.DismissFlyout();
                Assert.False(panel.IsVisible);
                Assert.Empty(list.Items);
                vm.Language = "en";
                vm.Theme = "forest";
                await vm.StartWithDurationCommand.ExecuteAsync(15);
                for (var i = 0; i < 3; i++)
                {
                    panel.AttachToTray(anchor, true);
                    Dispatcher.UIThread.RunJobs();
                    Assert.True(Find<Button>(panel, "StopSession").IsEffectivelyVisible);
                    Assert.Equal(Localization.T("menu.stop"), Find<TextBlock>(panel, "StopText").Text);
                    Assert.Equal(PanelTheme.Forest, panel.RequestedThemeVariant);
                    Assert.False(list.IsEffectivelyVisible);
                    Escape(panel);
                    Assert.False(panel.IsVisible);
                }
                Assert.Equal(1, provider.Count);
                Assert.Equal(0, provider.Releases);
            }
            finally
            {
                panel.Close();
                await vm.CloseAsync().WaitAsync(TimeSpan.FromSeconds(8));
                dir.Delete(true);
            }
        });

    [Fact]
    public Task FlyoutFrameRemainsTransparentAcrossPaletteChanges() => WithPanel((vm, panel, _) =>
    {
        foreach (var theme in new[] { "light", "forest", "newyear", "system" })
        {
            vm.Theme = theme;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, Assert.IsAssignableFrom<ISolidColorBrush>(panel.Background).Color.A);
        }
        return Task.CompletedTask;
    });

    [Fact]
    public Task NativeSceneKeepsMovingWithOrWithoutDigitsAndRespectsReducedMotion() => WithPanel(async (vm, _, _) =>
    {
        vm.AnimationsEnabled = false;
        vm.ShowTrayTimer = true;
        using var native = new TrayAnimator(vm, _ => { }, native: true);
        using var portable = new TrayAnimator(vm, _ => { }, native: false);
        Assert.Equal(0, native.Current?.Scene);
        Assert.Equal(-1, portable.Current?.Scene);
        await vm.StartWithDurationCommand.ExecuteAsync(60);
        Assert.True(native.Current?.Compact);
        Assert.Equal(0, native.Current?.Scene);
        Assert.NotEmpty(vm.TrayTimer);
        vm.AnimationsEnabled = true;
        await WaitFor(() => native.Current?.Scene > 0);
        vm.AnimationsEnabled = false;
        await vm.StartWithDurationCommand.ExecuteAsync(0);
        Assert.Empty(vm.TrayTimer);
        Assert.False(native.Current?.Compact);
        Assert.Equal(0, native.Current?.Scene);
        Assert.Equal(-1, portable.Current?.Scene);
        vm.ShowTrayTimer = false;
        Assert.False(native.Current?.Compact);
        vm.AnimationsEnabled = true;
        await WaitFor(() => native.Current?.Scene > 0);
        vm.AnimationsEnabled = false;
        vm.ShowTrayTimer = true;
        Assert.False(native.Current?.Compact);
        Assert.Equal(0, native.Current?.Scene);
        vm.SetReducedMotion(true);
        vm.AnimationsEnabled = true;
        native.SetHovered(true);
        await Task.Delay(260);
        Assert.Equal(0, native.Current?.Scene);
        Assert.Equal(0, native.Current?.Hover);
        vm.SetReducedMotion(false);
        await WaitFor(() => native.Current?.Hover == TrayFrame.Lift);
    });

    [Fact]
    public Task HidingDigitsExpandsTheTimedSceneWithoutRestartingIt() => WithPanel(async (vm, panel, provider) =>
    {
        vm.AnimationsEnabled = false;
        vm.ShowTrayTimer = true;
        using var native = new TrayAnimator(vm, _ => { }, native: true);
        await vm.StartWithDurationCommand.ExecuteAsync(60);
        var deadline = vm.Session.EndsAt;
        var timed = Assert.IsType<TrayFrame>(native.Current);
        Assert.True(timed.Compact);
        Tap(panel, "AppearanceButton");
        var toggle = Find<ToggleSwitch>(panel, "TrayTimerSwitch");
        Assert.True(toggle.IsEffectivelyVisible && toggle.IsChecked == true);
        toggle.IsChecked = false;
        Assert.Empty(vm.TrayTimer);
        Assert.Equal(timed with { Compact = false }, native.Current);
        Assert.Equal(deadline, vm.Session.EndsAt);
        toggle.IsChecked = true;
        Assert.NotEmpty(vm.TrayTimer);
        Assert.Equal(timed, native.Current);
        Assert.Equal(deadline, vm.Session.EndsAt);
        Assert.Equal(1, provider.Count);
    });

    [Fact]
    public Task NativeLidWaitsForConfirmationAndReversesFromTheVisiblePose() => WithPanel(async (vm, _, provider) =>
    {
        vm.AnimationsEnabled = true;
        await vm.StartWithDurationCommand.ExecuteAsync(60);
        var countdown = vm.TrayTimer;
        Assert.NotEmpty(countdown);
        var frames = new List<(TrayFrame Frame, string Timer)>();
        // Keep real dispatcher ticks but hold the animation clock at each checkpoint. The reverse
        // motion can otherwise finish before the next tick on a loaded CI host.
        var clock = new AnimationClock();
        using var native = new TrayAnimator(vm, frame => frames.Add((frame, vm.TrayTimer)), native: true, clock);
        clock.Advance(300);
        using var portable = new TrayAnimator(vm, _ => { }, native: false);
        await WaitFor(() => native.Current?.Scene >= 2);
        var scene = native.Current!.Value.Scene;

        using var release = new ManualResetEventSlim();
        provider.BeforeApply = token => release.Wait(TimeSpan.FromSeconds(5), token);
        try
        {
            vm.AllowClosedLid = true;
            Assert.Equal(TrayMark.Timed, native.Current?.Visual.Mark);
            Assert.InRange(native.Current!.Value.Scene, scene, TrayFrame.SceneFrames - 1);
            clock.Advance(120);
            await WaitFor(() => native.Current?.Visual.Mark == TrayMark.Pending);
            Assert.False(native.Current?.Visual.Lid);
            Assert.Equal(-1, native.Current?.LidPose);
        }
        finally
        {
            release.Set();
            provider.BeforeApply = null;
        }

        await WaitFor(() => !vm.IsBusy && native.Current?.Visual.Lid == true);
        clock.Advance(125);
        await WaitFor(() => native.Current is { LidPose: > 1 and < 10 });
        var visible = native.Current!.Value.LidPose;
        var reverseAt = frames.Count;
        vm.AllowClosedLid = false;
        await WaitFor(() => !vm.IsBusy && native.Current?.Visual.Lid == false);
        clock.Advance(55);
        await WaitFor(() => native.Current is { LidPose: > 0 } frame && frame.LidPose < visible);
        clock.Advance(200);
        await WaitFor(() => !vm.IsBusy && native.Current?.LidPose == -1);
        var reversal = frames.Skip(reverseAt).Select(sample => sample.Frame)
            .Where(frame => !frame.Visual.Lid && frame.LidPose >= 0).ToArray();
        Assert.NotEmpty(reversal);
        Assert.InRange(reversal[0].LidPose, visible, TrayFrame.PoseSteps - 1);
        Assert.True(reversal[^1].LidPose < reversal[0].LidPose);
        Assert.Equal(-1, portable.Current?.LidPose);
        Assert.All(frames, sample =>
        {
            Assert.True(sample.Frame.Compact);
            Assert.Equal(countdown, sample.Timer);
        });
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task NativeLightSettlesWhenMotionIsDisabled(bool reduced) => WithPanel(async (vm, _, _) =>
    {
        vm.AnimationsEnabled = true;
        await vm.StartWithDurationCommand.ExecuteAsync(60);
        var countdown = vm.TrayTimer;
        Assert.NotEmpty(countdown);
        var frames = new List<(TrayFrame Frame, string Timer)>();
        using var native = new TrayAnimator(vm, frame => frames.Add((frame, vm.TrayTimer)), native: true);
        using var portable = new TrayAnimator(vm, _ => { }, native: false);
        vm.PreventDisplaySleep = true;
        await WaitFor(() => native.Current is { LightPose: > 0 and < TrayFrame.PoseSteps });
        Assert.Equal(-1, native.Current?.LidPose);
        Assert.Equal(-1, portable.Current?.LightPose);
        if (reduced)
        {
            vm.SetReducedMotion(true);
        }
        else
        {
            vm.AnimationsEnabled = false;
        }
        Assert.True(native.Current?.Visual.Display);
        Assert.Equal(-1, native.Current?.LightPose);
        vm.SetReducedMotion(false);
        vm.AnimationsEnabled = true;
        Assert.Equal(-1, native.Current?.LightPose);
        Assert.All(frames, sample =>
        {
            Assert.True(sample.Frame.Compact);
            Assert.Equal(countdown, sample.Timer);
        });
        await vm.StopSessionCommand.ExecuteAsync(null);
        Assert.Equal(-1, native.Current?.LidPose);
        Assert.Equal(-1, native.Current?.LightPose);
    });

    [Fact]
    public Task NativeLightAnimatesWhileTheLidRequestRemainsUnconfirmed() => WithPanel(async (vm, _, provider) =>
    {
        provider.RefuseLid = true;
        vm.AllowClosedLid = true;
        vm.AnimationsEnabled = true;
        await vm.StartWithDurationCommand.ExecuteAsync(0);
        Assert.True(vm.IsPartial);
        Assert.False(vm.EffectiveLid);
        var frames = new List<TrayFrame>();
        using var native = new TrayAnimator(vm, frames.Add, native: true);

        vm.PreventDisplaySleep = true;
        await WaitFor(() => vm.EffectiveDisplay);
        Assert.Contains(frames, frame => frame is { LightPose: >= 0, Visual: { Display: true, Partial: true } });
        Assert.All(frames, frame =>
        {
            Assert.True(frame.Visual.Partial);
            Assert.False(frame.Visual.Lid);
            Assert.Equal(-1, frame.LidPose);
        });
    });

    [Fact]
    public Task ReducedMotionShowsPendingOnlyAfterTheConfirmationDelay() => WithPanel(async (vm, _, provider) =>
    {
        vm.AnimationsEnabled = true;
        vm.SetReducedMotion(true);
        await vm.StartWithDurationCommand.ExecuteAsync(0);
        var frames = new List<TrayFrame>();
        using var native = new TrayAnimator(vm, frames.Add, native: true);
        using var release = new ManualResetEventSlim();
        provider.BeforeApply = token => release.Wait(TimeSpan.FromSeconds(5), token);
        try
        {
            vm.PreventDisplaySleep = true;
            Assert.True(vm.IsBusy);
            Assert.Equal(TrayMark.Unlimited, Assert.Single(frames).Visual.Mark);
            await WaitFor(() => native.Current?.Visual.Mark == TrayMark.Pending);
            Assert.True(vm.IsBusy);
        }
        finally
        {
            release.Set();
            provider.BeforeApply = null;
        }

        await WaitFor(() => !vm.IsBusy && native.Current?.Visual.Display == true);
        Assert.Equal(new[] { TrayMark.Unlimited, TrayMark.Pending, TrayMark.Unlimited }, frames.Select(frame => frame.Visual.Mark));
        Assert.All(frames, frame =>
        {
            Assert.Equal(0, frame.Scene);
            Assert.Equal(-1, frame.LidPose);
            Assert.Equal(-1, frame.LightPose);
        });
    });

    [Fact]
    public Task NativeContrastChangeReplacesPreviewEvenWithMotionOffAndExplicitTheme() =>
        WithPanel((vm, panel, _) =>
        {
            vm.Theme = "glass";
            vm.AnimationsEnabled = false;
            using var animator = new TrayAnimator(vm, _ => { }, native: true);
            panel.TrayAnimation = animator;
            int captures = 0;
            panel.UseNativePreview(theme =>
            {
                Assert.Null(theme);
                captures++;
                return TrayIconPainter.Preview(animator.Current!.Value);
            });
            var image = Find<Image>(panel, "TrayPreview");
            var first = image.Source;
            panel.InvalidateNativePreview();
            Assert.NotNull(image.Source);
            Assert.NotSame(first, image.Source);
            panel.DismissFlyout();
            panel.InvalidateNativePreview();
            Assert.Null(image.Source);
            Assert.Equal(2, captures);
            panel.AttachToTray(new PixelRect(450, 0, 98, 25), true);
            Assert.Equal(3, captures);
            Assert.NotNull(image.Source);
            return Task.CompletedTask;
        }, reuseFlyout: true);

    [Fact]
    public Task ThemeTilesReadNativePalettesOncePerStateAndRefreshWhenContrastChanges() =>
        WithPanel((vm, panel, _) =>
        {
            vm.AnimationsEnabled = false;
            using var animator = new TrayAnimator(vm, _ => { }, native: true);
            panel.TrayAnimation = animator;
            var palettes = new List<string>();
            panel.UseNativePreview(theme =>
            {
                if (theme is not null)
                {
                    palettes.Add(theme);
                }
                return null;
            });
            Assert.Empty(palettes);
            panel.ShowAppearance(true);
            var pages = Appearance.Themes.Skip(1).Chunk(6).ToArray();
            Assert.Equal(pages[0].Append(TrayAnimator.SystemTheme).Order(), palettes.Order());
            palettes.Clear();
            panel.ShowAppearance(false);
            panel.ShowAppearance(true);
            Assert.Empty(palettes);
            for (var index = 1; index < pages.Length; index++)
            {
                palettes.Clear();
                Tap(panel, "ThemeNextPage");
                Assert.Equal(pages[index].Order(), palettes.Order());
                palettes.Clear();
                panel.InvalidateNativePreview();
                Assert.Equal(pages[index].Append(TrayAnimator.SystemTheme).Order(), palettes.Order());
            }
            return Task.CompletedTask;
        }, reuseFlyout: true);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task FlyoutMirrorsTheTrayAndOnlyAnimatesWhileOpen(bool nativePreview) => WithPanel(async (vm, panel, _) =>
    {
        panel.DismissFlyout();
        vm.Theme = "dark";
        vm.AnimationsEnabled = true;
        using var animator = new TrayAnimator(vm, _ => { }, native: true);
        panel.TrayAnimation = animator;
        if (nativePreview)
        {
            panel.UseNativePreview(_ => TrayIconPainter.Preview(animator.Current!.Value));
        }
        var anchor = new PixelRect(450, 0, 22, 24);
        // A slow host may finish the transition inside a synchronous input dispatch.
        // Observe its first painted values instead of sampling after the dispatcher drains.
        var root = Find<Grid>(panel, "FlyoutRoot");
        var frames = new List<(Size Size, double Opacity, bool Transformed)>();
        panel.Header.PropertyChanged += (_, change) =>
        {
            if (change.Property == Visual.OpacityProperty)
            {
                Assert.Equal(1, root.Opacity);
                frames.Add((root.Bounds.Size, panel.Header.Opacity, root.RenderTransform is not null));
            }
        };
        panel.AttachToTray(anchor, true);
        await WaitFor(() => panel.Header.Opacity == 1);
        Assert.NotEmpty(frames);
        Assert.InRange(frames[0].Opacity, .7, .99);
        Assert.Equal(1, frames[^1].Opacity);
        Assert.All(frames, frame =>
        {
            Assert.False(frame.Transformed);
            Assert.Equal(root.Bounds.Size, frame.Size);
        });
        var icon = Find<Image>(panel, "TrayPreview");
        var original = icon.Source;
        Assert.NotNull(original);
        animator.SetHovered(true);
        await WaitFor(() => animator.Current?.Hover == TrayFrame.Lift);
        Assert.NotSame(original, icon.Source);
        Assert.True(icon.IsEffectivelyVisible);
        Assert.True(Find<StackPanel>(panel, "HeaderText").IsVisualAncestorOf(icon));

        var editor = Find<StackPanel>(panel, "TimeEditor");
        double? slideStart = null;
        editor.PropertyChanged += (_, change) =>
        {
            if (change.Property == Visual.OpacityProperty && editor.RenderTransform is TranslateTransform slide)
            {
                slideStart ??= slide.X;
            }
        };
        Tap(panel, "DeadlineMode");
        Assert.True(slideStart is > 0);
        Assert.Null(Find<Border>(panel, "ModeBar").RenderTransform);
        vm.AnimationsEnabled = false;
        Assert.Null(editor.RenderTransform);
        Assert.Equal(1, editor.Opacity);
        Tap(panel, "DurationMode");
        Assert.Null(Find<StackPanel>(panel, "QuickActions").RenderTransform);

        panel.DismissFlyout();
        var hidden = icon.Source;
        await vm.StartWithDurationCommand.ExecuteAsync(60);
        Assert.Same(hidden, icon.Source);
        panel.AttachToTray(anchor, true);
        Assert.NotSame(hidden, icon.Source);
        Assert.Null(root.RenderTransform);
    }, reuseFlyout: true);

    [Fact]
    public Task InlineCustomTimeRestartsTheSessionAndEscapeDismissesOnlyTheFlyout() =>
        WithPanel(async (vm, panel, provider) =>
        {
            Assert.True(panel.IsFlyout);
            Assert.Equal(WindowDecorations.None, panel.WindowDecorations);
            Assert.False(panel.ShowInTaskbar);
            Tap(panel, "CustomDuration");
            var input = Find<TextBox>(panel, "TimeInput");
            Assert.True(input.IsEffectivelyVisible);
            input.Text = "0";
            Tap(panel, "StartTime");
            Assert.Equal(0, provider.Count);
            Assert.True(Find<TextBlock>(panel, "TimeError").IsEffectivelyVisible);
            input.Text = "47";
            Assert.False(Find<TextBlock>(panel, "TimeError").IsVisible);
            Tap(panel, "StartTime");
            await WaitFor(() => vm.IsSessionActive);
            Assert.Equal("47:00", vm.TrayTimer);
            Assert.True(Find<Button>(panel, "SwitchDuration").IsEffectivelyVisible);
            Tap(panel, "RestartTimer");
            Tap(panel, "Start15");
            await WaitFor(() => vm.IsSessionActive && vm.SelectedDurationMinutes == 15);
            Assert.Equal("15:00", vm.TrayTimer);
            Assert.Equal(1, provider.Count);
            Tap(panel, "AppearanceButton");
            var timer = Find<ToggleSwitch>(panel, "TrayTimerSwitch");
            Assert.True(timer.IsEffectivelyVisible);
            timer.IsChecked = false;
            Assert.Empty(vm.TrayTimer);
            Escape(panel);
            Assert.True(panel.IsVisible);
            Escape(panel);
            Assert.False(panel.IsVisible);
            Assert.True(vm.IsSessionActive);
            Assert.Equal(0, provider.Releases);
        });

    [Fact]
    public Task ActiveTimerKeepsTheCustomDraftAndFocusWhileApplyingDisplayProtection() =>
        WithPanel(async (vm, panel, provider) =>
        {
            await vm.StartWithDurationCommand.ExecuteAsync(15);
            var deadline = vm.Session.EndsAt;
            Tap(panel, "RestartTimer");
            Tap(panel, "CustomDuration");
            var input = Find<TextBox>(panel, "TimeInput");
            var submit = Find<Button>(panel, "StartTime");
            input.Text = "73";
            input.SelectionStart = 1;
            input.SelectionEnd = 2;
            Assert.True(input.IsFocused);

            using var finishApply = new ManualResetEventSlim();
            provider.BeforeApply = token => finishApply.Wait(TimeSpan.FromSeconds(5), token);
            try
            {
                Find<ToggleSwitch>(panel, "DisplaySwitch").IsChecked = true;
                Assert.True(vm.IsBusy);
                Assert.True(input.IsEffectivelyVisible);
                Assert.True(input.IsFocused);
                Assert.False(submit.IsEnabled);
                Assert.True(Find<Button>(panel, "CancelSession").IsEffectivelyVisible);
                panel.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                panel.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                Assert.Null(vm.CustomDurationMinutes);
            }
            finally
            {
                finishApply.Set();
                await WaitFor(() => !vm.IsBusy);
                provider.BeforeApply = null;
            }

            Assert.Equal(deadline, vm.Session.EndsAt);
            Assert.True(vm.EffectiveDisplay);
            Assert.True(input.IsEffectivelyVisible);
            Assert.True(input.IsFocused);
            Assert.Equal("73", input.Text);
            Assert.Equal(1, input.SelectionStart);
            Assert.Equal(2, input.SelectionEnd);
            Tap(panel, "StartTime");
            await WaitFor(() => vm.IsSessionActive);
            Assert.Equal(73, vm.CustomDurationMinutes);
            Assert.Equal("1:13:00", vm.TrayTimer);
            Assert.False(input.IsEffectivelyVisible);
            Assert.True(Find<Button>(panel, "SwitchDuration").IsEffectivelyVisible);
            Assert.Equal(2, provider.Count);
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task OptionCancellationOrRefusalStillEndsTheRestartEditor(bool cancel) =>
        WithPanel(async (vm, panel, provider) =>
        {
            await vm.StartWithDurationCommand.ExecuteAsync(15);
            Tap(panel, "RestartTimer");
            Tap(panel, "CustomDuration");
            var input = Find<TextBox>(panel, "TimeInput");
            input.Text = "73";

            using var finishApply = new ManualResetEventSlim(!cancel);
            provider.BeforeApply = token => finishApply.Wait(TimeSpan.FromSeconds(5), token);
            provider.RefuseLid = true;
            try
            {
                Find<ToggleSwitch>(panel, "LidSwitch").IsChecked = true;
                if (cancel)
                {
                    Assert.True(vm.CanCancel);
                    Escape(panel);
                }
            }
            finally
            {
                finishApply.Set();
                await WaitFor(() => !vm.IsBusy);
                provider.BeforeApply = null;
            }

            Assert.False(input.IsEffectivelyVisible);
            Assert.True(panel.IsVisible);
            Assert.Null(vm.CustomDurationMinutes);
            if (cancel)
            {
                Assert.True(vm.CanStart);
                Assert.Equal(1, provider.Releases);
                Assert.True(Find<Button>(panel, "Start15").IsEffectivelyVisible);
            }
            else
            {
                Assert.True(vm.IsPartial);
                Assert.False(Find<Button>(panel, "RestartTimer").IsEffectivelyVisible);
                Assert.True(Find<Button>(panel, "RetrySession").IsEffectivelyVisible);
                Assert.True(Find<Button>(panel, "KeepApplied").IsEffectivelyVisible);
            }
        });

    [Fact]
    public Task TomorrowResolvesToAnAbsoluteDeadlineAndPastInputCannotStart() =>
        WithPanel(async (vm, panel, provider) =>
        {
            Tap(panel, "DeadlineMode");
            var input = Find<TextBox>(panel, "TimeInput");
            input.Text = "16:00";
            Tap(panel, "StartTime");
            Assert.True(Find<TextBlock>(panel, "TimeError").IsVisible);
            Assert.Equal(0, provider.Count);
            Tap(panel, "Tomorrow");
            input.Text = "00:05";
            Tap(panel, "StartTime");
            await WaitFor(() => vm.IsSessionActive);
            Assert.Contains("26.12", vm.DetailText);
            Assert.False(vm.CanExtend);
            Assert.Equal(new DateTimeOffset(2026, 12, 26, 0, 5, 0, TimeSpan.Zero), vm.Session.EndsAt);
        });

    [Fact]
    public Task TimerAndInfinityAreOneClickApartWithDigitsOnlyForTimedSessions() =>
        WithPanel(async (vm, panel, provider) =>
        {
            Assert.Empty(vm.TrayTimer);
            await vm.SetCustomDurationAndStartAsync(47);
            Assert.Equal("47:00", vm.TrayTimer);
            var position = panel.Position;
            Tap(panel, "SwitchDuration");
            await WaitFor(() => vm.IsSessionActive && !vm.IsTimedSession);
            Assert.Empty(vm.TrayTimer);
            var other = new SessionPanel(vm, () => { }, () => { });
            try
            {
                other.AttachToTray(new PixelRect(450, 0, 78, 24), true);
                Assert.Equal(47, Find<Button>(other, "SwitchDuration").CommandParameter);
            }
            finally
            {
                other.Close();
            }
            vm.ToggleOption(true);
            await WaitFor(() => vm.EffectiveDisplay);
            Assert.Empty(vm.TrayTimer);
            vm.ShowTrayTimer = false;
            Tap(panel, "SwitchDuration");
            await WaitFor(() => vm.IsTimedSession);
            Assert.Empty(vm.TrayTimer);
            vm.ShowTrayTimer = true;
            Assert.Equal("47:00", vm.TrayTimer);
            Assert.True(vm.EffectiveDisplay);
            Assert.Equal(2, provider.Count);
            Assert.Equal(0, provider.Releases);
            Assert.Equal(position.X, panel.Position.X);
            await vm.StopSessionCommand.ExecuteAsync(null);
            Assert.Empty(vm.TrayTimer);
        });

    [Fact]
    public Task DecorativeLayersStayBehindEveryPageAndOutOfCompactMode() => WithPanel(async (vm, panel, provider) =>
    {
        var surround = Find<PanelSurround>(panel, "Surround");
        var air = Find<PanelAir>(panel, "Air");
        var rim = Find<PanelSurround>(panel, "Rim");
        var root = Find<Grid>(panel, "SceneRoot");
        var position = panel.Position;
        var width = panel.Width;
        foreach (var theme in Appearance.Themes)
        {
            vm.Theme = theme;
            foreach (var page in new[] { "DeadlineMode", "ProfilesMode", "ProcessMode", "DurationMode" })
            {
                Tap(panel, page);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(width, panel.Width);
                Assert.Equal(position, panel.Position);
                Assert.True(rim.IsEffectivelyVisible && !rim.IsHitTestVisible);
                foreach (var layer in new Control[] { air, surround })
                {
                    Assert.True(layer.IsEffectivelyVisible && !layer.IsHitTestVisible);
                    Assert.Equal(root.Bounds.Size, layer.Bounds.Size);
                }
            }
        }
        Assert.Equal(0, provider.Count);
        await vm.StartWithDurationCommand.ExecuteAsync(0);
        panel.SetCompact(true);
        Assert.False(surround.IsVisible || air.IsVisible || rim.IsVisible);
    });

    [Fact]
    public Task WholeRowsAnimateAndReleaseWithoutMovingTheirHitTargets() =>
        WithPanel(async (vm, panel, provider) =>
        {
            vm.AnimationsEnabled = true;
            Dispatcher.UIThread.RunJobs();
            var display = Find<OptionArt>(panel, "DisplayArt");
            var lid = Find<OptionArt>(panel, "LidArt");
            var power = Find<OptionArt>(panel, "PowerArt");
            var first = display.TranslatePoint(new Point(20, 20), panel)!.Value;
            var second = Find<Grid>(panel, "LidRow").TranslatePoint(new Point(122, 18), panel)!.Value;
            var third = Find<ToggleSwitch>(panel, "PowerSwitch").TranslatePoint(new Point(20, 20), panel)!.Value;
            panel.MouseMove(first);
            await WaitFor(() => display.Hover > 0);
            panel.MouseMove(second);
            await WaitFor(() => display.Hover == 0 && lid.Hover == 1);
            Assert.Equal(first, display.TranslatePoint(new Point(20, 20), panel));
            panel.MouseMove(third);
            await WaitFor(() => lid.Hover == 0 && power.Hover == 1);
            vm.SetReducedMotion(true);
            Assert.Equal(0, power.Hover);
            panel.MouseMove(first);
            await Task.Delay(80);
            Assert.Equal(0, display.Hover);
            vm.SetReducedMotion(false);
            panel.MouseMove(second);
            await WaitFor(() => lid.Hover > 0);
            panel.ShowAppearance(true);
            Assert.Equal(0, lid.Hover);
            Assert.Equal(0, provider.Count);
        });

    [Fact]
    public Task OptionLabelIconAndSwitchEachToggleExactlyOnce() =>
        WithPanel((vm, panel, provider) =>
        {
            void Click(Control control, double x)
            {
                Dispatcher.UIThread.RunJobs();
                var point = control.TranslatePoint(new Point(x, control.Bounds.Height / 2), panel)!.Value;
                panel.MouseMove(point);
                panel.MouseDown(point, MouseButton.Left);
                panel.MouseUp(point, MouseButton.Left);
                Dispatcher.UIThread.RunJobs();
            }
            Click(Find<TextBlock>(panel, "DisplayText"), 12);
            Assert.True(vm.PreventDisplaySleep);
            Assert.True(Find<OptionArt>(panel, "DisplayArt").IsOn);
            Click(Find<ToggleSwitch>(panel, "DisplaySwitch"), 19);
            Assert.False(vm.PreventDisplaySleep);
            Assert.False(Find<OptionArt>(panel, "DisplayArt").IsOn);
            Click(Find<Grid>(panel, "DisplayRow"), 10);
            Assert.True(vm.PreventDisplaySleep);
            Click(Find<TextBlock>(panel, "PowerHint"), 8);
            Assert.True(vm.OnlyOnMains);
            Assert.True(Find<OptionArt>(panel, "PowerArt").IsOn);
            Click(Find<TextBlock>(panel, "LidText"), 8);
            Assert.True(vm.AllowClosedLid);
            Assert.True(Find<OptionArt>(panel, "LidArt").IsOn);
            Tap(panel, "AppearanceButton");
            Click(Find<TextBlock>(panel, "TrayTimerText"), 20);
            Assert.False(vm.ShowTrayTimer);
            Assert.Equal(0, provider.Count);
            return Task.CompletedTask;
        });

    [Fact]
    public Task SelectingAndLeavingTheProcessListDoesNotStartOrRetainTheSelection() =>
        WithPanel(async (vm, panel, provider) =>
        {
            Tap(panel, "ProcessMode");
            var list = Find<ListBox>(panel, "ProcessList");
            await WaitFor(() => list.ItemCount == 2);
            Find<TextBox>(panel, "ProcessSearch").Text = "test";
            Assert.Equal(1, list.ItemCount);
            list.SelectedIndex = 0;
            Dispatcher.UIThread.RunJobs();
            Assert.True(Find<Button>(panel, "StartProcess").IsEnabled);
            Tap(panel, "DurationMode");
            Assert.Equal(0, list.ItemCount);
            Assert.False(vm.IsSessionActive);
            Assert.Equal(0, provider.Count);
        });

    [Fact]
    public Task ProcessIdentityIsRequiredAndStopLeavesTheProcessAlive() =>
        WithPanel(async (vm, panel, provider) =>
        {
            var id = Environment.ProcessId;
            var started = Assert.IsType<long>(SessionSources.ReadProcessStart(id));
            var process = new ProcessChoice(id, "worker", started);
            await vm.StartProcessAsync(process with { StartedUtcTicks = started - 1 });
            Assert.Equal(Localization.T("mode.exited"), vm.DetailText);
            Assert.Equal(0, provider.Count);
            Assert.False(vm.HasSession);
            await vm.StartProcessAsync(process);
            Assert.Equal(TrayMark.Process, vm.TrayVisual.Mark);
            Assert.Empty(vm.TrayTimer);
            Assert.False(Find<Button>(panel, "SwitchDuration").IsEffectivelyVisible);
            Assert.Equal("worker", Find<TextBlock>(panel, "SessionHeading").Text);
            Tap(panel, "StopSession");
            await WaitFor(() => vm.CanStart);
            Assert.True(process.IsAlive());
            Assert.Equal(1, provider.Releases);
        });

    [Fact]
    public Task PausedProfileAllowsStopAndCannotChangeTheNormalStartOrAutostartSettings() =>
        WithPanel(async (vm, panel, provider) =>
        {
            await vm.StartProfileAsync(new SessionProfile("Render", 90, true, true, true));
            Assert.True(vm.IsPaused);
            Assert.Equal(TrayMark.Paused, vm.TrayVisual.Mark);
            Assert.Empty(vm.TrayTimer);
            Assert.False(Find<Button>(panel, "SwitchDuration").IsEffectivelyVisible);
            Assert.Equal("1:30:00", vm.RemainingText);
            Assert.False(vm.CanStart);
            Assert.False(Find<StackPanel>(panel, "Options").IsVisible);
            Assert.True(Find<Button>(panel, "StopSession").IsEffectivelyVisible);
            Assert.Equal(Localization.T("menu.stop"), new TrayViewModel(vm).ToggleSessionHeader);
            Tap(panel, "StopSession");
            await WaitFor(() => vm.CanStart);
            Assert.Equal(0, provider.Count);
            Assert.False(vm.OnlyOnMains);
            Assert.False(vm.PreventDisplaySleep);
            Assert.False(vm.AllowClosedLid);
            Assert.Equal(15, vm.SelectedDurationMinutes);
        });

    [Fact]
    public Task FailedProfileCanRetryAndOrdinaryButtonsAlwaysShowTheirOwnOptions() =>
        WithPanel(async (vm, panel, provider) =>
        {
            provider.Fail = true;
            await vm.StartProfileAsync(vm.Profiles[0]);
            Assert.True(vm.CanRetry);
            Assert.Empty(vm.TrayTimer);
            Assert.False(Find<ToggleSwitch>(panel, "DisplaySwitch").IsChecked);
            provider.Fail = false;
            await vm.RetryCommand.ExecuteAsync(null);
            Assert.True(vm.EffectiveDisplay);
            Assert.Equal("1:00:00", vm.TrayTimer);
            await vm.StopSessionCommand.ExecuteAsync(null);
            Assert.False(vm.PreventDisplaySleep);
            await vm.StartWithDurationCommand.ExecuteAsync(15);
            Assert.False(vm.EffectiveDisplay);
            Assert.Equal("15:00", vm.TrayTimer);
        });

    [Fact]
    public async Task TrayPreferencesAndProfileSnapshotsRoundTripWithoutChangingAutomaticStartup()
    {
        var dir = Directory.CreateTempSubdirectory("flyout-settings-");
        try
        {
            var path = Path.Combine(dir.FullName, "settings.json");
            using var main = new MainViewModel(new Fake(), new AppSettings(path)
            {
                DurationMinutes = 30,
                StartWithSession = true,
            });
            main.ShowTrayTimer = false;
            main.OnlyOnMains = true;
            SessionProfile[] entries = [new("Demo", 45, true, false, false)];
            main.SaveProfiles(entries);
            entries[0] = entries[0] with { Name = "Changed" };
            await main.CloseAsync();
            var saved = AppSettings.Load(path);
            Assert.False(saved.LoadFailed);
            Assert.False(saved.ShowTrayTimer);
            Assert.True(saved.OnlyOnMains);
            Assert.True(saved.StartWithSession);
            Assert.Equal(30, saved.DurationMinutes);
            Assert.Equal(new SessionProfile("Demo", 45, true, false, false), Assert.Single(saved.Profiles!));
        }
        finally
        {
            dir.Delete(true);
        }
    }

    [Fact]
    public Task InvalidAndAmbiguousTimesDoNotSilentlyMoveTheDeadline() =>
        WithPanel((vm, _, _) =>
        {
            var date = new DateOnly(2027, 3, 14);
            Assert.Equal("mode.invalid", vm.ResolveDeadline(date, "24:00", out _));
            Assert.Equal("mode.invalid", vm.ResolveDeadline(date, "12", out _));
            Assert.Equal("mode.ambiguous", vm.ResolveDeadline(date, "02:30", out _));
            Assert.Equal("mode.ambiguous", vm.ResolveDeadline(new DateOnly(2027, 11, 7), "01:30", out _));
            return Task.CompletedTask;
        }, TimeZoneInfo.FindSystemTimeZoneById("America/New_York"));

    private static void Escape(Window panel)
    {
        panel.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        if (panel.IsVisible)
        {
            panel.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        }
    }

    private static Task WithPanel(Func<MainViewModel, SessionPanel, Fake, Task> test, TimeZoneInfo? zone = null,
        bool reuseFlyout = false, bool attachToTray = true) =>
        PanelTestSession.RunAsync(async () =>
        {
            var dir = Directory.CreateTempSubdirectory("flyout-");
            var path = Path.Combine(dir.FullName, "session.json");
            var provider = new Fake();
            using var vm = new MainViewModel(provider, new AppSettings(path)
            {
                Language = "ru", DurationMinutes = 15, Theme = "newyear", AnimationsEnabled = false,
            }, new Clock(zone ?? TimeZoneInfo.Utc)) { ReadPower = () => false };
            var panel = new SessionPanel(vm, () => throw new InvalidOperationException(), () => { })
            {
                ReuseFlyout = reuseFlyout,
                ListProcesses = _ => [new ProcessChoice(Environment.ProcessId, "self", 99),
                    new ProcessChoice(Environment.ProcessId + 1, "test", 100),
                    new ProcessChoice(Environment.ProcessId + 2, "second", 101)],
            };
            if (attachToTray)
            {
                panel.AttachToTray(new PixelRect(450, 0, 22, 24), true);
            }
            else
            {
                panel.Show();
            }
            try
            {
                await test(vm, panel, provider);
            }
            finally
            {
                if (panel.IsVisible || reuseFlyout)
                {
                    panel.Close();
                }
                await vm.CloseAsync().WaitAsync(TimeSpan.FromSeconds(8));
                dir.Delete(true);
            }
        });

    private static async Task WaitFor(Func<bool> ready)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(6));
        while (!ready())
        {
            await Task.Delay(15, limit.Token);
        }
    }

    private static T Find<T>(Window panel, string name) where T : Control => panel.FindControl<T>(name)!;
    private static void Tap(Window panel, string name)
    {
        Dispatcher.UIThread.RunJobs();
        var control = Find<Button>(panel, name);
        Assert.True(control.IsEffectivelyVisible && control.Focus(), name);
        panel.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        panel.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
    }

    private sealed class AnimationClock : TimeProvider
    {
        private long _ticks;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => _ticks;
        public void Advance(long milliseconds) => _ticks += milliseconds;
    }

    private sealed class Clock(TimeZoneInfo zone) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 25, 17, 30, 0, TimeSpan.Zero);
        public override TimeZoneInfo LocalTimeZone => zone;
    }

    private sealed class Fake : IKeepAwakeProvider
    {
        public bool SupportsClosedLid => true;
        public int Count { get; private set; }
        public int Releases { get; private set; }
        public bool Fail { get; set; }
        public bool RefuseLid { get; set; }
        public Action<CancellationToken>? BeforeApply { get; set; }
        public AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken token)
        {
            Count++;
            BeforeApply?.Invoke(token);
            return Fail ? throw new IOException() : new AppliedAwakeOptions(options.AllowClosedLid && !RefuseLid, options.PreventDisplaySleep);
        }
        public void Release() => Releases++;
        public void Dispose() { }
    }
}
