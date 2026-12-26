using System.Text;

namespace AmphetamineNet.Services;

internal sealed partial class LoginStartup
{
    private const string DesktopOwnerKey = "X-AmphetamineNet-Owner";

    internal static LoginStartup ForLinux(string home, string? configHome, string? executable)
        => new(CreateLinuxRegistration(home, configHome, executable));

    private static IRegistration? CreateLinuxRegistration(string home, string? configHome, string? executable)
    {
        if (executable is null || !Path.IsPathFullyQualified(executable) || Path.GetFileName(executable) != AppName)
        {
            return null;
        }

        if (configHome is null || !Path.IsPathFullyQualified(configHome))
        {
            if (!Path.IsPathFullyQualified(home))
            {
                return null;
            }

            configHome = Path.Combine(home, ".config");
        }

        var path = Path.Combine(configHome, "autostart", $"{AppId}.desktop");
        var command = LinuxCommand(executable);
        var content = $"""
            [Desktop Entry]
            Type=Application
            Name={AppName}
            Exec={command}
            Terminal=false
            {DesktopOwnerKey}={AppId}

            """;
        return new FileRegistration(path, content, entry => InspectDesktopEntry(entry, command));
    }

    private static FileState InspectDesktopEntry(string content, string command)
    {
        using var reader = new StringReader(content);
        var desktopEntry = false;
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        while (reader.ReadLine() is { } line)
        {
            if (line.StartsWith('['))
            {
                desktopEntry = line == "[Desktop Entry]";
            }
            else if (desktopEntry && !line.StartsWith('#') && line.IndexOf('=') is var separator && separator > 0)
            {
                if (!values.TryAdd(line[..separator].TrimEnd(), line[(separator + 1)..].Trim()))
                {
                    return FileState.Foreign;
                }
            }
        }

        if (values.GetValueOrDefault(DesktopOwnerKey) != AppId)
        {
            return FileState.Foreign;
        }

        return values.GetValueOrDefault("Type") == "Application" && values.GetValueOrDefault("Exec") == command &&
            values.GetValueOrDefault("Hidden") != "true" && values.GetValueOrDefault("X-GNOME-Autostart-enabled") != "false"
            ? FileState.Enabled : FileState.Disabled;
    }

    private static string LinuxCommand(string executable)
    {
        if (executable.All(character => character is >= ' ' and <= '~' and not ('%' or '=' or '\\')))
        {
            return QuoteDesktopArgument(executable);
        }

        // Encode path data whose escaping differs between desktop parsers. Base64 keeps the shell
        // argument ASCII and avoids percent field codes and a second unescape of literal backslashes.
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(executable));
        return $"/bin/sh -c {QuoteDesktopArgument($"exec \"$(printf '{encoded}' | base64 -d)\"")}";
    }

    private static string QuoteDesktopArgument(string value)
    {
        var quoted = value.Replace("\"", "\\\"").Replace("`", "\\`").Replace("$", "\\$");
        var escaped = quoted.Replace("\\", "\\\\");
        return $"\"{escaped}\"";
    }
}
