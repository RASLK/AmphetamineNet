namespace AmphetamineNet.Services;

/// <summary>Stable settings keys stay independent of translated names and Avalonia types.</summary>
internal static class Appearance
{
    internal static readonly string[] Themes =
    [
        "system", "light", "dark", "sunset", "forest", "newyear", "glass",
        "aurora", "ocean", "sakura", "dunes", "cosmos", "city",
        "rain", "koi", "vinyl", "rail", "balloon", "ink",
    ];

    internal static string Normalize(string? key) => key is not null && Themes.Contains(key) ? key : "system";
}
