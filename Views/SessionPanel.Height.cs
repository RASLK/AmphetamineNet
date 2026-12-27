using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;

namespace AmphetamineNet.Views;

internal sealed partial class SessionPanel
{
    private const double FlyoutHeightDurationMs = 180;
    private bool _flyoutHeightReady;
    private double _naturalFlyoutHeight;
    private HeightTransition? _flyoutHeight;

    private bool FlyoutHeightAnimating => _flyoutHeight is { } current && current.Height != current.To;

    protected override Size MeasureOverride(Size availableSize)
    {
        var target = base.MeasureOverride(availableSize);
        var targetChanged = _naturalFlyoutHeight != target.Height;
        _naturalFlyoutHeight = target.Height;
        if (!_flyoutHeightReady || !IsFlyout || !IsVisible || WindowState == WindowState.Minimized ||
            !_main.MotionEnabled || _screenScale <= 0 || ClientSize.Height <= 0 || target.Height <= 0)
        {
            return target;
        }

        if (_flyoutHeight is { } current && current.To == target.Height)
        {
            return target.WithHeight(Math.Min(current.Height, MaxHeight));
        }
        if (!targetChanged)
        {
            // Some window managers acknowledge an earlier resize on a later layout pass.
            // An unchanged natural height should be applied directly on these passes.
            return target;
        }

        // Keep SizeToContent and measure against the final screen limit. The current frame only
        // changes the viewport that Avalonia arranges, keeping the real controls and scrollbar.
        var from = Math.Min(ClientSize.Height, MaxHeight);
        if (Math.Abs(target.Height - from) * _screenScale < 1)
        {
            var wasAnimating = FlyoutHeightAnimating;
            _flyoutHeight = null;
            if (wasAnimating)
            {
                UpdateClock();
            }
            return target;
        }

        // Start a replacement transition at the window's current client height.
        _flyoutHeight = new HeightTransition(from, target.Height, from, null);
        UpdateClock();
        return target.WithHeight(from);
    }

    private void AdvanceFlyoutHeight()
    {
        if (_flyoutHeight is not { } current || current.Height == current.To)
        {
            return;
        }

        var started = current.Started ?? Stopwatch.GetTimestamp();
        var remaining = Math.Max(0, 1 - Stopwatch.GetElapsedTime(started).TotalMilliseconds / FlyoutHeightDurationMs);
        var height = current.To;
        if (remaining > 0)
        {
            height += (current.From - current.To) * remaining * remaining;
            height = Math.Round(height * _screenScale) / _screenScale;
            height = Math.Clamp(height, Math.Min(current.From, current.To), Math.Max(current.From, current.To));
        }
        _flyoutHeight = current with { Height = height, Started = started };
        if (height != current.Height)
        {
            InvalidateMeasure();
        }
        if (height == current.To)
        {
            UpdateClock();
        }
    }

    private void StopFlyoutHeight()
    {
        var wasAnimating = FlyoutHeightAnimating;
        _flyoutHeight = null;
        if (wasAnimating)
        {
            InvalidateMeasure();
        }
    }

    private readonly record struct HeightTransition(double From, double To, double Height, long? Started);
}
