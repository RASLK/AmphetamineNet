using System.Runtime.Versioning;
using Microsoft.Win32;

namespace AmphetamineNet.Services;

internal sealed partial class LoginStartup
{
    private const string WindowsRunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string WindowsExecutable = AppName + ".exe";

    [SupportedOSPlatform("windows")]
    private static IRegistration? CreateWindowsRegistration(string? executable)
    {
        return executable is not null && Path.IsPathFullyQualified(executable) && WindowsCommand(executable) is { } command
            ? new WindowsRegistration(command) : null;
    }

    internal static string? WindowsCommand(string executable)
    {
        // A Run value contains a Windows command line, never a cmd.exe expression.
        var name = executable[(executable.LastIndexOfAny(['\\', '/']) + 1)..];
        return name.Equals(WindowsExecutable, StringComparison.OrdinalIgnoreCase) && !executable.Contains('"') && executable.Length <= 258
            ? $"\"{executable}\"" : null;
    }

    [SupportedOSPlatform("windows")]
    private sealed class WindowsRegistration(string command) : IRegistration
    {
        public bool IsEnabled()
        {
            using var run = Registry.CurrentUser.OpenSubKey(WindowsRunPath);
            return Read(run) == FileState.Enabled;
        }

        public void SetEnabled(bool enabled)
        {
            using var run = Registry.CurrentUser.OpenSubKey(WindowsRunPath, writable: true);
            var state = Read(run);
            if (!enabled)
            {
                if (state is FileState.Disabled or FileState.Enabled)
                {
                    run!.DeleteValue(AppId, throwOnMissingValue: false);
                }

                return;
            }

            if (state == FileState.Enabled)
            {
                return;
            }

            if (state == FileState.Foreign)
            {
                throw new IOException("Another login startup entry already uses this registry value name.");
            }

            if (run is not null)
            {
                run.SetValue(AppId, command, RegistryValueKind.String);
                return;
            }

            using var created = Registry.CurrentUser.CreateSubKey(WindowsRunPath);
            if (Read(created) != FileState.Missing)
            {
                throw new IOException("The login startup registry value changed while being updated.");
            }

            created.SetValue(AppId, command, RegistryValueKind.String);
        }

        private FileState Read(RegistryKey? run)
        {
            var value = run?.GetValue(AppId, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (value is null)
            {
                return FileState.Missing;
            }

            if (run!.GetValueKind(AppId) != RegistryValueKind.String || value is not string text ||
                text.Length < 3 || text[0] != '"' || text[^1] != '"')
            {
                return FileState.Foreign;
            }

            var executable = text[1..^1];
            if (!Path.IsPathFullyQualified(executable) || WindowsCommand(executable) != text)
            {
                return FileState.Foreign;
            }

            return text.Equals(command, StringComparison.OrdinalIgnoreCase) ? FileState.Enabled : FileState.Disabled;
        }
    }
}
