using System.Text.Json;
using System.Text.Json.Serialization;

namespace AmphetamineNet.Services;

/// <summary>
/// Persisted user preferences for AmphetamineNet
/// </summary>
public sealed class AppSettings
{
    private string? _settingsPath;
    private int? _durationMinutes;

    public AppSettings() { }

    internal AppSettings(string settingsPath) => _settingsPath = settingsPath;

    [JsonIgnore]
    internal bool LoadFailed { get; private set; }

    /// <summary>
    /// Keeps the Mac awake with the lid closed
    /// </summary>
    /// <value>True when closed-lid keep-awake is enabled</value>
    public bool AllowClosedLid { get; set; }

    /// <summary>
    /// Prevents the display from sleeping
    /// </summary>
    /// <value>True when display sleep is blocked</value>
    public bool PreventDisplaySleep { get; set; } = false;

    /// <summary>
    /// Starts a keep-awake session on launch
    /// </summary>
    /// <value>True when a session should start automatically</value>
    public bool StartWithSession { get; set; } = false;

    /// <summary>
    /// Last selected session duration in minutes
    /// </summary>
    /// <value>Duration in minutes, or zero for indefinite</value>
    public int DurationMinutes
    {
        get => _durationMinutes ?? 0;
        set => _durationMinutes = value;
    }

    /// <summary>
    /// Remembered custom timer duration
    /// </summary>
    /// <value>Custom duration in minutes, if any</value>
    public int? CustomDurationMinutes { get; set; }

    /// <summary>
    /// Selected UI language code
    /// </summary>
    /// <value>BCP-47 language code</value>
    public string Language { get; set; } = Localization.DefaultLanguage;

    /// <summary>Stable theme key. Older files follow the operating system.</summary>
    public string Theme { get; set; } = "system";

    // Theme remains the last manual choice. The schedule never writes its current
    // phase to disk. Favorites are replaced as a unit for pending save snapshots.
    public bool AutomaticTheme { get; set; }
    public string[]? FavoriteThemes { get; set; }
    public int ThemeIntensity { get; set; } = 1;
    public bool HapticsEnabled { get; set; }

    /// <summary>Allows optional motion in application windows, including the winter scene.</summary>
    public bool AnimationsEnabled { get; set; } = true;

    public bool OnlyOnMains { get; set; }
    public bool ShowTrayTimer { get; set; } = true;
    public bool GlobalShortcutsEnabled { get; set; }
    public bool EnableMcp { get; set; }
    public string QuickAction { get; set; } = "menu";

    // Replace the entire array on edit. Queued settings snapshots retain the old array.
    [JsonInclude]
    internal SessionProfile[]? Profiles { get; set; }

    /// <summary>
    /// Launches without showing a main window
    /// </summary>
    /// <value>True when the app should start minimized</value>
    public bool LaunchMinimized { get; set; } = false;

    /// <summary>
    /// Path to the settings JSON file
    /// </summary>
    /// <value>Path to the settings JSON file</value>
    private static string SettingsPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "AmphetamineNet",
            "settings.json");

    /// <summary>
    /// JSON serializer options for settings
    /// </summary>
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// Loads settings from disk or returns defaults
    /// </summary>
    /// <returns>Loaded settings instance</returns>
    public static AppSettings Load() => Load(SettingsPath);

    internal static AppSettings Load(string path)
    {
        try
        {
            var json = File.ReadAllText(path);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? throw new JsonException();
            settings._settingsPath = path;
            if (settings.Profiles is { } profiles && profiles.Any(p => p is not { IsValid: true }))
            {
                settings.Profiles = profiles.Where(p => p is { IsValid: true }).ToArray();
                settings.LoadFailed = true;
            }
            if (settings.StartWithSession && settings._durationMinutes is null)
            {
                // A missing value is not a request for an indefinite automatic session.
                settings.StartWithSession = false;
                settings.LoadFailed = true;
            }
            return settings;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return new AppSettings(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new AppSettings(path) { LoadFailed = true };
        }
    }

    internal AppSettings Snapshot() => (AppSettings)MemberwiseClone();

    /// <summary>
    /// Writes the current settings to disk
    /// </summary>
    public void Save() => TrySave();

    /// <summary>Replace the previous document only after a complete file has been written.</summary>
    internal bool TrySave()
    {
        var path = _settingsPath ?? SettingsPath;
        var pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(pending, JsonSerializer.Serialize(this, JsonOptions));
            File.Move(pending, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            try
            {
                File.Delete(pending);
            }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
            {
                AppLog.Write("Temporary settings file cleanup failed.");
            }
            return false;
        }
    }
}
