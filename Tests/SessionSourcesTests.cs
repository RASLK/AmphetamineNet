using AmphetamineNet.Services;

namespace AmphetamineNet.Tests;

public sealed class SessionSourcesTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(255, null)]
    public void WindowsAcLineStatusControlsMains(int status, bool? expected)
    {
        Assert.Equal(expected, SessionSources.DecodeWindowsPower(status));
    }

    [Theory]
    [InlineData("AC Power", true)]
    [InlineData("Battery Power", false)]
    [InlineData("UPS Power", false)]
    [InlineData(null, null)]
    public void MacPowerSourceControlsMains(string? value, bool? expected)
    {
        Assert.Equal(expected, SessionSources.DecodeMacPower(value));
    }

    [Fact]
    public void LinuxDesktopDoesNotRequireABatteryOrAnAcAdapterEntry()
    {
        Assert.Equal(true, SessionSources.ReadLinuxPower([], (_, _) => null, _ => []));
        Assert.Equal(true, SessionSources.ReadLinuxPower(["device"], (_, attribute) => attribute switch
        {
            "scope" => "Device",
            "type" => "Battery",
            _ => null
        }, _ => []));
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("2", true)]
    [InlineData("0", false)]
    [InlineData(null, null)]
    [InlineData("invalid", null)]
    public void LinuxPicksAnOnlineSystemAdapterAndIgnoresPeripheralPower(string? online, bool? expected)
    {
        Assert.Equal(expected, SessionSources.ReadLinuxPower(["adapter", "peripheral", "dock"], (supply, attribute) =>
            (supply, attribute) switch
            {
                ("adapter", "type") => "Mains",
                ("adapter", "online") => "0",
                ("peripheral", "type") => "USB",
                ("peripheral", "scope") => "Device",
                ("peripheral", "online") => "1",
                ("dock", "type") => "USB_PD",
                ("dock", "online") => online,
                _ => null
            }, _ => ["source [sink]"]));
    }

    [Fact]
    public void LinuxDesktopIgnoresItsOneOfflineUsbPowerOutput()
    {
        Assert.Equal(true, SessionSources.ReadLinuxPower(["port"], (_, attribute) => attribute switch
        {
            "type" => "USB",
            "online" => "0",
            _ => null
        }, _ => ["[source]"]));
    }

    [Fact]
    public void LinuxBatteryDoesNotCountAnOnlineUsbPowerOutputAsMains()
    {
        Assert.Equal(false, SessionSources.ReadLinuxPower(["battery", "port", "adapter"], (supply, attribute) =>
            (supply, attribute) switch
            {
                ("battery", "type") => "Battery",
                ("battery", "present") => "1",
                ("port", "type") => "USB",
                ("port", "online") => "1",
                ("adapter", "type") => "Mains",
                ("adapter", "online") => "0",
                _ => null
            }, _ => ["[source] sink"]));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("source sink", null)]
    [InlineData("[source] sink", "source [sink]")]
    public void LinuxDoesNotCountAnOnlineUsbPortWithoutAnUnambiguousSinkRole(string? first, string? second)
    {
        string?[] roles = first is null ? [] : second is null ? [first] : [first, second];
        Assert.Null(SessionSources.ReadLinuxPower(["port"], (_, attribute) => attribute switch
        {
            "type" => "USB",
            "online" => "1",
            _ => null
        }, _ => roles));
    }

    [Theory]
    [InlineData("1", null)]
    [InlineData("0", true)]
    public void LinuxWithABatteryAndNoLineStatusRequiresProofOfMains(string present, bool? expected)
    {
        Assert.Equal(expected, SessionSources.ReadLinuxPower(["battery"], (_, attribute) => attribute switch
        {
            "type" => "Battery",
            "present" => present,
            _ => null
        }, _ => []));
    }

    [Fact]
    public void LinuxUnreadablePowerSupplyIsUnknown()
    {
        Assert.Null(SessionSources.ReadLinuxPower(["adapter"], (_, _) => throw new UnauthorizedAccessException(), _ => []));
    }

    [Fact]
    public void LinuxStatParsesNameAndStartFromTheSameSnapshot()
    {
        var running = ParseStat("S", 300);
        var replacement = ParseStat("R", 500);

        Assert.Equal(new ProcessChoice(12, "sample ) name", DateTime.UnixEpoch.Ticks + TimeSpan.TicksPerSecond * 3), running);
        Assert.NotNull(replacement);
        Assert.Equal(running!.Id, replacement.Id);
        Assert.NotEqual(running.StartedUtcTicks, replacement.StartedUtcTicks);
    }

    [Theory]
    [InlineData("Z")]
    [InlineData("X")]
    public void LinuxStatExcludesProcessesThatHaveExited(string state)
    {
        Assert.Null(ParseStat(state, 300));
    }

    [Fact]
    public void LinuxSnapshotBoundaryKeepsRecentlyReusedPidsOutOfTheSameStartTick()
    {
        long boot = DateTime.UnixEpoch.Ticks;
        long boundary = Assert.IsType<long>(SessionSources.ParseLinuxSnapshotStart("3.05 42.12", boot, 100));

        Assert.Equal(boot + 305 * (TimeSpan.TicksPerSecond / 100), boundary);
        Assert.NotNull(ParseStat("R", 304, boundary));
        Assert.Null(ParseStat("R", 305, boundary));
        Assert.Null(ParseStat("R", 306, boundary));
    }

    [Fact]
    public void ChoiceMatchesTheCurrentProcessOnlyWithTheSameStartTime()
    {
        long? currentStart = SessionSources.ReadProcessStart(Environment.ProcessId);
        Assert.True(currentStart.HasValue);
        var current = new ProcessChoice(Environment.ProcessId, "test process", currentStart.GetValueOrDefault());

        Assert.True(current.IsAlive());
        Assert.False((current with { StartedUtcTicks = current.StartedUtcTicks - 1 }).IsAlive());
        Assert.False((current with { Id = -1 }).IsAlive());
    }

    [Fact]
    public void ProcessEnumerationHonorsCancellationBeforeReadingTheProcessTable()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var exception = Assert.Throws<OperationCanceledException>(() => SessionSources.GetProcesses(cancellation.Token));
        Assert.Equal(cancellation.Token, exception.CancellationToken);
    }

    private static ProcessChoice? ParseStat(string state, long started, long startedBefore = long.MaxValue)
    {
        // Fields 4–21 are immaterial to process identity.
        string fixture = $"12 (sample ) name) {state} {string.Join(' ', Enumerable.Repeat(0, 18))} {started} 0";
        return SessionSources.ParseLinuxProcess(12, fixture, DateTime.UnixEpoch.Ticks, 100, startedBefore);
    }
}
