using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;

namespace AmphetamineNet;

/// <summary>Text shared by the native menu and the compact tray tooltip.</summary>
public sealed class TrayViewModel(MainViewModel main)
{
    public MainViewModel Main { get; } = main;

    public string SessionHeader
    {
        get
        {
            if (Main.HasAgentJobs)
            {
                var shared = Main.SharedProtection;
                return shared.Active ? $"{shared.Status} · {shared.Computer.Text}" : shared.Status;
            }
            if (Main.IsTimedSession)
            {
                return OperatingSystem.IsLinux() ? Main.StatusText : $"{Main.StatusText} · {Main.RemainingText}";
            }
            return Main.IsSessionActive && !Main.IsBusy && !Main.IsProcessSession
                ? $"{Main.StatusText} · {Localization.FormatDuration(0)}"
                : Main.StatusText;
        }
    }

    public string ToggleSessionHeader => Main.HasSession
        ? Localization.T(Main.HasAgentJobs ? "shared.stop" : "menu.stop")
        : $"{Localization.T("menu.start")} · {Localization.FormatDuration(Main.SelectedDurationMinutes)}";

    public string TrayToolTip => FormatToolTip(SessionHeader, Detail, Notice);

    internal string? Detail
    {
        get
        {
            if (Main.HasAgentJobs)
            {
                var shared = Main.SharedProtection;
                return shared.Active ? shared.Detail : null;
            }
            if (Main.HasSession)
            {
                return Main.IsTimedSession || Main.IsPaused || Main.IsProcessSession ||
                    Main.ProfileName is not null || Main.OnlyOnMains ? Main.DetailText : Main.ActiveOptionsText;
            }
            return Main.CanStart && !Main.CanRetry
                ? $"{Localization.T("panel.next")} · {Main.NextOptionsText}"
                : null;
        }
    }

    public string? Notice
    {
        get
        {
            if (!Main.HasAgentJobs)
            {
                return Main.ErrorText;
            }
            var notice = Main.HasSession ? $"{Main.PersonalTitle} · {Main.AgentSummary}" : Main.AgentSummary;
            return Main.ErrorText is { } error ? $"{error} · {notice}" : notice;
        }
    }

    internal static string FormatToolTip(string header, string? detail, string? notice)
    {
        var text = $"AmphetamineNet · {header}";
        if (!string.IsNullOrEmpty(detail))
        {
            text += $"\n{detail}";
        }
        if (!string.IsNullOrEmpty(notice))
        {
            text += $"\n{notice}";
        }
        // NOTIFYICONDATA.szTip holds 128 UTF-16 code units including its terminator.
        if (OperatingSystem.IsWindows() && text.Length > 127)
        {
            return text[..(char.IsHighSurrogate(text[125]) ? 125 : 126)] + "…";
        }
        return text;
    }
}
