using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DeepEditor.Contracts;

namespace DeepEditor.McpServer;

internal sealed class ProjectSession : IAsyncDisposable
{
    readonly string workerFile, editorFile;
    readonly SemaphoreSlim workerGate = new(1, 1);
    readonly List<string> errors = [];
    Process? worker;
    string workerPipe = "", workerSession = "";
    public string Root { get; }
    public string Project { get; }
    public string Id { get; } = Guid.NewGuid().ToString("N");
    public string DesktopPipe => LocalTransport.DesktopName(Root);
    public string UiCatalog => Path.Combine(Root, "tools", "mcp", "desktop-tools.json");

    public ProjectSession(string directory)
    {
        Root = LocalTransport.Normalize(directory);
        var binaries = Directory.GetFiles(Path.Combine(Root, "tools", "worker"), "*.EditorWorker.exe");
        if (binaries.Length != 1 || !Directory.Exists(Path.Combine(Root, "data")))
            throw new EditorFault("PROJECT_MISMATCH", "Expected a single project worker and a data directory.");
        workerFile = binaries.Single();
        Project = Path.GetFileName(workerFile)[..^".EditorWorker.exe".Length];
        editorFile = Path.Combine(Root, "bin", Project + ".Win32Editor.exe");
        ChangeJournal.RequirePath(Root, workerFile);
        ChangeJournal.RequirePath(Root, editorFile);
        ChangeJournal.RequirePath(Root, UiCatalog);
        if (!File.Exists(editorFile)) throw new FileNotFoundException("Missing desktop editor.", editorFile);
    }

    EditorCall Hello => new("__hello", new(), Root, Project);
    public static bool IsOurEditor(Process p, string file)
    {
        try { return !p.HasExited && string.Equals(p.MainModule?.FileName, file, StringComparison.OrdinalIgnoreCase); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
    }

    void Check(JsonObject reply, string mode)
    {
        if (reply["projectId"]?.ToString() != Project || reply["mode"]?.ToString() != mode ||
            reply["contractVersion"]?.GetValue<int>() != Wire.Version ||
            !LocalTransport.Match(reply["editorRoot"]!.ToString(), Root) ||
            !LocalTransport.Match(reply["dataRoot"]!.ToString(), Path.Combine(Root, "data")))
            throw new EditorFault("PROJECT_MISMATCH", "The editor handshake does not match the requested project.");
        using var process = Process.GetProcessById(reply["pid"]!.GetValue<int>());
        if (!IsOurEditor(process, mode == "worker" ? workerFile : editorFile))
            throw new EditorFault("PROJECT_MISMATCH", "Unexpected executable path.");
    }

    public async Task<JsonObject> EnsureWorker(CancellationToken ct)
    {
        await workerGate.WaitAsync(ct);
        try
        {
            if (worker is null || worker.HasExited)
            {
                worker?.Dispose();
                workerPipe = "DeepEditor-Worker-" + Guid.NewGuid().ToString("N");
                var info = new ProcessStartInfo(workerFile)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Root,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    ArgumentList = { "--root", Root, "--pipe", workerPipe, "--parent", Environment.ProcessId.ToString() }
                };
                worker = Process.Start(info) ?? throw new EditorFault("START_FAILED", workerFile);
                worker.StandardInput.Close();
                worker.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (errors) { if (errors.Count >= 12) errors.RemoveAt(0); errors.Add(e.Data); } };
                worker.OutputDataReceived += (_, _) => { };
                worker.BeginOutputReadLine();
                worker.BeginErrorReadLine();
            }
            var wait = Stopwatch.StartNew();
            while (true)
            {
                if (worker.HasExited) { lock (errors) throw new EditorFault("WORKER_EXITED", string.Join("\n", errors)); }
                try
                {
                    var result = (await LocalTransport.InvokeAsync(workerPipe, "", Hello, 500, ct))!.AsObject();
                    Check(result, "worker");
                    workerSession = result["sessionId"]!.ToString();
                    return result;
                }
                catch (TimeoutException) when (wait.Elapsed < TimeSpan.FromSeconds(15)) { }
            }
        }
        finally { workerGate.Release(); }
    }

    public async Task<JsonNode?> Worker(EditorCall call, CancellationToken ct)
    {
        if (worker is null || worker.HasExited || workerSession.Length == 0) await EnsureWorker(ct);
        return await LocalTransport.InvokeAsync(workerPipe, workerSession, call, 60000, ct);
    }

    public async Task<JsonObject?> Desktop(bool launch, bool waitForStartup, CancellationToken ct, bool hasLease = false)
    {
        // Serialize startup with other launches and offline writes, including those from
        // other MCP clients. Read-only calls against an existing window need no lease.
        var current = await FindDesktop(false, waitForStartup, ct);
        if (current != null || !launch) return current;
        using var lease = hasLease ? null : await ChangeJournal.AcquireAsync(Root, ct);
        return await FindDesktop(true, true, ct);
    }

    async Task<JsonObject?> FindDesktop(bool launch, bool waitForStartup, CancellationToken ct)
    {
        // A process can be loading or busy. Never mistake a busy editor for permission to write offline.
        var watch = Stopwatch.StartNew();
        bool started = false;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var running = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(editorFile));
            int matches;
            try { matches = running.Count(p => IsOurEditor(p, editorFile)); }
            finally { foreach (var p in running) p.Dispose(); }
            if (matches > 1) throw new EditorFault("PROJECT_MISMATCH", "Multiple editors share the same executable. Resolve the duplicate sessions.");
            if (matches == 0 && !started)
            {
                if (!launch) return null;
                // This is a windowed application with an independent lifetime. A redirected
                // pipe would be closed when the originating stdio client disconnects.
                var info = new ProcessStartInfo(editorFile)
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(editorFile)!,
                    ArgumentList = { "--deepeditor-mcp-launched" }
                };
                using var p = Process.Start(info) ?? throw new EditorFault("START_FAILED", editorFile);
                started = true;
            }
            else if (matches == 0 && started) throw new EditorFault("HOST_EXITED", "Editor terminated during startup.");
            try
            {
                var ui = (await LocalTransport.InvokeAsync(DesktopPipe, "", Hello, waitForStartup ? 500 : 120, ct))!.AsObject();
                Check(ui, "desktop"); return ui;
            }
            catch (TimeoutException)
            {
                if (!waitForStartup) return null;
                if (watch.Elapsed.TotalSeconds > 90) throw new EditorFault("HOST_NOT_READY", "Editor not ready. Check its project and loading state.", true);
            }
        }
    }

    public async Task<JsonNode?> OnUi(JsonObject identity, EditorCall call, CancellationToken ct)
    {
        // A concurrent bake can briefly reserve the UI. Retry only reads, never replay a mutation.
        bool query = call.Tool is "__route" or "preview.observe" or "editor.selection" or "desktop.read";
        var elapsed = Stopwatch.StartNew();
        while (true)
        {
            try { return await LocalTransport.InvokeAsync(DesktopPipe, identity["sessionId"]!.ToString(), call, 45000, ct); }
            catch (EditorFault e) when (query && e.Code == "EDITOR_BUSY" && e.Retryable && elapsed.Elapsed.TotalSeconds < 90)
            {
                await Task.Delay(250, ct);
            }
        }
    }

    public ValueTask DisposeAsync()
    {
        worker?.Dispose();
        workerGate.Dispose();
        return ValueTask.CompletedTask;
    }
}
