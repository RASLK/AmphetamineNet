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

    internal static readonly (int Hour, string Key)[] Schedule =
    [
        (6, "sakura"), (10, "forest"), (17, "sunset"), (21, "cosmos"),
    ];

    internal static (string Theme, TimeSpan Delay) At(DateTimeOffset local)
    {
        var theme = Schedule[^1].Key;
        var next = 24 + Schedule[0].Hour;
        foreach (var phase in Schedule)
        {
            if (local.Hour < phase.Hour)
            {
                next = phase.Hour;
                break;
            }
            theme = phase.Key;
        }
        // Local wall time can jump at DST, on wake or after travel. Recompute at
        // a boundary, and at most 15 minutes after an unobserved clock change.
        var delay = TimeSpan.FromHours(next) - local.TimeOfDay;
        return (theme, delay > TimeSpan.FromMinutes(15) ? TimeSpan.FromMinutes(15) : delay);
    }
}
