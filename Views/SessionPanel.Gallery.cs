using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace AmphetamineNet.Views;

internal sealed partial class SessionPanel
{
    private Button? _keyboardGalleryTile;
    private Button? _pointerGalleryTile;
    private ThemeSwatch? _animatedGalleryPreview;
    private readonly DispatcherTimer _galleryDwell = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private Button? _previewTile;
    private string? _previewTheme;

    private string DisplayTheme => _previewTheme ?? _main.Theme;
    private bool CanPreviewGallery => IsVisible && WindowState != WindowState.Minimized &&
        AppearancePage.IsVisible && ThemeGallery.IsEffectivelyVisible;

    private void InitializeGalleryMotion()
    {
        _galleryDwell.Tick += (_, _) =>
        {
            _galleryDwell.Stop();
            if (CanPreviewGallery &&
                _previewTile is { Tag: string theme, IsEffectivelyVisible: true, IsEffectivelyEnabled: true })
            {
                DisplayGalleryPreview(theme, animate: true);
            }
            else
            {
                DisplayGalleryPreview(null, animate: true);
            }
        };
        ThemeChoices.PointerExited += (_, _) =>
        {
            // The pointer can leave the grid via a gutter, with no tile exit left to deliver.
            if (_previewTile is null && _previewTheme is not null)
            {
                _galleryDwell.Stop();
                DisplayGalleryPreview(null, animate: true);
            }
        };
        AppearancePage.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty && !AppearancePage.IsVisible)
            {
                CancelGalleryPreview();
            }
        };
    }

    private void ObserveGalleryTile(Button button)
    {
        // A rebind or reopening can put a tile under a stationary pointer.
        button.AddHandler(PointerMovedEvent, OnGalleryTilePointerMoved, RoutingStrategies.Tunnel);
        button.PointerExited += OnGalleryTilePointerExited;
        button.GotFocus += OnGalleryTileGotFocus;
        button.LostFocus += OnGalleryTileLostFocus;
        button.AddHandler(PointerPressedEvent, OnGalleryTilePointerPressed, RoutingStrategies.Tunnel);
    }

    private void OnGalleryTileGotFocus(object? sender, FocusChangedEventArgs e)
    {
        if (sender is Button tile && ReferenceEquals(e.Source, tile) &&
            e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional)
        {
            SetKeyboardGalleryTile(tile);
        }
    }

    private void SetKeyboardGalleryTile(Button? tile)
    {
        _keyboardGalleryTile = tile;
        RefreshGalleryTarget();
    }

    private void OnGalleryTileLostFocus(object? sender, FocusChangedEventArgs e)
    {
        if (ReferenceEquals(sender, _keyboardGalleryTile) && ReferenceEquals(e.Source, sender))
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

    private void OnGalleryTilePointerMoved(object? sender, PointerEventArgs e)
    {
        if (sender is Button { IsPointerOver: true } tile && tile != _pointerGalleryTile && CanPreviewGallery &&
            e.Pointer.Type is PointerType.Mouse or PointerType.Pen)
        {
            _pointerGalleryTile = tile;
            RefreshGalleryTarget();
        }
    }

    private void OnGalleryTilePointerExited(object? sender, PointerEventArgs e)
    {
        if (ReferenceEquals(sender, _pointerGalleryTile))
        {
            _pointerGalleryTile = null;
            // Exit runs before the next tile receives its move. Give the pointer
            // a short bridge across the gutters, only inside this page's grid.
            var crossing = _previewTheme is not null && CanPreviewGallery &&
                new Rect(ThemeChoices.Bounds.Size).Contains(e.GetPosition(ThemeChoices));
            RefreshGalleryTarget(crossing);
        }
    }

    private void RefreshGalleryTarget(bool crossing = false)
    {
        var tile = CanPreviewGallery ? Eligible(_pointerGalleryTile) ?? Eligible(_keyboardGalleryTile) : null;
        if (_previewTile == tile)
        {
            return;
        }
        ResetGalleryPreviewTarget();
        _previewTile = tile;
        if (tile is { Tag: string theme })
        {
            _animatedGalleryPreview = _swatches.FirstOrDefault(choice => choice.Button == tile).Preview;
            if (theme != _main.Theme)
            {
                // Keep the same dwell on every tile, but move directly between
                // scenes without flashing the saved palette between them.
                _galleryDwell.Start();
                if (_previewTheme is not null && _pointerGalleryTile != null)
                {
                    return;
                }
            }
        }
        else if (crossing)
        {
            _galleryDwell.Start();
            return;
        }
        DisplayGalleryPreview(null, animate: true);

        static Button? Eligible(Button? button) =>
            button is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } ? button : null;
    }

    private void CancelGalleryPreview()
    {
        _keyboardGalleryTile = null;
        _pointerGalleryTile = null;
        ResetGalleryPreviewTarget();
        // A snapshot of the previous tab must never cover the new controls.
        if (OutgoingTheme.IsVisible)
        {
            FinishTransition();
            UpdateClock();
        }
        DisplayGalleryPreview(null);
    }

    private void ResetGalleryPreviewTarget()
    {
        _galleryDwell.Stop();
        _previewTile = null;
        PauseGalleryPreview();
        _animatedGalleryPreview = null;
    }

    private void DisplayGalleryPreview(string? theme, bool animate = false)
    {
        if (_previewTheme == theme)
        {
            return;
        }
        if (animate && _main.MotionEnabled && CanPreviewGallery)
        {
            CapturePalette(preview: true, reversing: theme is null);
        }
        _previewTheme = theme;
        PanelTheme.Apply(this, DisplayTheme, _main.MotionEnabled);
        UpdateSky();
        RefreshProgress();
    }

    private void AnimateGalleryPreview(double seconds) => _animatedGalleryPreview?.AdvanceMotion(seconds);

    private void PauseGalleryPreview() => _animatedGalleryPreview?.PauseMotion();
}
