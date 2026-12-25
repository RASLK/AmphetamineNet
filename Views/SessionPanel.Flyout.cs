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
        // Resolve templates and initial text positions before the first click. Show will
        // still run layout for the clicked display, without a temporary on-screen window.
        Arrange(new Rect(DesiredSize));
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
        Shell.BoxShadow = BoxShadows.Parse("0 3 11 0 #44071526");
        SizeChanged += (_, _) => PlaceAtAnchor();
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
        var screen = Screens.ScreenFromPoint(anchor.Center) ?? Screens.Primary;
        if (screen is not null)
        {
            _anchor = anchor;
            _workArea = screen.WorkingArea;
            // Avalonia.Native uses global AppKit points, including on Retina screens.
            _screenScale = OperatingSystem.IsMacOS() ? 1 : screen.Scaling;
            _below = anchor.Center.Y <= _workArea.Center.Y;
            ConfigureFlyout();
            MaxWidth = _workArea.Width / _screenScale;
            MaxHeight = Math.Min(660 + FrameInset * 2, _workArea.Height / _screenScale);
            TrayTimerRow.IsVisible = menuBarTimer;
            if (_appliedTheme != _main.Theme || MotionSwitch.IsChecked != _main.AnimationsEnabled ||
                Classes.Contains("motion") != _main.MotionEnabled)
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
            Measure(new Size(Width, MaxHeight));
            PlaceAtAnchor(DesiredSize);
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
        if (!IsVisible)
        {
            Show();
        }
        PlaceAtAnchor();
        Activate();
    }

    private void PlaceAtAnchor(Size? size = null)
    {
        var actual = size ?? Bounds.Size;
        if (!IsFlyout || _screenScale <= 0 || actual.Width <= 0 || actual.Height <= 0)
        {
            return;
        }
        var pixelSize = PixelSize.FromSize(actual, _screenScale);
        var position = FlyoutPosition(_anchor, _workArea, pixelSize);
        if (Position != position)
        {
            Position = position;
        }
        AnchorTip.IsVisible = !_compact;
        AnchorTip.VerticalAlignment = _below ? Avalonia.Layout.VerticalAlignment.Top : Avalonia.Layout.VerticalAlignment.Bottom;
        if (!_below)
        {
            AnchorTip.Fill = Shell.Background;
        }
        AnchorTip.RenderTransform = _below ? null : new RotateTransform(180);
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
            if (IsVisible && !IsActive && !_compact && !LanguagePicker.IsDropDownOpen)
            {
                DismissFlyout();
            }
        }, TimeSpan.FromMilliseconds(110));
    }
}
