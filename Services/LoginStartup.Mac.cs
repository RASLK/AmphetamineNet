using System.Runtime.InteropServices;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace AmphetamineNet.Services;

internal sealed partial class LoginStartup
{
    private const string MacLabel = AppId + ".login";
    private const string MacSystemLibrary = "/usr/lib/libSystem.B.dylib";
    private const string OpenApp = "/usr/bin/open";

    internal static LoginStartup ForMac(string home, string? executable)
        => new(CreateMacRegistration(home, executable));

    private static IRegistration? CreateMacRegistration(string home, string? executable)
    {
        if (!Path.IsPathFullyQualified(home) || executable is null || !Path.IsPathFullyQualified(executable) ||
            Path.GetFileName(executable) != AppName || executable.StartsWith("/Volumes/", StringComparison.OrdinalIgnoreCase) ||
            executable.Contains("/AppTranslocation/", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var macOs = Path.GetDirectoryName(executable);
        var contents = Path.GetDirectoryName(macOs);
        var bundle = Path.GetDirectoryName(contents);
        if (Path.GetFileName(macOs) != "MacOS" || Path.GetFileName(contents) != "Contents" || bundle is null ||
            !Path.GetExtension(bundle).Equals(".app", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var path = Path.Combine(home, "Library", "LaunchAgents", $"{MacLabel}.plist");
        return new FileRegistration(path, CreateLaunchAgent(bundle), entry => InspectLaunchAgent(entry, bundle));
    }

    private static string CreateLaunchAgent(string bundle)
    {
        // Opening the exact bundle through LaunchServices keeps its normal Finder launch behavior.
        // The LaunchAgent is discovered by launchd at the next Aqua login.
        var entry = new XDocument(
            new XDocumentType("plist", "-//Apple//DTD PLIST 1.0//EN", "http://www.apple.com/DTDs/PropertyList-1.0.dtd", null),
            new XElement("plist", new XAttribute("version", "1.0"),
                new XElement("dict",
                    new XElement("key", "Label"), new XElement("string", MacLabel),
                    new XElement("key", "ProgramArguments"),
                    new XElement("array", new XElement("string", OpenApp), new XElement("string", "-g"),
                        new XElement("string", "-j"), new XElement("string", bundle)),
                    new XElement("key", "RunAtLoad"), new XElement("true"),
                    new XElement("key", "LimitLoadToSessionType"), new XElement("string", "Aqua"))));
        using var buffer = new MemoryStream();
        using (var writer = XmlWriter.Create(buffer, new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            Indent = true,
            NewLineHandling = NewLineHandling.Entitize,
        }))
        {
            entry.Save(writer);
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static FileState InspectLaunchAgent(string content, string bundle)
    {
        try
        {
            using var input = new StringReader(content);
            using var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore });
            var entries = XDocument.Load(reader).Element("plist")?.Element("dict")?.Elements().ToArray();
            if (entries is null || entries.Length % 2 != 0)
            {
                return FileState.Foreign;
            }

            var values = new Dictionary<string, XElement>(StringComparer.Ordinal);
            for (var index = 0; index < entries.Length; index += 2)
            {
                if (entries[index].Name != "key" || !values.TryAdd(entries[index].Value, entries[index + 1]))
                {
                    return FileState.Foreign;
                }
            }

            var label = values.GetValueOrDefault("Label");
            var program = values.GetValueOrDefault("ProgramArguments");
            var arguments = program?.Elements("string").Select(argument => argument.Value).ToArray();
            if (label?.Name != "string" || label.Value != MacLabel || values.ContainsKey("Program") || program?.Name != "array" ||
                program.Elements().Count() != 4 || arguments is not [OpenApp, "-g", "-j", var target] ||
                !Path.IsPathFullyQualified(target) || !Path.GetExtension(target).Equals(".app", StringComparison.OrdinalIgnoreCase))
            {
                return FileState.Foreign;
            }

            var session = values.GetValueOrDefault("LimitLoadToSessionType");
            return target == bundle && values.GetValueOrDefault("RunAtLoad")?.Name == "true" &&
                values.GetValueOrDefault("Disabled")?.Name != "true" && session?.Name == "string" && session.Value == "Aqua"
                ? FileState.Enabled : FileState.Disabled;
        }
        catch (XmlException)
        {
            return FileState.Foreign;
        }
    }

    internal static string? ResolveMacExecutable(string executable)
    {
        var fullPath = RealPath(executable, IntPtr.Zero);
        if (fullPath == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            // The release DMGs are read-only, including when mounted at a custom path.
            const ulong readOnly = 1;
            return StatVfs(fullPath, out var fileSystem) == 0 && (fileSystem.Flags & readOnly) == 0
                ? Marshal.PtrToStringUTF8(fullPath) : null;
        }
        finally
        {
            Free(fullPath);
        }
    }

    [DllImport(MacSystemLibrary, EntryPoint = "realpath")]
    private static extern IntPtr RealPath([MarshalAs(UnmanagedType.LPUTF8Str)] string path, IntPtr buffer);

    [DllImport(MacSystemLibrary, EntryPoint = "free")]
    private static extern void Free(IntPtr pointer);

    [DllImport(MacSystemLibrary, EntryPoint = "statvfs")]
    private static extern int StatVfs(IntPtr path, out MacFileSystem fileSystem);

    // Darwin sys/statvfs.h, with 64-bit unsigned long on both supported Mac architectures.
    [StructLayout(LayoutKind.Sequential)]
    private struct MacFileSystem
    {
        private ulong _blockSize;
        private ulong _fragmentSize;
        private ulong _blocks;
        private ulong _freeBlocks;
        private ulong _availableBlocks;
        private ulong _files;
        private ulong _freeFiles;
        private ulong _availableFiles;
        private ulong _fileSystemId;
        public ulong Flags;
        private ulong _maxNameLength;
    }
}
