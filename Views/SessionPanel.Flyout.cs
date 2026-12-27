using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using AmphetamineNet.Services;

namespace AmphetamineNet.Views;

internal sealed partial class SessionPanel
{
    private const int FrameInset = 12;
    private PixelRect _anchor;
    private PixelRect _workArea;
    private double _screenScale;
    private bool _below;
    private IDisposable? _pendingDismiss;
    private IDisposable? _pendingPlacement;

    internal bool IsFlyout { get; private set; }
    internal bool IsPinned => _compact;

    internal void FollowTrayLayout(Func<PixelRect?> readButton)
    {
        _pendingPlacement?.Dispose();
        if (!IsFlyout || !IsVisible || _compact)
        {
            return;
        }
        // AppKit lays out a variable-width item asynchronously. A secondary display
        // can use a copy of the button, so never follow it to a different display.
        _pendingPlacement = DispatcherTimer.RunOnce(() =>
        {
            _pendingPlacement = null;
            if (IsVisible && !_compact && readButton() is { } updated &&
                Screens.ScreenFromPoint(updated.Center)?.Bounds.Contains(_anchor.Center) == true)
            {
                _anchor = updated;
                UpdateFlyoutMaxHeight();
                PlaceAtAnchor();
            }
        }, TimeSpan.FromMilliseconds(120));
    }

    /// <summary>Build and measure one hidden window without activating the app or starting its animation.</summary>
    internal void PrepareFlyout()
    {
        ConfigureFlyout();
        MaxHeight = 660 + FrameInset * 2;
        TrayTimerRow.IsVisible = true;
        RefreshLayout();
        Measure(new Size(Width, MaxHeight));
        // Window.Arrange uses the platform client size. Start with the measured
        // size instead of the platform default (often taller than the flyout).
        ClientSize = DesiredSize;
        Arrange(new Rect(ClientSize));
        // Initialize drawing and text caches once before the status item is clickable.
        // Use the real visual tree but retain neither a full-size image nor a second window.
        using var sample = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(1, 1));
        sample.Render(FlyoutRoot);
    }

    private void ConfigureFlyout()
    {
        if (IsFlyout)
        {
            return;
        }
        IsFlyout = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        ShowInTaskbar = false;
        WindowDecorations = WindowDecorations.None;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Background = Brushes.Transparent;
        Shell.Margin = new Thickness(FrameInset);
        Shell.CornerRadius = new CornerRadius(17);
        var shadow = new FlyoutShadow(FrameInset, Shell.CornerRadius.TopLeft);
        FlyoutRoot.Children.Insert(0, shadow);
        Closed += (_, _) => shadow.Dispose();
        // Update the tray edge on the platform resize notification, before this size is drawn.
        Resized += (_, e) => PlaceAtAnchor(e.ClientSize);
        Deactivated += (_, _) => QueueDismiss();
        Activated += (_, _) => CancelDismiss();
        Header.PointerPressed += (_, e) =>
        {
            if (_compact && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                BeginMoveDrag(e);
            }
        };
    }

    internal void DismissFlyout()
    {
        if (!ReuseFlyout)
        {
            Close();
            return;
        }

        Hide();
        DetachPanel();
        _restart = false;
        _lastState = null;
        AppearancePage.IsVisible = false;
        if (MoreDurations.IsVisible)
        {
            ShowMore(false);
        }
        Surface.Offset = default;
    }

    internal void AttachToTray(PixelRect anchor, bool menuBarTimer)
    {
        _flyoutHeightReady = false;
        StopFlyoutHeight();
        var screen = anchor.Width > 0 ? Screens.ScreenFromPoint(anchor.Center) ?? Screens.Primary : Screens.Primary;
        if (screen is null)
        {
            return;
        }

        _workArea = screen.WorkingArea;
        // A keyboard action can arrive without a button frame or a pointer.
        // Keep the same flyout at the menu edge, without pointing to another item.
        _anchor = anchor.Width > 0 ? anchor : new PixelRect(_workArea.Right - 1, _workArea.Y, 0, 0);
        // Avalonia.Native uses global AppKit points, including on Retina screens.
        _screenScale = OperatingSystem.IsMacOS() ? 1 : screen.Scaling;
        _below = _anchor.Center.Y <= _workArea.Center.Y;
        ConfigureFlyout();
        MaxWidth = _workArea.Width / _screenScale;
        UpdateFlyoutMaxHeight();
        TrayTimerRow.IsVisible = menuBarTimer;
        if (_appliedTheme != _main.Theme || MotionSwitch.IsChecked != _main.AnimationsEnabled ||
            Classes.Contains("motion") != _main.MotionEnabled || PersonalizationChanged)
        {
            ApplyAppearance();
        }
        if (_language != Localization.CurrentLanguage)
        {
            _compact = false;
            AppearancePage.IsVisible = false;
            RefreshLanguage();
        }
        else
        {
            SetCompact(false);
        }
        if (Preferences is { Recovery: not MacSleepRecoveryStatus.None })
        {
            OpenPreferences();
        }
        Measure(new Size(Width, MaxHeight));
        if (!IsVisible && ClientSize != DesiredSize)
        {
            ClientSize = DesiredSize;
        }
        PlaceAtAnchor(DesiredSize);

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
        var alreadyVisible = IsVisible;
        if (!alreadyVisible)
        {
            Show();
        }
        PlaceAtAnchor();
        // Avalonia.Native already makes the window key during Show. Only an
        // already-visible panel (e.g. pinned) needs to regain focus explicitly.
        if (ShowActivated && (alreadyVisible || !OperatingSystem.IsMacOS()))
        {
            Activate();
        }
        _flyoutHeightReady = true;
    }

    private void UpdateFlyoutMaxHeight()
    {
        var edge = _below ? _anchor.Bottom : _anchor.Y;
        edge = Math.Clamp(edge, _workArea.Y, _workArea.Bottom);
        var space = _below ? _workArea.Bottom - edge : edge - _workArea.Y;
        MaxHeight = Math.Min(660 + FrameInset * 2, space / _screenScale);
    }

    private void PlaceAtAnchor(Size? size = null)
    {
        var actual = size ?? ClientSize;
        if (!IsFlyout || _screenScale <= 0 || actual.Width <= 0 || actual.Height <= 0)
        {
            return;
        }
        // Client pixels converted to DIPs by the windowing backend can round slightly above an integer.
        var pixelSize = new PixelSize((int)Math.Round(actual.Width * _screenScale),
            (int)Math.Round(actual.Height * _screenScale));
        var position = FlyoutPosition(_anchor, _workArea, pixelSize);
        if (Position != position)
        {
            Position = position;
        }
        AnchorTip.IsVisible = !_compact && _anchor.Width > 0;
        AnchorTip.VerticalAlignment = _below ? Avalonia.Layout.VerticalAlignment.Top : Avalonia.Layout.VerticalAlignment.Bottom;
        if (!_below)
        {
            AnchorTip.Fill = Shell.Background;
        }
        AnchorTip.RenderTransform = _below ? null : AnchorTip.RenderTransform ?? new RotateTransform(180);
        var left = Math.Clamp((_anchor.Center.X - position.X) / _screenScale - 10, 26, Math.Max(26, actual.Width - 46));
        AnchorTip.Margin = new Thickness(left, 3, 0, 3);
    }

    internal static PixelPoint FlyoutPosition(PixelRect anchor, PixelRect work, PixelSize size)
    {
        var y = anchor.Center.Y <= work.Center.Y ? anchor.Bottom : anchor.Y - size.Height;
        return new PixelPoint(
            Math.Clamp(anchor.Center.X - size.Width / 2, work.X, Math.Max(work.X, work.Right - size.Width)),
            Math.Clamp(y, work.Y, Math.Max(work.Y, work.Bottom - size.Height)));
    }

    private void CancelDismiss()
    {
        _pendingDismiss?.Dispose();
        _pendingDismiss = null;
    }

    private void QueueDismiss()
    {
        CancelDismiss();
        // Let activation of the status button and owned selection menus settle first.
        _pendingDismiss = DispatcherTimer.RunOnce(() =>
        {
            _pendingDismiss = null;
            if (IsVisible && !IsActive && !_compact && !LanguagePicker.IsDropDownOpen &&
                PreferencesHost.Content is not PreferencesPage { IsLanguagePickerOpen: true })
            {
                DismissFlyout();
            }
        }, TimeSpan.FromMilliseconds(110));
    }
}
