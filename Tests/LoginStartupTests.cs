using System.Text;
using System.Xml.Linq;
using AmphetamineNet.Services;

namespace AmphetamineNet.Tests;

public sealed class LoginStartupTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("amphetamine-login-tests-");

    [Fact]
    public void MacRegistersAnAquaLaunchAgentWithTheBundleAsOneArgument()
    {
        var bundle = Path.Combine(_root.FullName, "App & \"quotes\" $cash.app");
        var startup = LoginStartup.ForMac(_root.FullName, Path.Combine(bundle, "Contents", "MacOS", "AmphetamineNet"));
        var directory = Path.Combine(_root.FullName, "Library", "LaunchAgents");
        var path = Path.Combine(directory, "com.raslk.amphetaminenet.login.plist");

        Assert.True(startup.IsSupported);
        Assert.False(startup.IsEnabled());
        startup.SetEnabled(false);
        Assert.False(Directory.Exists(directory));

        startup.SetEnabled(true);
        startup.SetEnabled(true);
        Assert.True(startup.IsEnabled());
        Assert.Equal(path, Assert.Single(Directory.GetFiles(directory)));
        var records = XDocument.Load(path).Root!.Element("dict")!.Elements().ToArray();
        var values = Enumerable.Range(0, records.Length / 2).ToDictionary(i => records[i * 2].Value, i => records[i * 2 + 1]);
        Assert.Equal(new[] { "/usr/bin/open", "-g", "-j", bundle }, values["ProgramArguments"].Elements().Select(element => element.Value));
        Assert.Equal("true", values["RunAtLoad"].Name.LocalName);
        Assert.Equal("Aqua", values["LimitLoadToSessionType"].Value);

        File.Delete(path);
        Assert.False(startup.IsEnabled());
        startup.SetEnabled(true);
        startup.SetEnabled(false);
        startup.SetEnabled(false);
        Assert.False(startup.IsEnabled());
        Assert.Empty(Directory.GetFiles(directory));
    }

    [Theory]
    [InlineData("/Volumes/Temporary Release/AmphetamineNet.app/Contents/MacOS/AmphetamineNet")]
    [InlineData("/private/var/folders/temporary/AppTranslocation/123/d/AmphetamineNet.app/Contents/MacOS/AmphetamineNet")]
    [InlineData("/Users/example/bin/AmphetamineNet")]
    [InlineData("/usr/local/share/dotnet/dotnet")]
    public void MacRejectsImageTranslocationAndNonBundleHosts(string executable)
    {
        var startup = LoginStartup.ForMac(_root.FullName, executable);

        Assert.False(startup.IsSupported);
        Assert.False(startup.IsEnabled());
        Assert.Throws<PlatformNotSupportedException>(() => startup.SetEnabled(true));
        Assert.Empty(_root.EnumerateFileSystemInfos());
    }

    [Fact]
    public void MacResolvesExecutableSymlinksOnAWritableVolume()
    {
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        var target = Path.Combine(_root.FullName, "bundle & apphost");
        var link = Path.Combine(_root.FullName, "link");
        File.WriteAllText(target, "fixture");
        File.CreateSymbolicLink(link, target);

        Assert.Equal(LoginStartup.ResolveMacExecutable(target), LoginStartup.ResolveMacExecutable(link));
        Assert.EndsWith("/bundle & apphost", LoginStartup.ResolveMacExecutable(target));
        Assert.Null(LoginStartup.ResolveMacExecutable(Path.Combine(_root.FullName, "missing")));
    }

    [Fact]
    public void MacLeavesAConflictingLaunchAgentUntouched()
    {
        var executable = Path.Combine(_root.FullName, "App.app", "Contents", "MacOS", "AmphetamineNet");
        var directory = Directory.CreateDirectory(Path.Combine(_root.FullName, "Library", "LaunchAgents"));
        var path = Path.Combine(directory.FullName, "com.raslk.amphetaminenet.login.plist");
        const string foreign = """
            <plist version="1.0"><dict>
            <key>Label</key><string>com.raslk.amphetaminenet.login</string>
            <key>ProgramArguments</key><array><string>/usr/bin/true</string></array>
            <key>RunAtLoad</key><true/>
            </dict></plist>
            """;
        File.WriteAllText(path, foreign);
        var startup = LoginStartup.ForMac(_root.FullName, executable);

        Assert.False(startup.IsEnabled());
        startup.SetEnabled(false);
        Assert.Throws<IOException>(() => startup.SetEnabled(true));
        Assert.Equal(foreign, File.ReadAllText(path));
    }

    [Fact]
    public void LinuxUsesAbsoluteXdgConfigAndTracksExternalEdits()
    {
        var configHome = Path.Combine(_root.FullName, "xdg config");
        var executable = Path.Combine(_root.FullName, "one & two", "AmphetamineNet");
        var startup = LoginStartup.ForLinux(_root.FullName, configHome, executable);
        var path = Path.Combine(configHome, "autostart", "com.raslk.amphetaminenet.desktop");

        Assert.True(startup.IsSupported);
        Assert.False(startup.IsEnabled());
        Assert.False(Directory.Exists(configHome));
        startup.SetEnabled(true);
        Assert.True(startup.IsEnabled());
        var contents = File.ReadAllText(path);
        if (!OperatingSystem.IsWindows())
        {
            Assert.Contains($"Exec=\"{executable}\"\n", contents);
        }

        File.AppendAllText(path, "\nHidden=true\n");
        Assert.False(startup.IsEnabled());
        startup.SetEnabled(true);
        Assert.True(startup.IsEnabled());
        File.AppendAllText(path, "\nX-GNOME-Autostart-enabled=false\n");
        Assert.False(startup.IsEnabled());
        startup.SetEnabled(false);
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(path)!));
    }

    [Fact]
    public void LinuxPreservesAConflictingEntryAndUsesDefaultPathForRelativeXdgConfig()
    {
        var directory = Directory.CreateDirectory(Path.Combine(_root.FullName, ".config", "autostart"));
        var path = Path.Combine(directory.FullName, "com.raslk.amphetaminenet.desktop");
        const string foreign = "[Desktop Entry]\nType=Application\nName=Other\nExec=/bin/false\n";
        File.WriteAllText(path, foreign);
        var startup = LoginStartup.ForLinux(_root.FullName, "relative", Path.Combine(_root.FullName, "AmphetamineNet"));

        Assert.False(startup.IsEnabled());
        startup.SetEnabled(false);
        Assert.Throws<IOException>(() => startup.SetEnabled(true));
        Assert.Equal(foreign, File.ReadAllText(path));
        Assert.Single(directory.EnumerateFileSystemInfos());
    }

    [Fact]
    public void LinuxEncodesPathsThatDesktopParsersCannotQuoteConsistently()
    {
        var executable = Path.Combine(_root.FullName, "App = 100% Ñ\\\n", "AmphetamineNet");
        var startup = LoginStartup.ForLinux(_root.FullName, _root.FullName, executable);

        startup.SetEnabled(true);

        var path = Path.Combine(_root.FullName, "autostart", "com.raslk.amphetaminenet.desktop");
        var command = Assert.Single(File.ReadLines(path), line => line.StartsWith("Exec=", StringComparison.Ordinal));
        Assert.StartsWith("Exec=/bin/sh -c ", command);
        Assert.Contains(Convert.ToBase64String(Encoding.UTF8.GetBytes(executable)), command);
        Assert.DoesNotContain('%', command);
        Assert.DoesNotContain('Ñ', command);
    }

    [Fact]
    public void LinuxDoesNotFollowOrReplaceASymlinkAtTheRegistrationPath()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var directory = Directory.CreateDirectory(Path.Combine(_root.FullName, "autostart"));
        var path = Path.Combine(directory.FullName, "com.raslk.amphetaminenet.desktop");
        var startup = LoginStartup.ForLinux(_root.FullName, _root.FullName, Path.Combine(_root.FullName, "AmphetamineNet"));
        startup.SetEnabled(true);
        var target = Path.Combine(_root.FullName, "saved.desktop");
        File.Move(path, target);
        File.CreateSymbolicLink(path, target);

        Assert.False(startup.IsEnabled());
        startup.SetEnabled(false);
        Assert.Throws<IOException>(() => startup.SetEnabled(true));
        Assert.Equal(target, new FileInfo(path).LinkTarget);
    }

    [Fact]
    public void LinuxRejectsTheDotnetHostAndReplacesOnlyItsOwnOldPath()
    {
        var config = Path.Combine(_root.FullName, ".config");
        var original = LoginStartup.ForLinux(_root.FullName, config, Path.Combine(_root.FullName, "old path", "AmphetamineNet"));
        var moved = LoginStartup.ForLinux(_root.FullName, config, Path.Combine(_root.FullName, "new path", "AmphetamineNet"));
        var dotnet = LoginStartup.ForLinux(_root.FullName, config, Path.Combine(_root.FullName, "dotnet"));

        Assert.False(dotnet.IsSupported);
        original.SetEnabled(true);
        Assert.True(original.IsEnabled());
        Assert.False(moved.IsEnabled());
        moved.SetEnabled(true);
        Assert.False(original.IsEnabled());
        Assert.True(moved.IsEnabled());
        moved.SetEnabled(false);
        Assert.False(moved.IsEnabled());
    }

    [Fact]
    public void WindowsQuotesTheApplicationCommandWithoutAShellAndRespectsTheRunValueLimit()
    {
        Assert.Equal("\"C:\\Apps & Stuff\\100% Wow\\AmphetamineNet.exe\"",
            LoginStartup.WindowsCommand(@"C:\Apps & Stuff\100% Wow\AmphetamineNet.exe"));
        Assert.Null(LoginStartup.WindowsCommand(@"C:\Program Files\dotnet\dotnet.exe"));
        Assert.Null(LoginStartup.WindowsCommand(@"C:\" + new string('a', 250) + @"\AmphetamineNet.exe"));
        Assert.Null(LoginStartup.WindowsCommand("C:\\broken\"\\AmphetamineNet.exe"));
    }

    public void Dispose() => _root.Delete(recursive: true);
}
