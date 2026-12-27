using System.Diagnostics;
using System.Runtime.InteropServices;
using static AmphetamineNet.Native.IoKitNative;

namespace AmphetamineNet.Services;

internal readonly record struct MacSleepState(bool? Configured, bool? Effective)
{
    public bool SleepEnabled => Configured == false && Effective == false;
    public bool SleepDisabled => Configured == true && Effective == true;
    public bool IsKnown => Configured.HasValue && Effective.HasValue;
}

internal interface IMacPowerBackend
{
    bool IsSupported { get; }
    uint? TryCreateAssertion(string type);
    void ReleaseAssertion(uint id);
    bool? ReadLidClosed();
    MacSleepState ReadSleepState();
    MacSleepState ReadSleepState(bool expectedDisabled, CancellationToken cancellationToken);
    bool TrySetClamshellProtection(bool disable, CancellationToken cancellationToken);
    void CloseClamshellConnection();
    bool EnsurePowerProtect(bool allowAuthorization, Action? prepare, Action? finish, CancellationToken cancellationToken);
    bool TrySetSleepDisabled(bool disable, CancellationToken cancellationToken, Action? onStarted = null);
    void EnsureSleepCommandFinished();
}

internal sealed class MacPowerBackend : IMacPowerBackend
{
    private static readonly TimeSpan ReadBackTimeout = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan ReadBackInterval = TimeSpan.FromMilliseconds(50);
    private const string SleepDisabledKey = "SleepDisabled";
    private readonly PowerProtect _powerProtect = new();
    private uint _clamshellConnection;

    public bool IsSupported => OperatingSystem.IsMacOS();

    public uint? TryCreateAssertion(string type)
    {
        var typeRef = CreateString(type);
        var nameRef = CreateString($"AmphetamineNet {type}");
        try
        {
            if (typeRef == IntPtr.Zero || nameRef == IntPtr.Zero)
            {
                return null;
            }

            var result = IOPMAssertionCreateWithName(typeRef, kIOPMAssertionLevelOn, nameRef, out var id);
            return result == kIOReturnSuccess && id != 0 ? id : null;
        }
        finally
        {
            ReleaseCf(typeRef);
            ReleaseCf(nameRef);
        }
    }

    public void ReleaseAssertion(uint id)
    {
        if (IOPMAssertionRelease(id) != kIOReturnSuccess)
        {
            throw new InvalidOperationException("Could not release a macOS power assertion.");
        }
    }

    // IOPM.h documents this property as absent on Macs without a physical lid.
    public bool? ReadLidClosed() => ReadRegistryBoolean("AppleClamshellState");

    public MacSleepState ReadSleepState() => new(ReadConfiguredSleepDisabled(), ReadRegistryBoolean(SleepDisabledKey, false));

    public MacSleepState ReadSleepState(bool expectedDisabled, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var state = ReadSleepState();
            // pmset writes preferences before powerd publishes the new IORegistry value.
            if ((state.Configured == expectedDisabled && state.Effective == expectedDisabled) ||
                stopwatch.Elapsed >= ReadBackTimeout)
            {
                return state;
            }

            Task.Delay(ReadBackInterval, cancellationToken).GetAwaiter().GetResult();
        }
    }

    public bool TrySetClamshellProtection(bool disable, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!TryOpenClamshellConnection())
        {
            return false;
        }

        cancellationToken.ThrowIfCancellationRequested();
        ulong input = disable ? 1UL : 0UL;
        return IOConnectCallScalarMethod(_clamshellConnection, kPMSetClamshellSleepState,
            ref input, 1, IntPtr.Zero, IntPtr.Zero) == kIOReturnSuccess;
    }

    public void CloseClamshellConnection()
    {
        if (_clamshellConnection == 0)
        {
            return;
        }

        if (IOServiceClose(_clamshellConnection) != kIOReturnSuccess)
        {
            throw new InvalidOperationException("Could not close the macOS power management connection.");
        }

        _clamshellConnection = 0;
    }

    public bool EnsurePowerProtect(bool allowAuthorization, Action? prepare, Action? finish, CancellationToken cancellationToken) =>
        _powerProtect.EnsureInstalled(allowAuthorization, prepare, finish, cancellationToken);

    public bool TrySetSleepDisabled(bool disable, CancellationToken cancellationToken, Action? onStarted = null) =>
        _powerProtect.TrySetSleepDisabled(disable, cancellationToken, onStarted);

    public void EnsureSleepCommandFinished() => _powerProtect.EnsureSleepCommandFinished();

    private bool TryOpenClamshellConnection()
    {
        if (_clamshellConnection != 0)
        {
            return true;
        }

        var service = GetRootDomain();
        if (service == 0)
        {
            return false;
        }

        try
        {
            var result = IOServiceOpen(service, CurrentMachTask, 0, out var connection);
            if (result != kIOReturnSuccess || connection == 0)
            {
                return false;
            }

            _clamshellConnection = connection;
            return true;
        }
        finally
        {
            IOObjectRelease(service);
        }
    }

    private static bool? ReadConfiguredSleepDisabled()
    {
        var key = CreateString(SleepDisabledKey);
        var settings = IOPMCopySystemPowerSettings();
        try
        {
            if (key == IntPtr.Zero)
            {
                return null;
            }

            // IOPMCopySystemPowerSettings returns null when there are no custom system settings.
            if (settings == IntPtr.Zero)
            {
                return false;
            }

            var value = CFDictionaryGetValue(settings, key);
            return value == IntPtr.Zero ? false : ReadBoolean(value);
        }
        finally
        {
            ReleaseCf(settings);
            ReleaseCf(key);
        }
    }

    private static bool? ReadRegistryBoolean(string name, bool? missingValue = null)
    {
        var service = GetRootDomain();
        if (service == 0)
        {
            return null;
        }

        var key = IntPtr.Zero;
        var value = IntPtr.Zero;
        try
        {
            key = CreateString(name);
            if (key == IntPtr.Zero)
            {
                return null;
            }

            value = IORegistryEntryCreateCFProperty(service, key, IntPtr.Zero, 0);
            return value == IntPtr.Zero ? missingValue : ReadBoolean(value);
        }
        finally
        {
            ReleaseCf(value);
            ReleaseCf(key);
            IOObjectRelease(service);
        }
    }

    private static bool? ReadBoolean(IntPtr value)
    {
        if (value == IntPtr.Zero)
        {
            return null;
        }

        var type = CFGetTypeID(value);
        if (type == CFBooleanGetTypeID())
        {
            return CFBooleanGetValue(value) != 0;
        }

        if (type == CFNumberGetTypeID() && CFNumberGetValue(value, kCFNumberIntType, out var number) != 0)
        {
            return number != 0;
        }

        return null;
    }

    private static uint GetRootDomain()
    {
        var matching = IOServiceMatching("IOPMrootDomain");
        return matching == IntPtr.Zero ? 0 : IOServiceGetMatchingService(kIOMainPortDefault, matching);
    }

    private static IntPtr CreateString(string value) => CFStringCreateWithCString(IntPtr.Zero, value, kCFStringEncodingUTF8);

    private static void ReleaseCf(IntPtr value)
    {
        if (value != IntPtr.Zero)
        {
            CFRelease(value);
        }
    }

    [DllImport("/System/Library/Frameworks/IOKit.framework/IOKit")]
    private static extern IntPtr IOPMCopySystemPowerSettings();

    [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]
    private static extern IntPtr CFDictionaryGetValue(IntPtr dictionary, IntPtr key);
}
