namespace AmphetamineNet.Services;

internal sealed partial class LoginStartup
{
    private const string AppName = "AmphetamineNet";
    private const string AppId = "com.raslk.amphetaminenet";
    private static readonly Lock Gate = new();
    private readonly IRegistration? _registration;

    internal LoginStartup() : this(CreateRegistration())
    {
    }

    private LoginStartup(IRegistration? registration)
    {
        _registration = registration;
    }

    internal bool IsSupported => _registration is not null;

    internal bool IsEnabled()
    {
        lock (Gate)
        {
            return _registration?.IsEnabled() ?? false;
        }
    }

    internal void SetEnabled(bool enabled)
    {
        lock (Gate)
        {
            var registration = _registration ?? throw new PlatformNotSupportedException();
            registration.SetEnabled(enabled);
        }
    }

    private static IRegistration? CreateRegistration()
    {
        var executable = Environment.ProcessPath;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsMacOS() && executable is not null)
        {
            return CreateMacRegistration(home, ResolveMacExecutable(executable));
        }

        if (OperatingSystem.IsWindows())
        {
            return CreateWindowsRegistration(executable);
        }

        if (OperatingSystem.IsLinux())
        {
            return CreateLinuxRegistration(home, Environment.GetEnvironmentVariable("XDG_CONFIG_HOME"), executable);
        }

        return null;
    }

    private interface IRegistration
    {
        bool IsEnabled();
        void SetEnabled(bool enabled);
    }

    private enum FileState
    {
        Missing,
        Foreign,
        Disabled,
        Enabled,
    }

    private sealed class FileRegistration(string path, string content, Func<string, FileState> inspect) : IRegistration
    {
        public bool IsEnabled() => Read() == FileState.Enabled;

        public void SetEnabled(bool enabled)
        {
            var state = Read();
            if (!enabled)
            {
                if (state is FileState.Disabled or FileState.Enabled)
                {
                    File.Delete(path);
                }

                return;
            }

            if (state == FileState.Enabled)
            {
                return;
            }

            if (state == FileState.Foreign)
            {
                throw new IOException("Another login startup entry already uses this file name.");
            }

            var directory = Path.GetDirectoryName(path)!;
            Directory.CreateDirectory(directory);
            var temporary = Path.Combine(directory, $".{Guid.NewGuid():N}.tmp");
            using var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write);
            try
            {
                using (var writer = new StreamWriter(stream))
                {
                    writer.Write(content);
                }

                if (Read() != state)
                {
                    throw new IOException("The login startup entry changed while being updated.");
                }

                File.Move(temporary, path, overwrite: state == FileState.Disabled);
            }
            finally
            {
                stream.Dispose();
                File.Delete(temporary);
            }
        }

        private FileState Read()
        {
            try
            {
                var attributes = File.GetAttributes(path);
                if ((attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                {
                    return FileState.Foreign;
                }

                return inspect(File.ReadAllText(path));
            }
            catch (FileNotFoundException)
            {
                return FileState.Missing;
            }
            catch (DirectoryNotFoundException)
            {
                return FileState.Missing;
            }
        }
    }
}
