using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using AmphetamineNet.Services;
using Avalonia.Threading;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class McpPipeTests
{
    private const PipeOptions PipeSettings = PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly;

    [Fact]
    public Task TwoStdioClientsThroughRealPipesUseOneDesktopAndSurviveEof() => PanelTestSession.RunAsync(async () =>
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var token = limit.Token;
        using var test = new AgentSessionsTests.Fixture();
        var name = OperatingSystem.IsWindows() ? UniqueName() : Path.Combine("/tmp", UniqueName() + ".sock");
        await using var app = new McpPipe((call, ct) =>
            Dispatcher.UIThread.InvokeAsync<McpReply>(() => test.Jobs.HandleAsync(call, ct)), name);
        await using var second = await Bridge.Open(name, token);
        Guid firstLease;
        await using (var first = await Bridge.Open(name, token))
        {
            var a = first.Call("awake_acquire", new { requestId = Guid.NewGuid(), mode = "indefinite", display = true });
            var b = second.Call("awake_acquire", new { requestId = Guid.NewGuid(), mode = "timer", minutes = 30 });
            await Task.WhenAll(a, b);
            firstLease = (await a).GetProperty("leaseId").GetGuid();
            var secondLease = (await b).GetProperty("leaseId").GetGuid();
            Assert.Equal(2, test.Jobs.Jobs.Count);
            var rejected = await second.Call("awake_release", new { leaseId = firstLease }, error: true);
            Assert.Equal("unknown_lease", rejected.GetProperty("code").GetString());
            var update = await second.Call("awake_update", new { leaseId = secondLease, lid = true });
            Assert.True(update.GetProperty("lid").GetBoolean());
            Assert.Equal(new AwakeOptions(true, true), test.Native.Options);
            var status = await first.Call("awake_status", new { });
            Assert.Equal(2, status.GetProperty("activeJobs").GetInt32());
            Assert.False(status.TryGetProperty("leaseId", out _));
            var released = await second.Call("awake_release", new { leaseId = secondLease });
            Assert.Equal("ended", released.GetProperty("state").GetString());
            Assert.Equal(new AwakeOptions(false, true), test.Native.Options);
        }
        var remaining = await second.Call("awake_status", new { });
        Assert.Equal(1, remaining.GetProperty("activeJobs").GetInt32());
        Assert.True(test.Native.Held);
        Assert.Equal(0, test.Native.Releases);
        var job = Assert.Single(test.Jobs.Jobs);
        Assert.Equal(firstLease, job.Id);
        await test.Jobs.RevokeAsync(job);
        Assert.Equal(1, test.Native.Releases);
    });

    [Fact]
    public Task CancelBeforeCommitReleasesOnlyThePendingRequest() => PanelTestSession.RunAsync(async () =>
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var test = new AgentSessionsTests.Fixture();
        await test.Main.Session.StartAsync(default, null);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        test.Native.BeforeApply = token =>
        {
            if (token.CanBeCanceled)
            {
                entered.TrySetResult();
                token.WaitHandle.WaitOne(TimeSpan.FromSeconds(5));
            }
        };
        test.Jobs.Changed += () =>
        {
            if (test.Jobs.Jobs.Count == 0)
            {
                exited.TrySetResult();
            }
        };
        var name = UniqueName();
        await using var app = new McpPipe((call, ct) =>
            Dispatcher.UIThread.InvokeAsync<McpReply>(() => test.Jobs.HandleAsync(call, ct)), name);
        await using var bridge = await Bridge.Open(name, limit.Token);
        await bridge.StartAndCancel(entered.Task);
        await exited.Task.WaitAsync(limit.Token);
        Assert.False(test.Main.HasAgentJobs);
        Assert.True(test.Native.Held);
        Assert.True(test.Main.IsSessionActive);
        Assert.Equal(0, test.Native.Releases);
        var reply = await bridge.Call("awake_status", new { });
        Assert.Equal(0, reply.GetProperty("activeJobs").GetInt32());
        await test.Main.Session.StopAsync();
    });

    [Fact]
    public async Task OversizePrefixAndStalledPeerCannotBlockOrCorruptOtherClients()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var token = limit.Token;
        var name = UniqueName();
        var called = 0;
        var pipe = new McpPipe((_, _) =>
        {
            Interlocked.Increment(ref called);
            return Task.FromResult(McpReply.Success(new { activeJobs = 0 }));
        }, name);
        await using var stalled = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeSettings);
        try
        {
            await stalled.ConnectAsync(token);
            await using var malformed = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeSettings);
            await malformed.ConnectAsync(token);
            await malformed.WriteAsync(new byte[] { 1, 0, 1, 0 }, token);
            var reply = await McpPipe.CallAsync(new AgentCall(Guid.NewGuid(), "awake_status",
                JsonSerializer.SerializeToElement(new { })), token, name);
            Assert.False(reply.IsError);
            Assert.Equal(1, called);
        }
        finally
        {
            await pipe.DisposeAsync().AsTask().WaitAsync(token);
        }
    }

    private static string UniqueName() => "ant-" + Guid.NewGuid().ToString("N")[..12];

    // Duplex stand-in for an MCP host's stdin/stdout. Both the framed JSON-RPC
    // exchange and the separate desktop pipe run through production code.
    private sealed class Bridge(NamedPipeClientStream client, NamedPipeServerStream server, Task running,
        CancellationToken token) : IAsyncDisposable
    {
        private readonly StreamReader _reader = new(client, Encoding.UTF8, leaveOpen: true);
        private int _id;

        internal static async Task<Bridge> Open(string name, CancellationToken token)
        {
            var channel = UniqueName();
            var server = new NamedPipeServerStream(channel, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeSettings);
            var client = new NamedPipeClientStream(".", channel, PipeDirection.InOut, PipeSettings);
            await Task.WhenAll(server.WaitForConnectionAsync(token), client.ConnectAsync(token));
            var running = McpPipe.RunBridgeAsync(server, server, token, name);
            var bridge = new Bridge(client, server, running, token);
            var init = await bridge.Send("initialize", new
            {
                protocolVersion = "2025-11-25", capabilities = new { }, clientInfo = new { name = "test", version = "1" }
            });
            Assert.Equal("2025-11-25", init.GetProperty("protocolVersion").GetString());
            await bridge.Write(new { jsonrpc = "2.0", method = "notifications/initialized" });
            return bridge;
        }

        internal async Task<JsonElement> Call(string name, object arguments, bool error = false)
        {
            var result = await Send("tools/call", new { name, arguments });
            Assert.Equal(error, result.GetProperty("isError").GetBoolean());
            return result.GetProperty("structuredContent");
        }

        internal async Task StartAndCancel(Task entered)
        {
            var args = new { requestId = Guid.NewGuid(), mode = "indefinite", display = true };
            await Write(new { jsonrpc = "2.0", id = ++_id, method = "tools/call",
                @params = new { name = "awake_acquire", arguments = args } });
            await entered.WaitAsync(token);
            await Write(new { jsonrpc = "2.0", method = "notifications/cancelled", @params = new { requestId = _id } });
        }

        private async Task<JsonElement> Send(string method, object parameters)
        {
            var id = ++_id;
            await Write(new { jsonrpc = "2.0", id, method, @params = parameters });
            var response = await _reader.ReadLineAsync(token);
            var message = JsonSerializer.Deserialize<JsonElement>(Assert.IsType<string>(response));
            Assert.Equal(id, message.GetProperty("id").GetInt32());
            return message.GetProperty("result");
        }

        private ValueTask Write(object envelope) =>
            client.WriteAsync(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(envelope) + "\n"), token);

        public async ValueTask DisposeAsync()
        {
            _reader.Dispose();
            await client.DisposeAsync();
            await running.WaitAsync(token);
            await server.DisposeAsync();
        }
    }
}
