using AmphetamineNet.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace AmphetamineNet.Views;

/// <summary>Show the actual panel artwork in the palette being considered, independently of the current selection.</summary>
internal sealed class ThemeSwatch : Border
{
    private readonly ThemeVariantScope _scope = new();
    private readonly Image _icon;
    private readonly Viewbox _viewport = new() { Stretch = Stretch.Fill, Classes = { "theme-scene" } };
    private Landscape? _landscape;
    private readonly WinterScene _headerWinter;
    private WinterScene? _winter;
    private TrayFrame? _frame;
    private string? _sceneKey;
    private double? _lastClockSeconds;

    internal double PhaseSeconds { get; private set; }

    internal ThemeSwatch(bool system, WinterScene headerWinter)
    {
        _headerWinter = headerWinter;
        Height = system ? 29 : 42;
        Width = system ? 55 : double.NaN;
        ClipToBounds = true;
        CornerRadius = new CornerRadius(6);
        // The illustration fills the tile. The glyph stays square over the open sky on its left.
        var glyphSize = system ? 15 : 21;
        _icon = new Image
        {
            Width = glyphSize,
            Height = glyphSize,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = system ? new Thickness(5, 3, 0, 0) : new Thickness(9, 4, 0, 0),
        };
        _scope.Child = new Grid
        {
            Children = { _viewport, _icon },
        };
        Child = _scope;
    }

    internal void Update(string theme, TrayFrame basis, Func<string?, Bitmap?>? nativePreview)
    {
        var key = theme == "system" ? TrayAnimator.SystemTheme : theme;
        var frame = basis with { Theme = key };
        if (_frame == frame)
        {
            return;
        }
        _scope.RequestedThemeVariant = PanelTheme.Variant(key);
        if (_scope.TryFindResource("SkyMiddle", _scope.RequestedThemeVariant, out var value) && value is Color color)
        {
            Background = new SolidColorBrush(color);
        }
        double? remaining = frame.Visual.Mark == TrayMark.Timed ? (double)frame.Level / TrayFrame.Steps : null;
        if (key == "newyear")
        {
            _winter ??= _headerWinter.CreatePreview();
            _winter.IsAwake = frame.Running;
            _winter.Progress = remaining;
            _viewport.Child = _winter;
        }
        else
        {
            _landscape ??= new Landscape();
            _landscape.SetAwake(frame.Running);
            _landscape.SetScene(key, remaining);
            _viewport.Child = _landscape;
        }
        if (_sceneKey != key)
        {
            _sceneKey = key;
            PhaseSeconds = 0;
            PauseMotion();
            DrawMotion();
        }
        ClearImage();
        _icon.Source = nativePreview?.Invoke(key) ?? TrayIconPainter.Preview(frame);
        _frame = frame;
    }

    internal void AdvanceMotion(double clockSeconds)
    {
        // The first tick after focus or hover resumes from the visible phase.
        if (_lastClockSeconds is double previous && clockSeconds > previous)
        {
            PhaseSeconds += clockSeconds - previous;
            DrawMotion();
        }
        _lastClockSeconds = clockSeconds;
    }

    internal void PauseMotion() => _lastClockSeconds = null;

    private void DrawMotion()
    {
        if (_viewport.Child is WinterScene winter)
        {
            winter.TimeSeconds = PhaseSeconds;
        }
        else if (_viewport.Child is Landscape landscape)
        {
            landscape.Animate(PhaseSeconds);
        }
    }

    internal void ClearImage()
    {
        var prior = _icon.Source as Bitmap;
        _icon.Source = null;
        _frame = null;
        prior?.Dispose();
    }
}
