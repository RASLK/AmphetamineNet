using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using AmphetamineNet.Services;

namespace AmphetamineNet.Tests;

public sealed class McpProtocolTests
{
    private const string Initialize = """
        {"jsonrpc":"2.0","id":"legacy-init","method":"initialize","params":{"protocolVersion":"2025-11-25","capabilities":{},"clientInfo":{"name":"test","version":"1"}}}
        """;
    private const string Initialized = """
        {"jsonrpc":"2.0","method":"notifications/initialized"}
        """;

    [Fact]
    public async Task LegacyHandshakePublishesSixToolsAndGatesCalls()
    {
        const string listBefore = """{"jsonrpc":"2.0","id":1,"method":"tools/list"}""";
        const string listAfter = """{"jsonrpc":"2.0","id":2,"method":"tools/list"}""";
        var responses = await Exchange([Initialize.Replace("2025-11-25", "2099-01-01", StringComparison.Ordinal), listBefore, Initialized, listAfter]);

        Assert.Equal(3, responses.Length);
        var handshake = responses[0].GetProperty("result");
        Assert.Equal("legacy-init", responses[0].GetProperty("id").GetString());
        Assert.Equal("2025-11-25", handshake.GetProperty("protocolVersion").GetString());
        Assert.Equal("AmphetamineNet", handshake.GetProperty("serverInfo").GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Object, handshake.GetProperty("capabilities").GetProperty("tools").ValueKind);
        Assert.Contains("release it explicitly", handshake.GetProperty("instructions").GetString());
        Assert.Equal(-32602, ErrorCode(responses[1]));

        var tools = responses[2].GetProperty("result").GetProperty("tools").EnumerateArray().ToArray();
        Assert.Equal(["awake_acquire", "awake_update", "awake_extend", "awake_release", "awake_status", "awake_profiles"],
            tools.Select(tool => tool.GetProperty("name").GetString()!).ToArray());
        Assert.All(tools, tool =>
        {
            Assert.Equal("object", tool.GetProperty("inputSchema").GetProperty("type").GetString());
            Assert.False(tool.GetProperty("inputSchema").GetProperty("additionalProperties").GetBoolean());
        });
        var acquire = tools[0].GetProperty("inputSchema");
        Assert.Equal(["requestId", "mode"], acquire.GetProperty("required").EnumerateArray().Select(property => property.GetString()!).ToArray());
        Assert.Equal(1440, acquire.GetProperty("properties").GetProperty("minutes").GetProperty("maximum").GetInt32());
        Assert.Equal(4, acquire.GetProperty("allOf").GetArrayLength());
        Assert.Equal(2, tools[1].GetProperty("inputSchema").GetProperty("minProperties").GetInt32());
        Assert.False(tools[4].GetProperty("inputSchema").TryGetProperty("required", out _));
        Assert.Empty(tools[5].GetProperty("inputSchema").GetProperty("properties").EnumerateObject());
    }

    [Fact]
    public async Task UpdateSchemaPreservesOptionPatchesAndRequiresAnIdempotencyKeyForModeChanges()
    {
        var responses = await Exchange([ModernRequest("list", "tools/list")]);
        var tools = Assert.Single(responses).GetProperty("result").GetProperty("tools").EnumerateArray()
            .ToDictionary(tool => tool.GetProperty("name").GetString()!);
        var acquire = tools["awake_acquire"].GetProperty("inputSchema");
        var update = tools["awake_update"].GetProperty("inputSchema");
        var properties = update.GetProperty("properties");
        Assert.Equal("leaseId", Assert.Single(update.GetProperty("required").EnumerateArray()).GetString());
        Assert.Equal(2, update.GetProperty("minProperties").GetInt32());
        Assert.False(update.GetProperty("additionalProperties").GetBoolean());
        Assert.Equal(new[] { "display", "leaseId", "lid", "minutes", "mode", "onlyOnMains", "pid", "profile", "requestId", "until" },
            properties.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal).ToArray());
        Assert.Equal("mode", Assert.Single(update.GetProperty("if").GetProperty("required").EnumerateArray()).GetString());
        Assert.Equal("requestId", Assert.Single(update.GetProperty("then").GetProperty("required").EnumerateArray()).GetString());
        Assert.False(update.GetProperty("else").GetProperty("properties").GetProperty("requestId").GetBoolean());

        foreach (var field in new[] { "mode", "minutes", "until", "pid", "profile" })
        {
            Assert.True(JsonElement.DeepEquals(acquire.GetProperty("properties").GetProperty(field), properties.GetProperty(field)));
        }

        var conditions = update.GetProperty("allOf").EnumerateArray().ToDictionary(condition =>
            condition.GetProperty("if").GetProperty("properties").GetProperty("mode").GetProperty("const").GetString()!);
        foreach (var (mode, field) in new[] { ("timer", "minutes"), ("until", "until"), ("process", "pid"), ("profile", "profile") })
        {
            var condition = conditions[mode];
            Assert.Equal("mode", Assert.Single(condition.GetProperty("if").GetProperty("required").EnumerateArray()).GetString());
            Assert.Equal(field, Assert.Single(condition.GetProperty("then").GetProperty("required").EnumerateArray()).GetString());
            Assert.False(condition.GetProperty("else").GetProperty("properties").GetProperty(field).GetBoolean());
        }

        var profileOptions = conditions["profile"].GetProperty("then").GetProperty("properties");
        Assert.Equal(new[] { "display", "lid", "onlyOnMains" }, profileOptions.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.All(profileOptions.EnumerateObject(), option => Assert.False(option.Value.GetBoolean()));
    }

    [Fact]
    public async Task ModernDiscoveryAndToolsUsePerRequestMetadata()
    {
        var responses = await Exchange([
            ModernRequest("discover", "server/discover"),
            ModernRequest("list", "tools/list"),
            """{"jsonrpc":"2.0","id":"missing-meta","method":"tools/list"}""",
            ModernRequest("unsupported", "tools/list", version: "2099-01-01"),
            ModernRequest("page", "tools/list", fields: new() { ["cursor"] = "unexpected" }),
        ]);

        Assert.Equal(5, responses.Length);
        var discovery = responses[0].GetProperty("result");
        Assert.Equal("complete", discovery.GetProperty("resultType").GetString());
        Assert.Equal(["2026-07-28", "2025-11-25", "2025-06-18"], discovery.GetProperty("supportedVersions").EnumerateArray().Select(value => value.GetString()!).ToArray());
        Assert.Equal("AmphetamineNet", discovery.GetProperty("_meta").GetProperty("io.modelcontextprotocol/serverInfo").GetProperty("name").GetString());
        Assert.Equal("complete", responses[1].GetProperty("result").GetProperty("resultType").GetString());
        Assert.Equal(6, responses[1].GetProperty("result").GetProperty("tools").GetArrayLength());
        Assert.Equal(-32602, ErrorCode(responses[2]));
        Assert.Equal(-32022, ErrorCode(responses[3]));
        Assert.Equal("2099-01-01", responses[3].GetProperty("error").GetProperty("data").GetProperty("requested").GetString());
        Assert.Equal(-32602, ErrorCode(responses[4]));
    }

    [Theory]
    [InlineData("2025-11-25")]
    [InlineData("2025-06-18")]
    public async Task ToolCallsReturnStructuredDataAndEquivalentText(string legacyVersion)
    {
        const string leaseId = "00000000-0000-4000-8000-000000000001";
        const string status = """{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"awake_status"}}""";
        var responses = await Exchange([
            Initialize.Replace("2025-11-25", legacyVersion, StringComparison.Ordinal),
            Initialized,
            status,
            ModernRequest("lease\nstatus", "tools/call", fields: new() { ["name"] = "awake_status", ["arguments"] = new { leaseId } }),
        ], (name, arguments, _) =>
        {
            Assert.Equal("awake_status", name);
            return Task.FromResult(arguments.TryGetProperty("leaseId", out var ownLease)
                ? McpReply.Error("lease_unavailable", $"Lease {ownLease.GetString()} is unavailable.")
                : McpReply.Success(new { active = 1, state = "partial" }));
        });

        Assert.Equal(legacyVersion, responses[0].GetProperty("result").GetProperty("protocolVersion").GetString());
        var success = responses[1].GetProperty("result");
        Assert.False(success.TryGetProperty("resultType", out _));
        Assert.False(success.GetProperty("isError").GetBoolean());
        Assert.Equal(1, success.GetProperty("structuredContent").GetProperty("active").GetInt32());
        Assert.Equal("partial", success.GetProperty("structuredContent").GetProperty("state").GetString());
        Assert.Equal("lease\nstatus", responses[2].GetProperty("id").GetString());
        var failure = responses[2].GetProperty("result");
        Assert.Equal("complete", failure.GetProperty("resultType").GetString());
        Assert.True(failure.GetProperty("isError").GetBoolean());
        Assert.Equal("lease_unavailable", failure.GetProperty("structuredContent").GetProperty("code").GetString());
        foreach (var result in new[] { success, failure })
        {
            var content = Assert.Single(result.GetProperty("content").EnumerateArray());
            Assert.Equal("text", content.GetProperty("type").GetString());
            using var text = JsonDocument.Parse(content.GetProperty("text").GetString()!);
            Assert.True(JsonElement.DeepEquals(result.GetProperty("structuredContent"), text.RootElement));
        }
    }

    [Theory]
    [InlineData("[{}]", -32600)]
    [InlineData("{", -32700)]
    [InlineData("{\"jsonrpc\":\"1.0\",\"id\":1,\"method\":\"ping\"}", -32600)]
    [InlineData("{\"jsonrpc\":\"2.0\",\"id\":null,\"method\":\"ping\"}", -32600)]
    [InlineData("{\"jsonrpc\":\"2.0\",\"id\":1.5,\"method\":\"ping\"}", -32600)]
    [InlineData("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\",\"result\":{}}", -32600)]
    [InlineData("{\"jsonrpc\":\"2.0\",\"id\":1,\"result\":{}}", -32600)]
    [InlineData("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\",\"params\":[]}", -32602)]
    [InlineData("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\",\"method\":\"tools/call\"}", -32700)]
    [InlineData("{\"jsonrpc\":\"2.0\",\"id\":\"\\uD800\",\"method\":\"ping\"}", -32600)]
    [InlineData("{\"jsonrpc\":\"2.0\",\r\"id\":1,\"method\":\"ping\"}", -32700)]
    public async Task MalformedMessagesProduceAnErrorAndDoNotBreakTheNextFrame(string invalidMessage, int code)
    {
        var responses = await Exchange([invalidMessage, ModernRequest("ping", "ping")]);

        Assert.Equal(2, responses.Length);
        Assert.Equal(code, ErrorCode(responses[0]));
        Assert.Equal("ping", responses[1].GetProperty("id").GetString());
        Assert.Equal("complete", responses[1].GetProperty("result").GetProperty("resultType").GetString());
    }

    [Fact]
    public async Task InvalidMethodAndCallParametersDoNotReachTheToolHandler()
    {
        var invoked = 0;
        var responses = await Exchange([
            ModernRequest(1, "awake_acquire"),
            ModernRequest(2, "tools/call", fields: new() { ["name"] = "other" }),
            ModernRequest(3, "tools/call", fields: new() { ["name"] = "awake_status", ["arguments"] = 42 }),
            ModernRequest(4, "tools/call", fields: new() { ["arguments"] = new { } }),
            """{"jsonrpc":"2.0","method":"tools/call","params":{"name":"awake_release"}}""",
            """{"jsonrpc":"2.0","method":"notifications/other"}""",
        ], (_, _, _) =>
        {
            invoked++;
            return Task.FromResult(McpReply.Success(new { }));
        });

        Assert.Equal(0, invoked);
        Assert.Equal([-32601, -32602, -32602, -32602], responses.Select(ErrorCode).ToArray());
    }

    [Fact]
    public async Task OversizeAndInvalidUtf8FramesAreDiscardedAndUnterminatedInputIsIgnored()
    {
        using var input = new MemoryStream();
        input.Write(Encoding.UTF8.GetBytes(new string(' ', 128 * 1024) + "\n"));
        input.Write([0xff, (byte)'\n']);
        input.Write(Encoding.UTF8.GetBytes(ModernRequest("crlf", "ping") + "\r\n" + ModernRequest("truncated", "ping")));
        input.Position = 0;

        var responses = await Exchange(input);

        Assert.Equal(3, responses.Length);
        Assert.Equal(-32600, ErrorCode(responses[0]));
        Assert.Equal(-32700, ErrorCode(responses[1]));
        Assert.Equal("crlf", responses[2].GetProperty("id").GetString());
    }

    [Fact]
    public async Task ToolFailureReturnsOnlyGenericInternalErrorAndRetainsProtocolState()
    {
        var responses = await Exchange([
            ModernRequest(1, "tools/call", fields: new() { ["name"] = "awake_profiles" }),
            ModernRequest(2, "ping"),
        ], (_, _, _) => throw new InvalidOperationException("synthetic internal details"));

        Assert.Equal(2, responses.Length);
        Assert.Equal(-32603, ErrorCode(responses[0]));
        Assert.Equal("Internal error.", responses[0].GetProperty("error").GetProperty("message").GetString());
        Assert.False(responses[0].GetProperty("error").TryGetProperty("data", out _));
        Assert.Equal(2, responses[1].GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task InFlightLimitRejectsOverflowAndCancelledCallsDoNotRespond()
    {
        var ids = Enumerable.Range(1, 10).ToArray();
        var requests = ids.Select(id => ModernRequest(id, "tools/call", fields: new()
        {
            ["name"] = "awake_status",
            ["arguments"] = new { id },
        })).ToList();
        requests.AddRange(ids.Take(8).Select(id => JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            method = "notifications/cancelled",
            @params = new { requestId = id },
        })));
        requests.Add(ModernRequest("ping", "ping"));
        var cancelled = new ConcurrentBag<int>();
        var allFinished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var remaining = 8;
        using var input = new DeferredEofStream(Encoding.UTF8.GetBytes(string.Join('\n', requests) + "\n"), allFinished.Task);
        var responses = await Exchange(input, async (_, arguments, token) =>
        {
            try
            {
                await Task.Delay(Timeout.Infinite, token);
                return McpReply.Success(new { });
            }
            finally
            {
                cancelled.Add(arguments.GetProperty("id").GetInt32());
                if (Interlocked.Decrement(ref remaining) == 0)
                {
                    allFinished.SetResult();
                }
            }
        });

        Assert.Equal(ids.Take(8), cancelled.Order());
        Assert.Equal(3, responses.Length);
        foreach (var response in responses.Take(2))
        {
            var result = response.GetProperty("result");
            Assert.True(result.GetProperty("isError").GetBoolean());
            Assert.Equal("busy", result.GetProperty("structuredContent").GetProperty("code").GetString());
        }
        Assert.Equal("ping", responses[2].GetProperty("id").GetString());
    }

    [Fact]
    public async Task ClosingInputCancelsPendingWorkAndDoesNotTriggerARelease()
    {
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new ConcurrentBag<string>();
        var call = ModernRequest(1, "tools/call", fields: new() { ["name"] = "awake_acquire" });
        var responses = await Exchange([call, ModernRequest("ping", "ping")], async (name, _, token) =>
        {
            calls.Add(name);
            try
            {
                await Task.Delay(Timeout.Infinite, token);
                return McpReply.Success(new { });
            }
            finally
            {
                cancelled.SetResult();
            }
        });

        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("awake_acquire", Assert.Single(calls));
        Assert.Equal("ping", Assert.Single(responses).GetProperty("id").GetString());
    }

    private static string ModernRequest(object id, string method, string version = "2026-07-28", Dictionary<string, object>? fields = null)
    {
        fields ??= [];
        fields["_meta"] = new Dictionary<string, object>
        {
            ["io.modelcontextprotocol/protocolVersion"] = version,
            ["io.modelcontextprotocol/clientCapabilities"] = new { },
        };
        return JsonSerializer.Serialize(new { jsonrpc = "2.0", id, method, @params = fields });
    }

    private static async Task<JsonElement[]> Exchange(IEnumerable<string> lines, Func<string, JsonElement, CancellationToken, Task<McpReply>>? call = null)
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(string.Join('\n', lines) + "\n"));
        return await Exchange(input, call);
    }

    private static async Task<JsonElement[]> Exchange(Stream input, Func<string, JsonElement, CancellationToken, Task<McpReply>>? call = null)
    {
        using var output = new MemoryStream();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await McpProtocol.RunAsync(input, output, call ?? ((_, _, _) => throw new InvalidOperationException("unexpected tool call")), timeout.Token)
            .WaitAsync(timeout.Token);
        var text = Encoding.UTF8.GetString(output.ToArray());
        Assert.EndsWith("\n", text, StringComparison.Ordinal);
        return text.Split('\n')[..^1].Select(line => JsonSerializer.Deserialize<JsonElement>(line)).ToArray();
    }

    private static int ErrorCode(JsonElement response) => response.GetProperty("error").GetProperty("code").GetInt32();

    private sealed class DeferredEofStream(byte[] requestBytes, Task readyToClose) : MemoryStream(requestBytes)
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var count = await base.ReadAsync(buffer, cancellationToken);
            if (count == 0)
            {
                await readyToClose.WaitAsync(cancellationToken);
            }
            return count;
        }
    }
}
