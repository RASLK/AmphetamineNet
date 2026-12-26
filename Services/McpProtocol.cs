using System.Text.Json;
using System.Text.Unicode;

namespace AmphetamineNet.Services;

internal sealed record McpReply(bool IsError, JsonElement Data)
{
    internal static McpReply Success(object value) => new(false, JsonSerializer.SerializeToElement(value));

    internal static McpReply Error(string code, string message) => new(true, JsonSerializer.SerializeToElement(new { code, message }));
}

internal static class McpProtocol
{
    private const string ModernVersion = "2026-07-28";
    private const string LegacyVersion = "2025-11-25";
    private const string EarlierLegacyVersion = "2025-06-18";
    private const string ProtocolVersionKey = "io.modelcontextprotocol/protocolVersion";
    private const string ClientCapabilitiesKey = "io.modelcontextprotocol/clientCapabilities";
    private const string ClientInfoKey = "io.modelcontextprotocol/clientInfo";
    private const int MaxFrameBytes = 64 * 1024;
    private const int MaxPendingCalls = 8;
    private const string Instructions = "Acquire once per distinct task and reuse its requestId when retrying acquisition. "
        + "Keep your own opaque leaseId and release it explicitly when the task ends, including on error. "
        + "Keep the same MCP bridge open until release. Each bridge can act only on the leases it acquired. "
        + "A disconnection does not release a lease. If the bridge is lost, end the job in AmphetamineNet. "
        + "Pending or partial protection does not mean all requested settings are effective. Check status when needed.";

    private static readonly JsonDocumentOptions DocumentOptions = new() { AllowDuplicateProperties = false, MaxDepth = 32 };
    private static readonly string[] SupportedVersions = [ModernVersion, LegacyVersion, EarlierLegacyVersion];
    private static readonly object ServerInfo = new { name = "AmphetamineNet", version = typeof(McpProtocol).Assembly.GetName().Version?.ToString(3) ?? "0.0.0" };
    private static readonly object Capabilities = new { tools = new { } };
    private static readonly Dictionary<string, object> ServerMetadata = new() { ["io.modelcontextprotocol/serverInfo"] = ServerInfo };
    private static readonly JsonElement EmptyArguments = JsonSerializer.SerializeToElement(new { });
    private static readonly JsonElement Tools = JsonSerializer.Deserialize<JsonElement>(
        """
        [
          {
            "name": "awake_acquire",
            "description": "Acquire protection for one distinct task. Reuse its requestId when retrying. Keep the opaque leaseId and release it through this MCP bridge when the task ends, including on error. If the bridge disconnects, the lease stays active and can be ended in AmphetamineNet. Pending or partial protection means some requested settings may be ineffective.",
            "inputSchema": {
              "type": "object",
              "properties": {
                "requestId": { "type": "string", "format": "uuid", "description": "New UUID for each distinct task. Reuse it for retries of that task." },
                "label": { "type": "string", "minLength": 1, "maxLength": 60, "description": "Short, non-sensitive task label." },
                "mode": { "type": "string", "enum": ["indefinite", "timer", "until", "process", "profile"] },
                "minutes": { "type": "integer", "minimum": 1, "maximum": 1440, "description": "Required for timer mode." },
                "until": { "type": "string", "format": "date-time", "pattern": "(?:Z|[+-][0-9]{2}:[0-9]{2})$", "description": "Required for until mode. ISO 8601 date-time with Z or an explicit UTC offset." },
                "pid": { "type": "integer", "minimum": 1, "maximum": 2147483647, "description": "Required for process mode. ID of the process to watch." },
                "profile": { "type": "string", "minLength": 1, "description": "Required for profile mode. Use the exact name from awake_profiles. The profile supplies its saved options." },
                "display": { "type": "boolean", "description": "Also keep the display awake." },
                "lid": { "type": "boolean", "description": "Request protection when the lid is closed, if supported." },
                "onlyOnMains": { "type": "boolean", "description": "Apply protection only while connected to mains power." }
              },
              "required": ["requestId", "mode"],
              "additionalProperties": false,
              "allOf": [
                { "if": { "properties": { "mode": { "const": "timer" } } }, "then": { "required": ["minutes"] }, "else": { "properties": { "minutes": false } } },
                { "if": { "properties": { "mode": { "const": "until" } } }, "then": { "required": ["until"] }, "else": { "properties": { "until": false } } },
                { "if": { "properties": { "mode": { "const": "process" } } }, "then": { "required": ["pid"] }, "else": { "properties": { "pid": false } } },
                { "if": { "properties": { "mode": { "const": "profile" } } }, "then": { "required": ["profile"], "properties": { "display": false, "lid": false, "onlyOnMains": false } }, "else": { "properties": { "profile": false } } }
              ]
            }
          },
          {
            "name": "awake_update",
            "description": "Change options while keeping the current deadline, or supply mode and requestId to replace the mode or deadline on the same lease. Omitted options keep their values unless the new mode is profile, which uses the profile's saved options. Reusing the requestId for a retry does not restart the clock.",
            "inputSchema": {
              "type": "object",
              "properties": {
                "leaseId": { "type": "string", "format": "uuid", "description": "Your opaque leaseId from awake_acquire." },
                "requestId": { "type": "string", "format": "uuid", "description": "New UUID for each mode or deadline replacement. Reuse it for retries of that replacement. Omit for options-only changes." },
                "mode": { "type": "string", "enum": ["indefinite", "timer", "until", "process", "profile"] },
                "minutes": { "type": "integer", "minimum": 1, "maximum": 1440, "description": "Required for timer mode." },
                "until": { "type": "string", "format": "date-time", "pattern": "(?:Z|[+-][0-9]{2}:[0-9]{2})$", "description": "Required for until mode. ISO 8601 date-time with Z or an explicit UTC offset." },
                "pid": { "type": "integer", "minimum": 1, "maximum": 2147483647, "description": "Required for process mode. ID of the process to watch." },
                "profile": { "type": "string", "minLength": 1, "description": "Required for profile mode. Use the exact name from awake_profiles. The profile supplies its saved options." },
                "display": { "type": "boolean" },
                "lid": { "type": "boolean" },
                "onlyOnMains": { "type": "boolean" }
              },
              "required": ["leaseId"],
              "minProperties": 2,
              "additionalProperties": false,
              "if": { "required": ["mode"] },
              "then": { "required": ["requestId"] },
              "else": { "properties": { "requestId": false } },
              "allOf": [
                { "if": { "required": ["mode"], "properties": { "mode": { "const": "timer" } } }, "then": { "required": ["minutes"] }, "else": { "properties": { "minutes": false } } },
                { "if": { "required": ["mode"], "properties": { "mode": { "const": "until" } } }, "then": { "required": ["until"] }, "else": { "properties": { "until": false } } },
                { "if": { "required": ["mode"], "properties": { "mode": { "const": "process" } } }, "then": { "required": ["pid"] }, "else": { "properties": { "pid": false } } },
                { "if": { "required": ["mode"], "properties": { "mode": { "const": "profile" } } }, "then": { "required": ["profile"], "properties": { "display": false, "lid": false, "onlyOnMains": false } }, "else": { "properties": { "profile": false } } }
              ]
            }
          },
          {
            "name": "awake_extend",
            "description": "Extend your lease by 15 minutes. Reuse this extension's requestId when retrying it.",
            "inputSchema": {
              "type": "object",
              "properties": {
                "leaseId": { "type": "string", "format": "uuid", "description": "Your opaque leaseId from awake_acquire." },
                "requestId": { "type": "string", "format": "uuid", "description": "New UUID for this extension, reused on retries." }
              },
              "required": ["leaseId", "requestId"],
              "additionalProperties": false
            }
          },
          {
            "name": "awake_release",
            "description": "Release your lease when the task ends, including when it fails. A disconnection does not release the lease.",
            "inputSchema": {
              "type": "object",
              "properties": { "leaseId": { "type": "string", "format": "uuid", "description": "Your opaque leaseId from awake_acquire." } },
              "required": ["leaseId"],
              "additionalProperties": false
            }
          },
          {
            "name": "awake_status",
            "description": "Check your lease and its effective protection. Omit leaseId for aggregate counts and state only. Pending or partial protection can leave some requested settings ineffective.",
            "inputSchema": {
              "type": "object",
              "properties": { "leaseId": { "type": "string", "format": "uuid", "description": "Your opaque leaseId from awake_acquire, if checking one lease." } },
              "additionalProperties": false
            }
          },
          {
            "name": "awake_profiles",
            "description": "List saved profiles and their exact names for use with awake_acquire.",
            "inputSchema": { "type": "object", "properties": {}, "additionalProperties": false }
          }
        ]
        """);

    internal static async Task RunAsync(
        Stream input, Stream output, Func<string, JsonElement, CancellationToken, Task<McpReply>> call, CancellationToken token)
    {
        using var session = CancellationTokenSource.CreateLinkedTokenSource(token);
        var reader = new FrameReader(input);
        var connection = new Connection(output, call, session.Token);
        var read = reader.ReadAsync(session.Token);

        try
        {
            while (true)
            {
                var finished = connection.Pending.FirstOrDefault(entry => entry.Value.Response.IsCompleted);
                if (finished.Value is not null)
                {
                    await connection.FinishAsync(finished.Key, finished.Value);
                    continue;
                }

                if (read.IsCompleted)
                {
                    var frame = await read;
                    if (frame.EndOfStream)
                    {
                        return;
                    }
                    await connection.ProcessAsync(frame);
                    read = reader.ReadAsync(session.Token);
                    continue;
                }

                var waiting = connection.Pending.Values.Select(pending => (Task)pending.Response).Append(read);
                await Task.WhenAny(waiting).WaitAsync(session.Token);
            }
        }
        finally
        {
            await session.CancelAsync();
            foreach (var pending in connection.Pending.Values)
            {
                pending.Cancellation.Dispose();
            }
        }
    }

    private static JsonElement Property(JsonElement value, string name) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property) ? property : default;

    private static bool ValidClientInfo(JsonElement clientInfo) =>
        !string.IsNullOrEmpty(ReadString(Property(clientInfo, "name")))
        && !string.IsNullOrEmpty(ReadString(Property(clientInfo, "version")));

    private static string? ReadString(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        try
        {
            return value.GetString();
        }
        catch (InvalidOperationException)
        {
            // JsonDocument defers decoding escaped string values until they are read.
            return null;
        }
    }

    private readonly record struct RpcId(string? Text, long Number)
    {
        internal object Value => Text is not null ? Text : Number;

        internal static RpcId? Read(JsonElement id)
        {
            if (ReadString(id) is { } text)
            {
                return new RpcId(text, 0);
            }
            return id.ValueKind == JsonValueKind.Number && id.TryGetInt64(out var number) ? new RpcId(null, number) : null;
        }
    }

    private sealed record PendingCall(CancellationTokenSource Cancellation, Task<object?> Response);

    private sealed class Connection(Stream output, Func<string, JsonElement, CancellationToken, Task<McpReply>> call, CancellationToken token)
    {
        internal Dictionary<RpcId, PendingCall> Pending { get; } = [];

        private bool _initializing;
        private bool _legacyReady;

        internal async Task ProcessAsync(Frame frame)
        {
            if (frame.TooLarge)
            {
                await ErrorAsync(null, -32600, "Request exceeds the stdio frame size limit.");
                return;
            }

            JsonDocument document;
            try
            {
                if (!Utf8.IsValid(frame.Payload.Span) || frame.Payload.Span.Contains((byte)'\r'))
                {
                    throw new JsonException();
                }
                document = JsonDocument.Parse(frame.Payload, DocumentOptions);
            }
            catch (Exception exception) when (exception is JsonException or InvalidOperationException)
            {
                await ErrorAsync(null, -32700, "Parse error.");
                return;
            }

            using (document)
            {
                await DispatchAsync(document.RootElement);
            }
        }

        private async Task DispatchAsync(JsonElement request)
        {
            var rawId = Property(request, "id");
            var id = RpcId.Read(rawId);
            var method = ReadString(Property(request, "method"));
            var parameters = Property(request, "params");

            if (ReadString(Property(request, "jsonrpc")) != "2.0" || string.IsNullOrEmpty(method)
                || (rawId.ValueKind != JsonValueKind.Undefined && id is null)
                || request.EnumerateObject().Any(property => property.Name is not ("jsonrpc" or "id" or "method" or "params")))
            {
                await ErrorAsync(id, -32600, "Invalid request.");
                return;
            }

            if (id is null)
            {
                await HandleNotificationAsync(method, parameters);
                return;
            }

            if (Pending.ContainsKey(id.Value))
            {
                await ErrorAsync(null, -32600, "Request id is already in use.");
                return;
            }

            var metadata = Property(parameters, "_meta");
            if (parameters.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Object)
                || metadata.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Object)
                || method.StartsWith("notifications/", StringComparison.Ordinal))
            {
                await ErrorAsync(id, -32602, "Invalid params.");
                return;
            }

            var version = Property(metadata, ProtocolVersionKey);
            var clientInfo = Property(metadata, ClientInfoKey);
            var modern = method == "server/discover" || version.ValueKind != JsonValueKind.Undefined
                || clientInfo.ValueKind != JsonValueKind.Undefined
                || Property(metadata, ClientCapabilitiesKey).ValueKind != JsonValueKind.Undefined;
            if (modern)
            {
                var requested = ReadString(version);
                if (string.IsNullOrEmpty(requested) || Property(metadata, ClientCapabilitiesKey).ValueKind != JsonValueKind.Object
                    || (clientInfo.ValueKind != JsonValueKind.Undefined && !ValidClientInfo(clientInfo)))
                {
                    await ErrorAsync(id, -32602, "Invalid or missing MCP request metadata.");
                    return;
                }

                if (requested != ModernVersion)
                {
                    await ErrorAsync(id, -32022, "Unsupported protocol version.", new { supported = SupportedVersions, requested });
                    return;
                }
            }
            else if (!_legacyReady && method is not ("initialize" or "ping"))
            {
                await ErrorAsync(id, -32602, "MCP request metadata or a completed initialize handshake is required.");
                return;
            }

            switch (method)
            {
                case "initialize" when !modern:
                    await InitializeAsync(id.Value, parameters);
                    break;
                case "server/discover":
                    await ResultAsync(id.Value, new { resultType = "complete", supportedVersions = SupportedVersions, capabilities = Capabilities, _meta = ServerMetadata, instructions = Instructions });
                    break;
                case "ping":
                    await ResultAsync(id.Value, modern ? new { resultType = "complete", _meta = ServerMetadata } : EmptyArguments);
                    break;
                case "tools/list":
                    if (Property(parameters, "cursor").ValueKind != JsonValueKind.Undefined)
                    {
                        await ErrorAsync(id, -32602, "Invalid tools cursor.");
                        break;
                    }
                    await ResultAsync(id.Value, modern ? new { resultType = "complete", tools = Tools, _meta = ServerMetadata } : new { tools = Tools });
                    break;
                case "tools/call":
                    await StartToolAsync(id.Value, parameters, modern);
                    break;
                default:
                    await ErrorAsync(id, -32601, "Method not found.");
                    break;
            }
        }

        private async Task HandleNotificationAsync(string method, JsonElement parameters)
        {
            if (method == "notifications/initialized" && _initializing
                && parameters.ValueKind is JsonValueKind.Undefined or JsonValueKind.Object)
            {
                _initializing = false;
                _legacyReady = true;
            }

            if (method == "notifications/cancelled" && RpcId.Read(Property(parameters, "requestId")) is { } id
                && Pending.TryGetValue(id, out var pending))
            {
                await pending.Cancellation.CancelAsync();
            }
        }

        private async Task InitializeAsync(RpcId id, JsonElement parameters)
        {
            if (_initializing || _legacyReady)
            {
                await ErrorAsync(id, -32600, "The legacy connection was already initialized.");
                return;
            }

            var requested = ReadString(Property(parameters, "protocolVersion"));
            if (string.IsNullOrEmpty(requested)
                || Property(parameters, "capabilities").ValueKind != JsonValueKind.Object
                || !ValidClientInfo(Property(parameters, "clientInfo")))
            {
                await ErrorAsync(id, -32602, "Invalid initialize params.");
                return;
            }

            _initializing = true;
            var protocolVersion = requested is LegacyVersion or EarlierLegacyVersion ? requested : LegacyVersion;
            await ResultAsync(id, new { protocolVersion, capabilities = Capabilities, serverInfo = ServerInfo, instructions = Instructions });
        }

        private async Task StartToolAsync(RpcId id, JsonElement parameters, bool modern)
        {
            var name = ReadString(Property(parameters, "name"));
            var arguments = Property(parameters, "arguments");
            if (string.IsNullOrEmpty(name) || arguments.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Object))
            {
                await ErrorAsync(id, -32602, "Expected a tool name and an optional arguments object.");
                return;
            }
            if (!Tools.EnumerateArray().Any(tool => tool.GetProperty("name").ValueEquals(name)))
            {
                await ErrorAsync(id, -32602, "Unknown tool.");
                return;
            }
            if (Pending.Count >= MaxPendingCalls)
            {
                await ResultAsync(id, ToolResult(McpReply.Error("busy", "Too many active tool calls. Retry with the same requestId when applicable."), modern));
                return;
            }

            var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
            arguments = arguments.ValueKind == JsonValueKind.Undefined ? EmptyArguments : arguments.Clone();
            Pending.Add(id, new PendingCall(cancellation, RunToolAsync(name, arguments, modern, cancellation.Token)));
        }

        private async Task<object?> RunToolAsync(string name, JsonElement arguments, bool modern, CancellationToken callToken)
        {
            try
            {
                return ToolResult(await call(name, arguments, callToken), modern);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static object ToolResult(McpReply reply, bool modern)
        {
            var content = new[] { new { type = "text", text = JsonSerializer.Serialize(reply.Data) } };
            return modern
                ? new { resultType = "complete", content, structuredContent = reply.Data, isError = reply.IsError, _meta = ServerMetadata }
                : new { content, structuredContent = reply.Data, isError = reply.IsError };
        }

        internal async Task FinishAsync(RpcId id, PendingCall pending)
        {
            Pending.Remove(id);
            using var cancellation = pending.Cancellation;
            if (cancellation.IsCancellationRequested)
            {
                return;
            }

            var reply = await pending.Response;
            if (reply is null)
            {
                await ErrorAsync(id, -32603, "Internal error.");
                return;
            }
            await ResultAsync(id, reply);
        }

        private Task ResultAsync(RpcId id, object result) => WriteAsync(new { jsonrpc = "2.0", id = id.Value, result });

        private Task ErrorAsync(RpcId? id, int code, string message, object? data = null)
        {
            object error = data is null ? new { code, message } : new { code, message, data };
            return id is { } known
                ? WriteAsync(new { jsonrpc = "2.0", id = known.Value, error })
                : WriteAsync(new { jsonrpc = "2.0", error });
        }

        private async Task WriteAsync(object message)
        {
            await output.WriteAsync(JsonSerializer.SerializeToUtf8Bytes(message), token);
            await output.WriteAsync("\n"u8.ToArray(), token);
            await output.FlushAsync(token);
        }
    }

    private readonly record struct Frame(ReadOnlyMemory<byte> Payload, bool TooLarge = false, bool EndOfStream = false);

    private sealed class FrameReader(Stream input)
    {
        private readonly byte[] _chunk = new byte[4096];
        private readonly byte[] _frame = new byte[MaxFrameBytes + 1];
        private int _offset;
        private int _remaining;

        internal async Task<Frame> ReadAsync(CancellationToken token)
        {
            var length = 0;
            var tooLarge = false;
            while (true)
            {
                if (_remaining == 0)
                {
                    _offset = 0;
                    _remaining = await input.ReadAsync(_chunk, token);
                    if (_remaining == 0)
                    {
                        return new Frame(default, EndOfStream: true);
                    }
                }

                var separator = Array.IndexOf(_chunk, (byte)'\n', _offset, _remaining);
                var count = separator < 0 ? _remaining : separator - _offset;
                if (!tooLarge && count <= _frame.Length - length)
                {
                    _chunk.AsSpan(_offset, count).CopyTo(_frame.AsSpan(length));
                    length += count;
                }
                else
                {
                    tooLarge = true;
                }

                var consumed = separator < 0 ? count : count + 1;
                _offset += consumed;
                _remaining -= consumed;
                if (separator >= 0)
                {
                    if (length > 0 && _frame[length - 1] == (byte)'\r')
                    {
                        length--;
                    }
                    return new Frame(_frame.AsMemory(0, length), tooLarge || length > MaxFrameBytes);
                }
            }
        }
    }
}
