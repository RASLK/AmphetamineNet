using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using AmphetamineNet.Native;
using Microsoft.Win32.SafeHandles;

namespace AmphetamineNet.Services;

internal sealed record ProcessChoice(int Id, string Name, long StartedUtcTicks)
{
    public bool IsAlive() => StartedUtcTicks > 0 && SessionSources.ReadProcessStart(Id) == StartedUtcTicks;
}

internal static class SessionSources
{
    private const string LinuxSupplies = "/sys/class/power_supply";
    private const string LinuxProcesses = "/proc";
    private const string IoKit = "/System/Library/Frameworks/IOKit.framework/IOKit";
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string LibProc = "/usr/lib/libproc.dylib";
    private static readonly Lazy<(long BootTicks, long TicksPerSecond)> LinuxClock = new(ReadLinuxClock);

    public static bool? IsOnMains()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                return GetSystemPowerStatus(out var status) ? DecodeWindowsPower(status.AcLineStatus) : null;
            }
            if (OperatingSystem.IsMacOS())
            {
                return ReadMacPower();
            }
            if (OperatingSystem.IsLinux())
            {
                return ReadLinuxPower(Directory.EnumerateDirectories(LinuxSupplies), ReadOptionalAttribute, ReadUsbRoles);
            }
        }
        catch (Exception ex) when (IsReadFailure(ex))
        {
        }

        return null;
    }

    internal static bool? DecodeWindowsPower(int status) => status switch { 0 => false, 1 => true, _ => null };

    internal static bool? DecodeMacPower(ReadOnlySpan<char> status) => status switch
    {
        "AC Power" => true,
        "Battery Power" or "UPS Power" => false,
        _ => null
    };

    private static bool? ReadMacPower()
    {
        nint snapshot = IOPSCopyPowerSourcesInfo();
        if (snapshot == 0)
        {
            return null;
        }

        try
        {
            nint source = IOPSGetProvidingPowerSourceType(snapshot);
            Span<byte> value = stackalloc byte[32];
            if (source == 0 || !CFStringGetCString(source, ref value[0], value.Length, IoKitNative.kCFStringEncodingUTF8))
            {
                return null;
            }

            int length = value.IndexOf((byte)0);
            if (length < 0)
            {
                return null;
            }

            Span<char> status = stackalloc char[32];
            int written = Encoding.UTF8.GetChars(value[..length], status);
            return DecodeMacPower(status[..written]);
        }
        finally
        {
            IoKitNative.CFRelease(snapshot);
        }
    }

    internal static bool? ReadLinuxPower(IEnumerable<string> supplies, Func<string, string, string?> read,
        Func<string, IEnumerable<string?>> readUsbRoles)
    {
        bool battery = false;
        bool offline = false;
        bool unknown = false;
        foreach (var supply in supplies)
        {
            try
            {
                if (read(supply, "scope") is "Device")
                {
                    continue;
                }

                string? type = read(supply, "type");
                bool usb = type?.StartsWith("USB", StringComparison.Ordinal) == true;
                if (type is "Battery")
                {
                    battery |= read(supply, "present") != "0";
                }
                else if (type is "Mains" or "Wireless" || usb)
                {
                    if (usb)
                    {
                        bool? isSink = IsUsbPowerSink(readUsbRoles(supply));
                        if (isSink != true)
                        {
                            unknown |= isSink is null;
                            continue;
                        }
                    }

                    switch (read(supply, "online"))
                    {
                        case "1" or "2": return true;
                        case "0": offline = true; break;
                        default: unknown = true; break;
                    }
                }
                else
                {
                    unknown = true;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                unknown = true;
            }
        }

        if (unknown || (battery && !offline))
        {
            return null;
        }

        // Desktop systems may have no system battery or reportable AC adapter.
        return !offline;
    }

    private static bool? IsUsbPowerSink(IEnumerable<string?> roles)
    {
        bool? isSink = null;
        foreach (var role in roles)
        {
            bool source = role?.Contains("[source]", StringComparison.Ordinal) == true;
            bool sink = role?.Contains("[sink]", StringComparison.Ordinal) == true;
            if (source == sink || (isSink.HasValue && isSink.Value != sink))
            {
                return null;
            }

            isSink = sink;
        }

        // A shared controller can expose multiple ports. Only use online when their roles agree.
        return isSink;
    }

    private static IEnumerable<string?> ReadUsbRoles(string supply)
    {
        string typeC = Path.Combine(supply, "device", "typec");
        if (!Directory.Exists(typeC))
        {
            yield break;
        }

        foreach (var port in Directory.EnumerateDirectories(typeC, "port*"))
        {
            if (int.TryParse(Path.GetFileName(port).AsSpan(4), NumberStyles.None, CultureInfo.InvariantCulture, out _))
            {
                yield return ReadOptionalAttribute(port, "power_role");
            }
        }
    }

    private static string? ReadOptionalAttribute(string supply, string attribute)
    {
        try
        {
            return File.ReadAllText(Path.Combine(supply, attribute)).Trim();
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    public static IReadOnlyList<ProcessChoice> GetProcesses(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var choices = new List<ProcessChoice>();
        try
        {
            if (OperatingSystem.IsWindows())
            {
                // Names come from the snapshot. Reject a PID reused since it was taken.
                long snapshotStart = DateTime.UtcNow.Ticks;
                var processes = Process.GetProcesses();
                try
                {
                    foreach (var process in processes)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (ReadWindowsProcessStart(process.Id) is { } started && started < snapshotStart)
                        {
                            AddChoice(choices, process.Id, process.ProcessName, started);
                        }
                    }
                }
                finally
                {
                    foreach (var process in processes)
                    {
                        process.Dispose();
                    }
                }
            }
            else if (OperatingSystem.IsMacOS())
            {
                int count = proc_listallpids(null, 0);
                if (count > 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var ids = new int[count + 32];
                    count = proc_listallpids(ids, ids.Length * sizeof(int));
                    for (int i = 0; i < Math.Min(count, ids.Length); i++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (ReadMacProcess(ids[i]) is { } choice)
                        {
                            AddChoice(choices, choice.Id, choice.Name, choice.StartedUtcTicks);
                        }
                    }
                }
            }
            else if (OperatingSystem.IsLinux() && ReadLinuxSnapshotStart() is { } snapshotStart)
            {
                foreach (var directory in Directory.EnumerateDirectories(LinuxProcesses))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (int.TryParse(Path.GetFileName(directory), NumberStyles.None, CultureInfo.InvariantCulture, out int id) &&
                        ReadLinuxProcess(id, snapshotStart) is { } choice)
                    {
                        AddChoice(choices, choice.Id, choice.Name, choice.StartedUtcTicks);
                    }
                }
            }
        }
        catch (Exception ex) when (IsReadFailure(ex))
        {
            // Availability and permissions vary by OS and process.
        }

        cancellationToken.ThrowIfCancellationRequested();
        var sorted = choices.OrderBy(choice => choice.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(choice => choice.Id).ToArray();
        cancellationToken.ThrowIfCancellationRequested();
        return sorted;
    }

    private static void AddChoice(List<ProcessChoice> choices, int id, string name, long started)
    {
        var nameSpan = name.AsSpan();
        nameSpan = nameSpan[(nameSpan.LastIndexOfAny('/', '\\') + 1)..];
        string displayName = string.Concat(nameSpan.ToString().Select(c => char.IsControl(c) ? ' ' : c)).Trim();
        if (displayName.Length > 0)
        {
            choices.Add(new ProcessChoice(id, displayName, started));
        }
    }

    internal static long? ReadProcessStart(int id)
    {
        if (id <= 0)
        {
            return null;
        }

        try
        {
            if (OperatingSystem.IsWindows())
            {
                return ReadWindowsProcessStart(id);
            }
            if (OperatingSystem.IsMacOS())
            {
                return ReadMacProcess(id)?.StartedUtcTicks;
            }
            if (OperatingSystem.IsLinux())
            {
                return ReadLinuxProcess(id)?.StartedUtcTicks;
            }
        }
        catch (Exception ex) when (IsReadFailure(ex))
        {
        }

        return null;
    }

    private static long? ReadWindowsProcessStart(int id)
    {
        if (id <= 0)
        {
            return null;
        }

        const uint queryLimitedInformation = 0x1000;
        const uint synchronize = 0x00100000;
        const uint stillRunning = 258; // WAIT_TIMEOUT with a zero-length wait
        using var handle = OpenProcess(queryLimitedInformation | synchronize, false, id);
        return !handle.IsInvalid && GetProcessTimes(handle, out var created, out _, out _, out _) &&
               WaitForSingleObject(handle, 0) == stillRunning ? DateTime.FromFileTimeUtc(created).Ticks : null;
    }

    private static ProcessChoice? ReadMacProcess(int id)
    {
        const int procPidTBsdInfo = 3;
        // struct proc_bsdinfo from <sys/proc_info.h>, 64-bit Darwin.
        var data = new byte[136];
        if (id <= 0 || proc_pidinfo(id, procPidTBsdInfo, 0, data, data.Length) != data.Length ||
            BitConverter.ToUInt32(data, 4) is < 2 or > 4) // SRUN, SSLEEP, SSTOP
        {
            return null;
        }

        string name = ReadName(data.AsSpan(64, 32));
        if (name.Length == 0)
        {
            name = ReadName(data.AsSpan(48, 16));
        }

        var started = DateTime.UnixEpoch.Ticks + BitConverter.ToInt64(data, 120) * TimeSpan.TicksPerSecond +
                      BitConverter.ToInt64(data, 128) * TimeSpan.TicksPerMicrosecond;
        return new ProcessChoice(id, name, started);
    }

    private static string ReadName(ReadOnlySpan<byte> name)
    {
        int end = name.IndexOf((byte)0);
        return Encoding.UTF8.GetString(end < 0 ? name : name[..end]);
    }

    private static ProcessChoice? ReadLinuxProcess(int id, long startedBefore = long.MaxValue)
    {
        try
        {
            var (bootTicks, ticksPerSecond) = LinuxClock.Value;
            if (ticksPerSecond <= 0 || bootTicks == 0)
            {
                return null;
            }

            var stat = File.ReadAllText(Path.Combine(LinuxProcesses, id.ToString(CultureInfo.InvariantCulture), "stat"));
            return ParseLinuxProcess(id, stat, bootTicks, ticksPerSecond, startedBefore);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static long? ReadLinuxSnapshotStart()
    {
        var (bootTicks, ticksPerSecond) = LinuxClock.Value;
        return ParseLinuxSnapshotStart(File.ReadAllText(Path.Combine(LinuxProcesses, "uptime")), bootTicks, ticksPerSecond);
    }

    internal static long? ParseLinuxSnapshotStart(ReadOnlySpan<char> uptime, long bootTicks, long ticksPerSecond)
    {
        int separator = uptime.IndexOf(' ');
        if (bootTicks == 0 || ticksPerSecond <= 0 || separator < 0 ||
            !decimal.TryParse(uptime[..separator], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal seconds))
        {
            return null;
        }

        // PID allocation precedes the kernel's start-time sample. A process seen after its
        // start tick cannot later be replaced by a process that started in that same tick.
        decimal startTicks = decimal.Floor(seconds * ticksPerSecond);
        return bootTicks + (long)(startTicks * TimeSpan.TicksPerSecond / ticksPerSecond);
    }

    internal static ProcessChoice? ParseLinuxProcess(int id, ReadOnlySpan<char> stat, long bootTicks,
        long ticksPerSecond, long startedBefore = long.MaxValue)
    {
        int start = stat.IndexOf('(');
        int end = stat.LastIndexOf(')');
        if (start <= 0 || start >= end || ticksPerSecond <= 0)
        {
            return null;
        }

        // /proc/PID/stat: comm ends at the final ')'. Field 3 is state, field 22 is starttime.
        var fields = stat[(end + 1)..].Trim();
        Span<Range> ranges = stackalloc Range[21];
        if (fields.Split(ranges, ' ', StringSplitOptions.RemoveEmptyEntries) < 20 ||
            fields[ranges[0]] is "Z" or "X" or "x" ||
            !ulong.TryParse(fields[ranges[19]], NumberStyles.None, CultureInfo.InvariantCulture, out ulong startTicks))
        {
            return null;
        }

        decimal utcTicks = bootTicks + (decimal)startTicks * TimeSpan.TicksPerSecond / ticksPerSecond;
        return utcTicks > 0 && utcTicks <= DateTime.MaxValue.Ticks && (long)utcTicks < startedBefore
            ? new ProcessChoice(id, stat[(start + 1)..end].ToString(), (long)utcTicks) : null;
    }

    private static (long, long) ReadLinuxClock()
    {
        const int clockTicks = 2; // _SC_CLK_TCK on Linux libc
        long ticksPerSecond = sysconf(clockTicks);
        foreach (var line in File.ReadLines(Path.Combine(LinuxProcesses, "stat")))
        {
            if (line.StartsWith("btime ", StringComparison.Ordinal) &&
                long.TryParse(line.AsSpan(6), NumberStyles.None, CultureInfo.InvariantCulture, out long seconds))
            {
                return (DateTimeOffset.FromUnixTimeSeconds(seconds).Ticks, ticksPerSecond);
            }
        }

        return default;
    }

    private static bool IsReadFailure(Exception error) => error is IOException or UnauthorizedAccessException or
        Win32Exception or InvalidOperationException or ArgumentException or DllNotFoundException or EntryPointNotFoundException or OverflowException;

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte AcLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int id);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessTimes(SafeProcessHandle handle, out long created, out long exited,
        out long kernelTime, out long userTime);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern uint WaitForSingleObject(SafeProcessHandle handle, uint milliseconds);

    [DllImport(IoKit)]
    private static extern nint IOPSCopyPowerSourcesInfo();

    [DllImport(IoKit)]
    private static extern nint IOPSGetProvidingPowerSourceType(nint snapshot);

    [DllImport(CoreFoundation)]
    [return: MarshalAs(UnmanagedType.I1)]
    private static extern bool CFStringGetCString(nint value, ref byte buffer, nint size, uint encoding);

    [DllImport(LibProc)]
    private static extern int proc_listallpids([Out] int[]? buffer, int size);

    [DllImport(LibProc)]
    private static extern int proc_pidinfo(int id, int flavor, ulong argument, [Out] byte[] buffer, int size);

    [DllImport("libc")]
    private static extern nint sysconf(int name);
}
