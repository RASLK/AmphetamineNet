using System.Net.Sockets;
using Tmds.DBus.Protocol;

namespace AmphetamineNet.Services;

internal sealed class LinuxShortcutsPortal(string address) : ILinuxShortcutsPortal
{
    private const string AppId = "com.raslk.amphetaminenet";
    private const string Service = "org.freedesktop.portal.Desktop";
    private const string DesktopPath = "/org/freedesktop/portal/desktop";
    private const string Registry = "org.freedesktop.host.portal.Registry";
    private const string GlobalShortcuts = "org.freedesktop.portal.GlobalShortcuts";
    private const string Request = "org.freedesktop.portal.Request";
    private const string Session = "org.freedesktop.portal.Session";
    private const ObserverFlags WatchFlags = ObserverFlags.EmitOnConnectionClosed | ObserverFlags.EmitOnReaderFailed;
    private static readonly KeyValuePair<string, VariantValue>[] EmptyOptions = [];
    private readonly DBusConnection _connection = new(address);
    private string _owner = "";
    private string _senderPath = "";
    private string _session = "";
    private CancellationToken _ownerLost;
    private CancellationTokenRegistration _ownerLossRegistration;

    internal static bool IsUnavailable(Exception exception) =>
        exception is DBusExceptionBase or IOException or SocketException or ArgumentException or FormatException
            or ObjectDisposedException;

    public async Task<uint> ConnectAsync(CancellationToken cancellation)
    {
        await _connection.ConnectAsync().AsTask().WaitAsync(cancellation).ConfigureAwait(false);
        if (_connection.UniqueName is not { } sender || !sender.StartsWith(':'))
        {
            return 0;
        }

        _senderPath = sender[1..].Replace('.', '_');
        try
        {
            // Host applications need an installed desktop entry on recent portals. Older portals and
            // applications with an identity assigned by their sandbox can use an implicit identity.
            await _connection.CallMethodAsync(CreateRegistryCall()).WaitAsync(cancellation).ConfigureAwait(false);
        }
        catch (DBusErrorReplyException)
        {
        }

        var watcher = await _connection.WatchNameOwnerAsync(Service).WaitAsync(cancellation).ConfigureAwait(false);
        if (watcher.GetCurrentOwner() is not { } owner)
        {
            return 0;
        }

        _owner = NameOwnerWatcher.GetOwnerBusName(owner);
        _ownerLost = watcher.GetOwnerChangedCancellationToken(owner);
        return await _connection.CallMethodAsync(CreateVersionCall(), static (message, _) =>
        {
            if (message.SignatureAsString != "v")
            {
                return 0u;
            }

            var value = message.GetBodyReader().ReadVariantValue();
            return value.Type == VariantValueType.UInt32 ? value.GetUInt32() : 0u;
        }).WaitAsync(cancellation).ConfigureAwait(false);
    }

    public async Task<bool> CreateSessionAsync(CancellationToken cancellation)
    {
        var token = NewToken();
        _session = $"{DesktopPath}/session/{_senderPath}/{token}";
        var response = await RequestAsync(request => CreateSessionCall(request, token), cancellation).ConfigureAwait(false);
        if (response is null || !response.TryGetValue("session_handle", out var handle))
        {
            return false;
        }

        // The portal historically serializes this object path as a string.
        return handle.Type switch
        {
            VariantValueType.String => handle.GetString() == _session,
            VariantValueType.ObjectPath => handle.GetObjectPath().ToString() == _session,
            _ => false
        };
    }

    public async Task<IReadOnlyDictionary<string, string?>?> ListAsync(CancellationToken cancellation)
    {
        var response = await RequestAsync(CreateListCall, cancellation).ConfigureAwait(false);
        return GetBindings(response);
    }

    public async Task<IReadOnlyDictionary<string, string?>?> BindAsync(
        LinuxShortcutRequest[] requests, CancellationToken cancellation)
    {
        var response = await RequestAsync(request => CreateBindCall(request, requests), cancellation).ConfigureAwait(false);
        return GetBindings(response);
    }

    public async Task WatchAsync(
        Action<string> activated,
        Action<IReadOnlyDictionary<string, string?>> changed,
        Action closed,
        CancellationToken cancellation)
    {
        _ownerLossRegistration = _ownerLost.UnsafeRegister(static (state, _) => ((Action)state!)(), closed);
        await _connection.AddMatchAsync(Signal(Session, "Closed", _session), _ => closed(),
            emitOnCapturedContext: false, flags: ObserverFlags.EmitOnConnectionClosed)
            .AsTask().WaitAsync(cancellation).ConfigureAwait(false);
        await _connection.AddMatchAsync(Signal(GlobalShortcuts, "Activated", DesktopPath), ReadActivation,
            notification =>
            {
                if (notification.HasValue &&
                    notification.Value is var (session, id) && session == _session && id is not null)
                {
                    activated(id);
                }
            }, emitOnCapturedContext: false, flags: WatchFlags).AsTask().WaitAsync(cancellation).ConfigureAwait(false);
        await _connection.AddMatchAsync(Signal(GlobalShortcuts, "ShortcutsChanged", DesktopPath), ReadChanged,
            notification =>
            {
                if (notification.HasValue &&
                    notification.Value is var (session, bindings) && session == _session && bindings is not null)
                {
                    changed(bindings);
                }
            }, emitOnCapturedContext: false, flags: WatchFlags).AsTask().WaitAsync(cancellation).ConfigureAwait(false);
    }

    public async Task<bool> ConfigureAsync(CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        await _connection.CallMethodAsync(CreateConfigureCall()).WaitAsync(cancellation).ConfigureAwait(false);
        return true;
    }

    public void Dispose()
    {
        // The dedicated bus connection owns the portal session and any in-flight requests.
        _ownerLossRegistration.Dispose();
        _connection.Dispose();
    }

    private async Task<Dictionary<string, VariantValue>?> RequestAsync(
        Func<string, MessageBuffer> createCall, CancellationToken cancellation)
    {
        var token = NewToken();
        var path = $"{DesktopPath}/request/{_senderPath}/{token}";
        var response = new TaskCompletionSource<Dictionary<string, VariantValue>?>(TaskCreationOptions.RunContinuationsAsynchronously);
        // Subscribe first so a Response emitted before the method reply is still delivered.
        using var subscription = await _connection.AddMatchAsync(Signal(Request, "Response", path), ReadResponse,
            notification => response.TrySetResult(notification.HasValue ? notification.Value : null),
            emitOnCapturedContext: false, flags: WatchFlags).AsTask().WaitAsync(cancellation).ConfigureAwait(false);

        cancellation.ThrowIfCancellationRequested();
        var handle = await _connection.CallMethodAsync(createCall(token), static (message, _) =>
            message.SignatureAsString == "o" ? message.GetBodyReader().ReadObjectPathAsString() : null)
            .WaitAsync(cancellation).ConfigureAwait(false);
        return handle == path ? await response.Task.WaitAsync(cancellation).ConfigureAwait(false) : null;
    }

    private MatchRule Signal(string @interface, string member, string path) => new()
    {
        Type = MessageType.Signal,
        Sender = _owner,
        Interface = @interface,
        Member = member,
        Path = path
    };

    private static string NewToken() => $"amphetamine_{Guid.NewGuid():N}";

    private static Dictionary<string, VariantValue>? ReadResponse(Message message, object? _)
    {
        if (message.SignatureAsString != "ua{sv}")
        {
            return null;
        }

        var reader = message.GetBodyReader();
        return reader.ReadUInt32() == 0 ? reader.ReadDictionaryOfStringToVariantValue() : null;
    }

    private static (string?, string?) ReadActivation(Message message, object? _)
    {
        if (message.SignatureAsString != "osta{sv}")
        {
            return default;
        }

        var reader = message.GetBodyReader();
        return (reader.ReadObjectPathAsString(), reader.ReadString());
    }

    private static (string?, Dictionary<string, string?>?) ReadChanged(Message message, object? _)
    {
        if (message.SignatureAsString != "oa(sa{sv})")
        {
            return default;
        }

        var reader = message.GetBodyReader();
        var session = reader.ReadObjectPathAsString();
        var end = reader.ReadArrayStart(DBusType.Struct);
        var bindings = new Dictionary<string, string?>();
        while (reader.HasNext(end))
        {
            reader.AlignStruct();
            var id = reader.ReadString();
            var options = reader.ReadDictionaryOfStringToVariantValue();
            bindings[id] = ReadTrigger(options.GetValueOrDefault("trigger_description"));
        }

        return (session, bindings);
    }

    private static IReadOnlyDictionary<string, string?>? GetBindings(Dictionary<string, VariantValue>? response)
    {
        if (response is null || !response.TryGetValue("shortcuts", out var shortcuts) ||
            shortcuts.Type != VariantValueType.Array || shortcuts.ItemType != VariantValueType.Struct)
        {
            return null;
        }

        var bindings = new Dictionary<string, string?>();
        for (var index = 0; index < shortcuts.Count; index++)
        {
            var shortcut = shortcuts.GetItem(index);
            if (shortcut.Count != 2 || shortcut.GetItem(0).Type != VariantValueType.String)
            {
                return null;
            }

            var options = shortcut.GetItem(1);
            if (options.Type != VariantValueType.Dictionary || options.KeyType != VariantValueType.String ||
                options.ValueType != VariantValueType.Variant)
            {
                return null;
            }

            var trigger = options.GetDictionary<string, VariantValue>().GetValueOrDefault("trigger_description");
            bindings[shortcut.GetItem(0).GetString()] = ReadTrigger(trigger);
        }

        return bindings;
    }

    private static string? ReadTrigger(VariantValue value)
    {
        var text = value.Type == VariantValueType.String ? value.GetString() : null;
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private MessageBuffer CreateRegistryCall()
    {
        using var writer = _connection.GetMessageWriter();
        writer.WriteMethodCallHeader(destination: Service, path: DesktopPath, @interface: Registry,
            member: "Register", signature: "sa{sv}");
        writer.WriteString(AppId);
        writer.WriteDictionary(EmptyOptions);
        return writer.CreateMessage();
    }

    private MessageBuffer CreateVersionCall()
    {
        using var writer = _connection.GetMessageWriter();
        writer.WriteMethodCallHeader(destination: _owner, path: DesktopPath,
            @interface: "org.freedesktop.DBus.Properties", member: "Get", signature: "ss");
        writer.WriteString(GlobalShortcuts);
        writer.WriteString("version");
        return writer.CreateMessage();
    }

    private MessageBuffer CreateSessionCall(string requestToken, string sessionToken)
    {
        using var writer = _connection.GetMessageWriter();
        writer.WriteMethodCallHeader(destination: _owner, path: DesktopPath, @interface: GlobalShortcuts,
            member: "CreateSession", signature: "a{sv}");
        writer.WriteDictionary(new Dictionary<string, VariantValue>
        {
            ["handle_token"] = requestToken,
            ["session_handle_token"] = sessionToken
        });
        return writer.CreateMessage();
    }

    private MessageBuffer CreateListCall(string requestToken)
    {
        using var writer = _connection.GetMessageWriter();
        writer.WriteMethodCallHeader(destination: _owner, path: DesktopPath, @interface: GlobalShortcuts,
            member: "ListShortcuts", signature: "oa{sv}");
        writer.WriteObjectPath(_session);
        writer.WriteDictionary(new Dictionary<string, VariantValue> { ["handle_token"] = requestToken });
        return writer.CreateMessage();
    }

    private MessageBuffer CreateBindCall(string requestToken, LinuxShortcutRequest[] requests)
    {
        using var writer = _connection.GetMessageWriter();
        writer.WriteMethodCallHeader(destination: _owner, path: DesktopPath, @interface: GlobalShortcuts,
            member: "BindShortcuts", signature: "oa(sa{sv})sa{sv}");
        writer.WriteObjectPath(_session);
        var array = writer.WriteArrayStart(DBusType.Struct);
        foreach (var request in requests)
        {
            writer.WriteStructureStart();
            writer.WriteString(request.Id);
            var options = new Dictionary<string, VariantValue> { ["description"] = request.Description };
            if (request.PreferredTrigger is { } trigger)
            {
                options["preferred_trigger"] = trigger;
            }

            writer.WriteDictionary(options);
        }

        writer.WriteArrayEnd(array);
        writer.WriteString("");
        writer.WriteDictionary(new Dictionary<string, VariantValue> { ["handle_token"] = requestToken });
        return writer.CreateMessage();
    }

    private MessageBuffer CreateConfigureCall()
    {
        using var writer = _connection.GetMessageWriter();
        writer.WriteMethodCallHeader(destination: _owner, path: DesktopPath, @interface: GlobalShortcuts,
            member: "ConfigureShortcuts", signature: "osa{sv}");
        writer.WriteObjectPath(_session);
        writer.WriteString("");
        writer.WriteDictionary(EmptyOptions);
        return writer.CreateMessage();
    }
}
