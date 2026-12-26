using System.Buffers.Binary;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace AmphetamineNet.Services;

internal sealed record AgentCall(Guid Client, string Tool, JsonElement Arguments);

/// <summary>One opt-in, user-local desktop endpoint. A stdio bridge never owns OS power requests.</summary>
internal sealed class McpPipe : IAsyncDisposable
{
    private const int MaxFrame = 65536;
    private const PipeOptions Options = PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly;
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _loop;
    private readonly Func<AgentCall, CancellationToken, Task<McpReply>> _handle;
    private readonly string _name;

    // GUI launchers and MCP hosts can inherit different TMPDIR values on the same Mac.
    internal static string Name
    {
        get
        {
            if (OperatingSystem.IsWindows())
            {
                return "AmphetamineNet.mcp.1";
            }
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var path = Path.Combine(home, ".amphetaminenet-mcp1.sock");
            return Path.IsPathFullyQualified(path) && Encoding.UTF8.GetByteCount(path) < 103
                ? path : $"/tmp/an-mcp1-{geteuid()}.sock";
        }
    }

    [DllImport("libc")]
    private static extern uint geteuid();

    internal McpPipe(Func<AgentCall, CancellationToken, Task<McpReply>> handle, string? name = null)
    {
        _handle = handle;
        _name = name ?? Name;
        _loop = Task.Run(ListenAsync);
    }

    internal static Task RunBridgeAsync(Stream input, Stream output, CancellationToken token, string? name = null)
    {
        var client = Guid.NewGuid();
        return McpProtocol.RunAsync(input, output,
            (tool, args, ct) => CallAsync(new AgentCall(client, tool, args), ct, name), token);
    }

    /// <summary>Each invocation gets its own bounded exchange. A cancelled read never implies release.</summary>
    internal static async Task<McpReply> CallAsync(AgentCall call, CancellationToken cancellation, string? name = null)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(110));
        try
        {
            await using var pipe = new NamedPipeClientStream(".", name ?? Name, PipeDirection.InOut, Options);
            await pipe.ConnectAsync(1600, limit.Token);
            await WriteAsync(pipe, call, limit.Token);
            return await ReadAsync<McpReply>(pipe, limit.Token);
        }
        catch (TimeoutException)
        {
            return McpReply.Error("unavailable", "Open AmphetamineNet and enable MCP in Settings.");
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            return McpReply.Error("timeout", "Result unknown. Check status or retry with the same requestId.");
        }
        catch (Exception ex) when (IsTransportError(ex))
        {
            return McpReply.Error("disconnected", "Check the desktop app. Retry with the same requestId.");
        }
    }

    private async Task ListenAsync()
    {
        var token = _stop.Token;
        var pending = new List<Task>(8);
        while (!token.IsCancellationRequested)
        {
            try
            {
                pending.RemoveAll(static task => task.IsCompleted);
                if (pending.Count == 8)
                {
                    await Task.WhenAny(pending);
                    continue;
                }
                var connection = new NamedPipeServerStream(_name, PipeDirection.InOut, 9,
                    PipeTransmissionMode.Byte, Options);
                try
                {
                    await connection.WaitForConnectionAsync(token);
                }
                catch
                {
                    await connection.DisposeAsync();
                    throw;
                }
                pending.Add(ServeAsync(connection, token));
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex) when (IsTransportError(ex))
            {
                // A prior listener can still be finishing a call after a rapid off/on switch.
                await Task.Delay(TimeSpan.FromSeconds(1), CancellationToken.None);
            }
        }
        await Task.WhenAll(pending);
    }

    private async Task ServeAsync(NamedPipeServerStream connection, CancellationToken token)
    {
        await using var pipe = connection;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        try
        {
            limit.CancelAfter(TimeSpan.FromSeconds(3));
            var call = await ReadAsync<AgentCall>(pipe, limit.Token);
            if (call.Client == Guid.Empty || string.IsNullOrEmpty(call.Tool) || call.Arguments.ValueKind != JsonValueKind.Object)
            {
                return;
            }
            limit.CancelAfter(TimeSpan.FromSeconds(100));
            var work = _handle(call, limit.Token);
            if (!work.IsCompleted && call.Tool == "awake_acquire")
            {
                // There is exactly one request per connection. EOF cancels only a start
                // that has not committed. Stop watching before writing the reply.
                using var watch = CancellationTokenSource.CreateLinkedTokenSource(limit.Token);
                var disconnected = WatchPeerAsync(pipe, watch.Token);
                if (await Task.WhenAny(work, disconnected) == disconnected && !work.IsCompleted)
                {
                    await limit.CancelAsync();
                }
                await watch.CancelAsync();
                await disconnected;
            }
            var result = await work;
            limit.CancelAfter(TimeSpan.FromSeconds(3));
            await WriteAsync(pipe, result, limit.Token);
        }
        catch (Exception ex) when (IsTransportError(ex) || ex is OperationCanceledException)
        {
            // A broken stream retires this exchange only. Never log the arguments or lease.
        }
        catch (Exception ex)
        {
            AppLog.Write($"MCP call failed ({ex.GetType().Name}).");
        }
    }

    private static async Task WatchPeerAsync(Stream pipe, CancellationToken token)
    {
        try
        {
            await pipe.ReadExactlyAsync(new byte[1], token);
        }
        catch (Exception ex) when (IsTransportError(ex) || ex is OperationCanceledException)
        {
            // A cancellation from the owner also ends this single read.
        }
    }

    private static bool IsTransportError(Exception ex) =>
        ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or System.Net.Sockets.SocketException;

    private static async Task<T> ReadAsync<T>(Stream stream, CancellationToken token)
    {
        byte[] prefix = new byte[4];
        await stream.ReadExactlyAsync(prefix, token);
        var length = BinaryPrimitives.ReadInt32LittleEndian(prefix);
        if (length is < 1 or > MaxFrame)
        {
            throw new InvalidDataException();
        }
        var body = new byte[length];
        await stream.ReadExactlyAsync(body, token);
        return JsonSerializer.Deserialize<T>(body) ?? throw new InvalidDataException();
    }

    private static async Task WriteAsync<T>(Stream stream, T value, CancellationToken token)
    {
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(value);
        if (body.Length > MaxFrame)
        {
            throw new InvalidDataException();
        }
        byte[] prefix = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(prefix, body.Length);
        await stream.WriteAsync(prefix, token);
        await stream.WriteAsync(body, token);
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _loop;
        _stop.Dispose();
    }
}
