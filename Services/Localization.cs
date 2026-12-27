using System.Globalization;

namespace AmphetamineNet.Services;

/// <summary>
/// Provides localized tray UI strings
/// </summary>
public static class Localization
{
    /// <summary>
    /// Default language code
    /// </summary>
    public const string DefaultLanguage = "en";

    /// <summary>
    /// Describes a supported UI language
    /// </summary>
    /// <param name="Code">BCP-47 language code</param>
    /// <param name="NativeName">Language name in its native script</param>
    public sealed record LanguageInfo(string Code, string NativeName);

    /// <summary>
    /// Supported UI languages
    /// </summary>
    /// <value>Read-only list of language descriptors</value>
    public static IReadOnlyList<LanguageInfo> Languages { get; } =
    [
        new("en", "English"),
        new("zh-Hans", "简体中文"),
        new("zh-Hant", "繁體中文"),
        new("es", "Español"),
        new("hi", "हिन्दी"),
        new("ar", "العربية"),
        new("pt", "Português"),
        new("bn", "বাংলা"),
        new("ru", "Русский"),
        new("ja", "日本語"),
        new("de", "Deutsch"),
        new("fr", "Français"),
        new("ko", "한국어"),
        new("it", "Italiano"),
        new("tr", "Türkçe"),
        new("pl", "Polski"),
        new("uk", "Українська"),
        new("nl", "Nederlands"),
        new("vi", "Tiếng Việt"),
        new("th", "ไทย"),
        new("id", "Bahasa Indonesia"),
        new("sv", "Svenska"),
        new("cs", "Čeština"),
        new("ro", "Română"),
        new("el", "Ελληνικά"),
        new("hu", "Magyar"),
        new("fi", "Suomi"),
        new("da", "Dansk"),
        new("nb", "Norsk"),
        new("he", "עברית"),
    ];

    /// <summary>
    /// Only the active catalog is held in memory.
    /// </summary>
    private static IReadOnlyDictionary<string, string> _strings = ReadLocale(DefaultLanguage);

    /// <summary>
    /// Currently active UI language code
    /// </summary>
    /// <value>Active BCP-47 language code</value>
    public static string CurrentLanguage { get; private set; } = DefaultLanguage;

    /// <summary>
    /// Raised when the UI language changes
    /// </summary>
    public static event EventHandler? LanguageChanged;

    /// <summary>
    /// Applies a UI language and raises LanguageChanged
    /// </summary>
    /// <param name="code">Language code to activate</param>
    public static void SetLanguage(string? code)
    {
        var normalized = Normalize(code);
        if (normalized == CurrentLanguage)
        {
            return;
        }

        _strings = ReadLocale(normalized);
        CurrentLanguage = normalized;
        try
        {
            var culture = CultureInfo.GetCultureInfo(normalized);
            CultureInfo.CurrentUICulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
        }
        catch (CultureNotFoundException)
        {
            // Keep dictionary lookup working even if culture is unknown to the OS.
        }

        LanguageChanged?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>
    /// Maps a language code to a supported value
    /// </summary>
    /// <param name="code">Raw language code</param>
    /// <returns>Supported language code</returns>
    public static string Normalize(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return DefaultLanguage;

        var match = Languages.FirstOrDefault(l =>
            l.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
        if (match is not null)
            return match.Code;

        var prefix = code.Split('-', '_')[0];
        match = Languages.FirstOrDefault(l =>
            l.Code.Equals(prefix, StringComparison.OrdinalIgnoreCase) ||
            l.Code.StartsWith(prefix + "-", StringComparison.OrdinalIgnoreCase));
        return match?.Code ?? DefaultLanguage;
    }

    /// <summary>
    /// Resolves a localized string by key
    /// </summary>
    /// <param name="key">Localization key</param>
    /// <returns>Localized string</returns>
    public static string T(string key) => _strings[key];

    /// <summary>
    /// Formats a duration for the tray menu
    /// </summary>
    /// <param name="minutes">Duration in minutes</param>
    /// <returns>Localized duration label</returns>
    public static string FormatDuration(int minutes) => minutes switch
    {
        0 => T("duration.indefinitely"),
        5 => T("duration.5m"),
        15 => T("duration.15m"),
        30 => T("duration.30m"),
        60 => T("duration.1h"),
        120 => T("duration.2h"),
        300 => T("duration.5h"),
        480 => T("duration.8h"),
        _ => string.Format(T("duration.custom_named"), minutes),
    };

    /// <summary>
    /// Formats remaining session time as a countdown
    /// </summary>
    /// <param name="remaining">Remaining time</param>
    /// <returns>Countdown text</returns>
    public static string FormatRemaining(TimeSpan remaining)
    {
        if (remaining < TimeSpan.Zero)
            remaining = TimeSpan.Zero;

        var totalSeconds = (int)Math.Ceiling(remaining.TotalSeconds);
        var h = totalSeconds / 3600;
        var m = (totalSeconds % 3600) / 60;
        var s = totalSeconds % 60;
        return h > 0 ? $"{h}:{m:D2}:{s:D2}" : $"{m}:{s:D2}";
    }

    /// <summary>Reads one complete, embedded UTF-8 catalog. Missing and duplicate keys are build defects.</summary>
    internal static IReadOnlyDictionary<string, string> ReadLocale(string code)
    {
        var name = $"AmphetamineNet.Locales.{code}.txt";
        using var stream = typeof(Localization).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidDataException($"Missing UI catalog {code}.");
        using var reader = new StreamReader(stream, new System.Text.UTF8Encoding(false, true));
        var entries = new Dictionary<string, string>(300, StringComparer.Ordinal);
        while (reader.ReadLine() is { } line)
        {
            var split = line.IndexOf('=');
            if (split <= 0 || split == line.Length - 1 || !entries.TryAdd(line[..split], line[(split + 1)..]))
            {
                throw new InvalidDataException($"Invalid or duplicate UI entry in {code} at line {entries.Count + 1}.");
            }
        }

        return entries;
    }
}
