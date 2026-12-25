using System.Text.Json.Serialization;

namespace AmphetamineNet.Services;

internal sealed record SessionProfile(string Name, int Minutes, bool Display, bool Lid, bool OnlyOnMains)
{
    internal const int MaximumMinutes = 1440;

    // Keep an omitted duration invalid so only an explicit zero starts an indefinite session.
    [JsonConstructor]
    private SessionProfile(string name, bool display, bool lid, bool onlyOnMains, int minutes = -1)
        : this(name, minutes, display, lid, onlyOnMains) { }

    [JsonIgnore]
    public bool IsValid => !string.IsNullOrWhiteSpace(Name) && Minutes is >= 0 and <= MaximumMinutes;

    internal static SessionProfile[] Defaults() =>
    [
        new(Localization.T("profile.presentation"), 60, Display: true, Lid: false, OnlyOnMains: false),
        new(Localization.T("profile.work"), 120, Display: false, Lid: false, OnlyOnMains: false),
        new(Localization.T("profile.download"), 0, Display: false, Lid: false, OnlyOnMains: false),
        new(Localization.T("profile.overnight"), 480, Display: false, Lid: false, OnlyOnMains: true),
    ];
}
