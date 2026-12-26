using Avalonia.Controls;

namespace AmphetamineNet.Views;

/// <summary>Artwork shared by the panel and the appearance picker. The caller owns its clock.</summary>
internal sealed partial class Landscape : Canvas
{
    internal const double AmbientPeriod = 36;
    private string? _theme;
    private double? _progress;
    private double _phase;
    private bool _awake;

    public Landscape()
    {
        InitializeComponent();
        SetScene("light", null);
    }

    internal void SetScene(string theme, double? progress)
    {
        if (progress is double value)
        {
            progress = double.IsFinite(value) ? Math.Clamp(value, 0, 1) : null;
        }
        if (_theme == theme && _progress == progress)
        {
            return;
        }
        if (_theme != theme)
        {
            _theme = theme;
            ThemeArt.SetTheme(theme);
            OriginalArt.IsVisible = !ThemeArt.IsVisible;
        }
        _progress = progress;
        UpdateFrame();
    }

    internal void Animate(double seconds)
    {
        var phase = seconds % AmbientPeriod * (Math.Tau / AmbientPeriod);
        if (_phase == phase)
        {
            return;
        }
        _phase = phase;
        UpdateFrame();
    }

    internal void SetAwake(bool awake)
    {
        if (_awake != awake)
        {
            _awake = awake;
            if (_theme == "forest")
            {
                UpdateFrame();
            }
        }
    }

    private void UpdateFrame()
    {
        if (ThemeArt.IsVisible)
        {
            ThemeArt.SetFrame(1 - _progress, _phase);
        }
        else
        {
            OriginalArt.SetFrame(_theme, 1 - _progress, _phase, _awake);
        }
    }
}
