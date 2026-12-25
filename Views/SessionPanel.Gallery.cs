using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace AmphetamineNet.Views;

internal sealed partial class SessionPanel
{
    private Button? _keyboardGalleryTile;
    private ThemeSwatch? _animatedGalleryPreview;

    private void InitializeGalleryMotion()
    {
        AppearancePage.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty)
            {
                RefreshGalleryMotionTarget();
            }
        };
    }

    private void ObserveGalleryTile(Button button)
    {
        button.PropertyChanged += OnGalleryTileChanged;
        button.GotFocus += OnGalleryTileGotFocus;
        button.LostFocus += OnGalleryTileLostFocus;
        button.AddHandler(PointerPressedEvent, OnGalleryTilePointerPressed, RoutingStrategies.Tunnel);
    }

    private void OnGalleryTileChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == IsPointerOverProperty)
        {
            RefreshGalleryMotionTarget();
        }
    }

    private void OnGalleryTileGotFocus(object? sender, FocusChangedEventArgs e)
    {
        if (e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional)
        {
            SetKeyboardGalleryTile((Button)sender!);
        }
    }

    private void SetKeyboardGalleryTile(Button? tile)
    {
        if (_keyboardGalleryTile != tile)
        {
            _keyboardGalleryTile = tile;
            RefreshGalleryMotionTarget();
        }
    }

    private void OnGalleryTileLostFocus(object? sender, FocusChangedEventArgs e)
    {
        if (ReferenceEquals(sender, _keyboardGalleryTile))
        {
            SetKeyboardGalleryTile(null);
        }
    }

    private void OnGalleryTilePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        // A click on a keyboard-focused button can keep the same Avalonia focus target.
        if (ReferenceEquals(sender, _keyboardGalleryTile))
        {
            SetKeyboardGalleryTile(null);
        }
    }

    private void RefreshGalleryMotionTarget()
    {
        ThemeSwatch? target = null;
        if (AppearancePage.IsVisible)
        {
            foreach (var (button, _, preview) in _swatches)
            {
                if (!button.IsEffectivelyVisible || !button.IsEffectivelyEnabled)
                {
                    continue;
                }
                if (button.IsPointerOver)
                {
                    target = preview;
                    break;
                }
                if (button == _keyboardGalleryTile)
                {
                    target = preview;
                }
            }
        }

        if (_animatedGalleryPreview != target)
        {
            PauseGalleryPreview();
            _animatedGalleryPreview = target;
        }
    }

    private void AnimateGalleryPreview(double seconds) => _animatedGalleryPreview?.AdvanceMotion(seconds);

    private void PauseGalleryPreview() => _animatedGalleryPreview?.PauseMotion();
}
