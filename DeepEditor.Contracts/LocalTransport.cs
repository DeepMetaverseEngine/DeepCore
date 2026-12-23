using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DeepEditor.Contracts;

/// <summary>Local, one request per connection. The client never supplies a working directory to the handler.</summary>
public static class LocalTransport
{
    const int MaxMessage = 16 * 1024 * 1024;
    public static string RootKey(string root) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)).ToUpperInvariant())))[..32];
    public static string DesktopName(string root) => "DeepEditor-UI-v1-" + RootKey(root);
    public static string SessionDirectory(string root) => Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "DeepEditor", "Sessions", RootKey(root));
    public static string Normalize(string root) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
    public static bool Match(string a, string b) => string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);

    private static async Task SendAsync<T>(Stream pipe, T message, CancellationToken ct)
    {
        byte[] data = JsonSerializer.SerializeToUtf8Bytes(message, Wire.Json);
        if (data.Length > MaxMessage) throw new EditorFault("RESULT_TOO_LARGE", "Use a smaller query or fewer fields.");
        byte[] prefix = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(prefix, data.Length);
        await pipe.WriteAsync(prefix, ct);
        await pipe.WriteAsync(data, ct);
        await pipe.FlushAsync(ct);
    }

    private static async Task<T> ReceiveAsync<T>(Stream pipe, CancellationToken ct)
    {
        byte[] prefix = new byte[4];
        await pipe.ReadExactlyAsync(prefix, ct);
        int length = BinaryPrimitives.ReadInt32LittleEndian(prefix);
        if (length is < 1 or > MaxMessage) throw new InvalidDataException("Bad IPC frame length");
        byte[] data = new byte[length];
        await pipe.ReadExactlyAsync(data, ct);
        return JsonSerializer.Deserialize<T>(data, Wire.Json) ?? throw new InvalidDataException("Empty IPC frame");
    }

    private sealed record Request(int Version, string SessionId, EditorCall Call);
    private sealed record Reply(JsonNode? Result, string? Code = null, string? Message = null, bool Retryable = false);

    public static async Task<JsonNode?> InvokeAsync(string pipe, string sessionId, EditorCall call, int connectTimeout, CancellationToken ct)
    {
        using var client = new NamedPipeClientStream(".", pipe, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await client.ConnectAsync(connectTimeout, ct).ConfigureAwait(false);
        await SendAsync(client, new Request(Wire.Version, sessionId, call), ct).ConfigureAwait(false);
        // A cancelled write still owns the project lease until the provider acknowledges
        // a safe stopping point. The server monitors one extra byte for this purpose.
        using var registration = ct.Register(() =>
        {
            try { client.WriteByte(1); }
            catch (IOException) { }
            catch (InvalidOperationException) { }
        });
        var reply = await ReceiveAsync<Reply>(client, CancellationToken.None).ConfigureAwait(false);
        if (reply.Code is not null) throw new EditorFault(reply.Code, reply.Message ?? reply.Code, reply.Retryable);
        return reply.Result;
    }

    public static async Task ServeAsync(string pipeName, string root, string projectId, string sessionId, string mode,
        IReadOnlyList<ToolSpec> tools, Func<EditorCall, CancellationToken, Task<JsonNode?>> run, CancellationToken stop,
        Action? onListening = null)
    {
        // A single consumer protects the editor's global factories and serializes window callbacks.
        using var server = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var process = Process.GetCurrentProcess();
        var start = process.StartTime.ToUniversalTime();
        onListening?.Invoke();
        while (!stop.IsCancellationRequested)
        {
            await server.WaitForConnectionAsync(stop).ConfigureAwait(false);
            try
            {
                using var input = CancellationTokenSource.CreateLinkedTokenSource(stop);
                input.CancelAfter(TimeSpan.FromSeconds(10));
                var request = await ReceiveAsync<Request>(server, input.Token).ConfigureAwait(false);
                var call = request.Call;
                if (request.Version != Wire.Version || !Match(root, call.Root) ||
                    !string.Equals(projectId, call.ProjectId, StringComparison.Ordinal) ||
                    (call.Tool != "__hello" && sessionId != request.SessionId))
                    throw new EditorFault("PROJECT_MISMATCH", "Editor or session identity changed.");
                JsonNode? result;
                if (call.Tool == "__hello")
                    result = Wire.Node(new
                    {
                        projectId,
                        editorRoot = root,
                        dataRoot = Path.Combine(root, "data"),
                        sessionId,
                        contractVersion = Wire.Version,
                        mode,
                        pid = Environment.ProcessId,
                        startedAt = start,
                        tools
                    });
                else
                {
                    using var live = CancellationTokenSource.CreateLinkedTokenSource(stop);
                    // Any additional input or a disconnected caller cancels at the next safe point.
                    var monitor = MonitorAsync(server, live);
                    try { result = await run(call with { Root = root }, live.Token).ConfigureAwait(false); }
                    finally { await live.CancelAsync().ConfigureAwait(false); await monitor.ConfigureAwait(false); }
                }
                await SendAsync(server, new Reply(result), stop).ConfigureAwait(false);
            }
            catch (Exception e) when (!stop.IsCancellationRequested)
            {
                var f = e.GetBaseException() as EditorFault;
                var code = f?.Code ?? (e is OperationCanceledException ? "CANCELLED" :
                    e is ArgumentException or FormatException or JsonException ? "INVALID_ARGUMENT" : "EXECUTION_FAILED");
                try { await SendAsync(server, new Reply(null, code, e.GetBaseException().Message, f?.Retryable ?? false), stop).ConfigureAwait(false); }
                catch (Exception) when (!stop.IsCancellationRequested) { /* disconnected caller */ }
            }
            finally { if (server.IsConnected) server.Disconnect(); }
        }
    }

    private static async Task MonitorAsync(Stream pipe, CancellationTokenSource live)
    {
        try { await pipe.ReadAsync(new byte[1], live.Token).ConfigureAwait(false); }
        catch (OperationCanceledException) { return; }
        catch (IOException) { }
        await live.CancelAsync().ConfigureAwait(false);
    }
}

public sealed class EditorRegistry
{
    private readonly Dictionary<string, IEditorToolProvider> providers = new(StringComparer.Ordinal);
    private readonly List<ToolSpec> specs = [];
    public IReadOnlyList<ToolSpec> Tools => specs;
    public EditorRegistry(IEnumerable<IEditorToolProvider> source)
    {
        foreach (var provider in source)
            foreach (var tool in provider.Tools)
            {
                if (!providers.TryAdd(tool.Name, provider))
                    throw new InvalidOperationException("Duplicate tool: " + tool.Name);
                specs.Add(tool);
            }
    }
    public Task<JsonNode?> ExecuteAsync(EditorCall call, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return providers.TryGetValue(call.Tool, out var provider) ? provider.ExecuteAsync(call, ct)
            : throw new EditorFault("UNSUPPORTED_TOOL", call.Tool);
    }
}
