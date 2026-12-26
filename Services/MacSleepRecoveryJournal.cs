using System.Runtime.InteropServices;

namespace AmphetamineNet.Services;

internal enum MacSleepRecoveryStatus
{
    None, DecisionRequired, Interrupted, Unavailable
}

internal interface IPendingLidRestore
{
    bool HasPendingClosedLidRestore { get; }
}

internal enum MacSleepRecoveryEntry
{
    None, Prepared, Settled, LeftUnchanged, Invalid
}

internal interface IMacSleepRecoveryJournal
{
    MacSleepRecoveryEntry Read();
    void Save(MacSleepRecoveryEntry entry);
    void Remove();
}

internal sealed class MacSleepRecoveryJournal(string path) : IMacSleepRecoveryJournal
{
    public MacSleepRecoveryJournal() : this(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "AmphetamineNet", "mac-sleep-recovery"))
    {
    }

    public MacSleepRecoveryEntry Read()
    {
        try
        {
            if ((File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
            {
                return MacSleepRecoveryEntry.Invalid;
            }

            using var stream = File.OpenRead(path);
            Span<byte> data = stackalloc byte[32];
            var read = stream.ReadAtLeast(data, data.Length, throwOnEndOfStream: false);
            var contents = data[..read];
            if (contents.SequenceEqual("v1:prepared\n"u8))
            {
                return MacSleepRecoveryEntry.Prepared;
            }
            if (contents.SequenceEqual("v1:settled\n"u8))
            {
                return MacSleepRecoveryEntry.Settled;
            }
            if (contents.SequenceEqual("v1:left-unchanged\n"u8))
            {
                return MacSleepRecoveryEntry.LeftUnchanged;
            }

            return MacSleepRecoveryEntry.Invalid;
        }
        catch (FileNotFoundException)
        {
            return MacSleepRecoveryEntry.None;
        }
        catch (DirectoryNotFoundException)
        {
            return MacSleepRecoveryEntry.None;
        }
    }

    public void Save(MacSleepRecoveryEntry entry)
    {
        ReadOnlySpan<byte> contents = entry switch
        {
            MacSleepRecoveryEntry.Prepared => "v1:prepared\n"u8,
            MacSleepRecoveryEntry.Settled => "v1:settled\n"u8,
            MacSleepRecoveryEntry.LeftUnchanged => "v1:left-unchanged\n"u8,
            _ => throw new ArgumentOutOfRangeException(nameof(entry)),
        };
        var directory = Path.GetDirectoryName(path)!;
        var directoryExisted = Directory.Exists(directory);
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, $".mac-sleep-recovery-{Guid.NewGuid():N}");
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }
            using (var stream = new FileStream(temporary, options))
            {
                stream.Write(contents);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporary, path, overwrite: true);
            if (OperatingSystem.IsMacOS())
            {
                FlushDirectory(directory);
                if (!directoryExisted && Path.GetDirectoryName(directory) is { } parent)
                {
                    FlushDirectory(parent);
                }
            }
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    public void Remove() => File.Delete(path);

    private static void FlushDirectory(string directory)
    {
        // Persist the renamed entry before the service can hand off to pmset.
        var descriptor = OpenDirectory(directory, 0);
        if (descriptor < 0)
        {
            throw new IOException("Could not open the macOS recovery directory for synchronization.");
        }

        try
        {
            if (SyncDirectory(descriptor) != 0)
            {
                throw new IOException("Could not synchronize the macOS recovery directory.");
            }
        }
        finally
        {
            CloseDirectory(descriptor);
        }
    }

    [DllImport("/usr/lib/libSystem.B.dylib", EntryPoint = "open")]
    private static extern int OpenDirectory(string directory, int flags);

    [DllImport("/usr/lib/libSystem.B.dylib", EntryPoint = "fsync")]
    private static extern int SyncDirectory(int descriptor);

    [DllImport("/usr/lib/libSystem.B.dylib", EntryPoint = "close")]
    private static extern int CloseDirectory(int descriptor);
}
