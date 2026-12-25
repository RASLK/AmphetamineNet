using Avalonia.Controls;
using Avalonia.Styling;

namespace AmphetamineNet.Views;

/// <summary>Custom palettes inherit Fluent native control defaults from the nearest built-in variant.</summary>
internal static class PanelTheme
{
    public static ThemeVariant Sunset { get; } = new("Sunset", ThemeVariant.Light);
    public static ThemeVariant Forest { get; } = new("Forest", ThemeVariant.Dark);
    public static ThemeVariant NewYear { get; } = new("NewYear", ThemeVariant.Dark);
    public static ThemeVariant Glass { get; } = new("LiquidGlass", ThemeVariant.Light);

    public static ThemeVariant Aurora { get; } = new("Aurora", ThemeVariant.Dark);
    public static ThemeVariant Ocean { get; } = new("Ocean", ThemeVariant.Light);
    public static ThemeVariant Sakura { get; } = new("Sakura", ThemeVariant.Light);
    public static ThemeVariant Dunes { get; } = new("Dunes", ThemeVariant.Light);
    public static ThemeVariant Cosmos { get; } = new("Cosmos", ThemeVariant.Dark);
    public static ThemeVariant City { get; } = new("City", ThemeVariant.Dark);
    public static ThemeVariant Rain { get; } = new("Rain", ThemeVariant.Dark);
    public static ThemeVariant Koi { get; } = new("Koi", ThemeVariant.Light);
    public static ThemeVariant Vinyl { get; } = new("Vinyl", ThemeVariant.Dark);
    public static ThemeVariant Rail { get; } = new("Rail", ThemeVariant.Dark);
    public static ThemeVariant Balloon { get; } = new("Balloon", ThemeVariant.Light);
    public static ThemeVariant Ink { get; } = new("Ink", ThemeVariant.Light);

    internal static void Apply(Window window, string name, bool motion)
    {
        window.Classes.Set("glass", name == "glass");
        window.Classes.Set("motion", motion);
        window.Classes.Set("still", !motion);
        window.RequestedThemeVariant = Variant(name);
    }

    internal static ThemeVariant Variant(string name) => name switch
    {
        "light" => ThemeVariant.Light,
        "dark" => ThemeVariant.Dark,
        "sunset" => Sunset,
        "forest" => Forest,
        "newyear" => NewYear,
        "glass" => Glass,
        "aurora" => Aurora,
        "ocean" => Ocean,
        "sakura" => Sakura,
        "dunes" => Dunes,
        "cosmos" => Cosmos,
        "city" => City,
        "rain" => Rain,
        "koi" => Koi,
        "vinyl" => Vinyl,
        "rail" => Rail,
        "balloon" => Balloon,
        "ink" => Ink,
        _ => ThemeVariant.Default,
    };
}
