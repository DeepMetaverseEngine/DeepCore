using DeepEditor.Contracts;
using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DeepEditor.McpServer;

internal sealed class EditorRouter(string directory) : IAsyncDisposable
{
    readonly ProjectSession session = new(directory);
    readonly SemaphoreSlim discovery = new(1, 1);
    readonly ConcurrentDictionary<(string Task, string Operation), CancellationTokenSource> active = new();
    Dictionary<string, ToolSpec>? catalog;

    static IEnumerable<ToolSpec> BuiltIns()
    {
        yield return ToolSpec.Define("editor.describe", "Identify this project, active desktop and session.");
        yield return ToolSpec.Define("editor.capabilities", "List available operations, execution modes and mutation flags.");
        yield return ToolSpec.Define("editor.attach", "Attach to the matching editor. Set launch to open it if absent.", "launch:boolean");
        yield return ToolSpec.Define("task.begin", "Allocate or resume a task identifier.", "label");
        yield return ToolSpec.Define("task.plan", "Validate a proposed call and report its execution route without editing.", "tool! arguments:object");
        yield return ToolSpec.Define("task.status", "Report file revisions and recovery state, or the stored response of an operation.");
        yield return ToolSpec.Define("task.evidence", "List changes, conflicts and persistent operation receipts.", "includeFiles:boolean offset:integer limit:integer");
        yield return ToolSpec.Define("task.cancel", "Request cancellation of active operations in this MCP session.");
        yield return ToolSpec.Define("task.recover", "Restore an interrupted task after checking every file.", "", true);
        yield return ToolSpec.Define("task.revert", "Restore all files changed by a task unless externally modified.", "", true);
    }

    static ToolSpec Publish(ToolSpec source, string mode)
    {
        var schema = source.Schema.DeepClone().AsObject();
        var props = schema["properties"]!.AsObject();
        var required = schema["required"]!.AsArray();
        foreach (var field in new[] { "taskId", "operationId", "baseRevision" })
        {
            props[field] = new JsonObject { ["type"] = "string" };
            if (field != "baseRevision" && (source.Writes || field == "taskId" && source.Name is
                "task.status" or "task.evidence" or "task.cancel"))
                required.Add(field);
        }
        return source with { Schema = schema, Mode = mode };
    }

    public async Task<IEnumerable<ToolSpec>> ListAsync(CancellationToken ct)
    {
        await discovery.WaitAsync(ct);
        try
        {
            if (catalog == null)
            {
                var hello = await session.EnsureWorker(ct);
                var worker = hello["tools"]!.Deserialize<ToolSpec[]>(Wire.Json)!;
                var desktop = JsonSerializer.Deserialize<ToolSpec[]>(await File.ReadAllBytesAsync(session.UiCatalog, ct), Wire.Json)!;
                catalog = BuiltIns().Select(s => Publish(s, "service")).Concat(worker.Select(s => Publish(s, "worker")))
                    .Concat(desktop.Select(s => Publish(s, "desktop"))).ToDictionary(s => s.Name, StringComparer.Ordinal);
            }
            return catalog.Values;
        }
        finally { discovery.Release(); }
    }

    ToolSpec Validate(string name, JsonObject args, bool planning = false)
    {
        if (!catalog!.TryGetValue(name, out var spec)) throw new EditorFault("UNSUPPORTED_TOOL", name);
        foreach (var required in spec.Schema["required"]!.AsArray())
        {
            string key = required!.ToString();
            if (planning && key is "taskId" or "operationId") continue;
            if (args[key] == null) throw new EditorFault("INVALID_ARGUMENT", "Missing " + key);
        }
        foreach (var (key, value) in args)
        {
            var prop = spec.Schema["properties"]![key] ?? throw new EditorFault("INVALID_ARGUMENT", "Unexpected argument " + key);
            var kind = value?.GetValueKind();
            bool ok = prop["type"]?.ToString() switch
            {
                "string" => kind == JsonValueKind.String,
                "integer" => kind == JsonValueKind.Number && long.TryParse(value!.ToString(), out _),
                "number" => kind == JsonValueKind.Number,
                "boolean" => kind is JsonValueKind.True or JsonValueKind.False,
                "object" => value is JsonObject,
                "array" => value is JsonArray,
                null => true,
                _ => false
            };
            if (!ok || key is "taskId" or "operationId" && (string.IsNullOrWhiteSpace(value?.ToString()) || value!.ToString().Length > 128))
                throw new EditorFault("INVALID_ARGUMENT", "Invalid " + key);
        }
        return spec;
    }

    public async Task<JsonObject> CallAsync(string name, JsonObject input, CancellationToken ct)
    {
        var task = input["taskId"]?.ToString() ?? (name == "task.begin" ? Guid.NewGuid().ToString("N") : "");
        var op = input["operationId"]?.ToString() ?? "";
        string mode = "service";
        JsonObject Reply(JsonNode? value) => Wire.Node(new { status = "succeeded", taskId = task, operationId = op, mode, result = value })!.AsObject();
        JsonObject Fail(Exception ex) => Wire.Node(new
        {
            status = "failed",
            taskId = task,
            operationId = op,
            mode,
            errorCode = (ex as EditorFault)?.Code ?? (ex is OperationCanceledException ? "CANCELLED" : "EXECUTION_FAILED"),
            message = ex.Message,
            retryable = (ex as EditorFault)?.Retryable ?? false
        })!.AsObject();
        try
        {
            await ListAsync(ct);
            var spec = Validate(name, input);
            mode = spec.Mode;
            string? revision = input["baseRevision"]?.ToString();
            input.Remove("taskId"); input.Remove("operationId"); input.Remove("baseRevision");
            var call = new EditorCall(name, input, session.Root, session.Project, task, op, revision);
            if (!spec.Writes)
            {
                (call, mode) = await Route(call, mode, ct);
                return Reply(await Dispatch(call, mode, ct));
            }
            using var cancel = CancellationTokenSource.CreateLinkedTokenSource(ct);
            if (!active.TryAdd((task, op), cancel)) throw new EditorFault("OPERATION_RUNNING", "Use task.status.", true);
            try
            {
                using var lease = await ChangeJournal.AcquireAsync(session.Root, cancel.Token);
                var store = new OperationStore(call);
                if (store.Read(true) is { } previous) return previous;
                store.Save(Wire.Node(new
                {
                    status = "pending",
                    taskId = task,
                    operationId = op,
                    mode,
                    errorCode = "OPERATION_PENDING",
                    message = "Check task.status and task.recover before proceeding."
                })!.AsObject());
                JsonObject response;
                try
                {
                    (call, mode) = await Route(call, mode, cancel.Token);
                    var value = await Write(call, mode, cancel.Token);
                    response = Reply(value);
                }
                catch (Exception e) { response = Fail(e); }
                store.Save(response);
                return response;
            }
            finally { active.TryRemove((task, op), out _); }
        }
        catch (Exception ex) { return Fail(ex); }
    }

    async Task<(EditorCall, string)> Route(EditorCall call, string mode, CancellationToken ct)
    {
        if (mode == "worker" && (call.Tool is "template.read" or "template.patch" ||
            call.Tool.StartsWith("event.", StringComparison.Ordinal) || call.Tool.StartsWith("ui.", StringComparison.Ordinal)))
        {
            var desktop = await session.Desktop(false, true, ct);
            if (desktop != null)
            {
                var probe = call with { Tool = "__route", Args = new JsonObject { ["tool"] = call.Tool, ["args"] = call.Args.DeepClone() } };
                var route = (await session.OnUi(desktop, probe, ct))?.ToString();
                if (route != null)
                {
                    if (!catalog!.TryGetValue(route, out var mapped) || mapped.Mode != "desktop" || mapped.Writes != catalog[call.Tool].Writes)
                        throw new EditorFault("PROJECT_MISMATCH", "Invalid desktop route.");
                    return (call with { Tool = route }, "desktop");
                }
            }
        }
        return (call, mode);
    }

    async Task<JsonNode?> Write(EditorCall call, string mode, CancellationToken ct)
    {
        JsonObject? guard = null;
        bool restore = call.Tool is "task.recover" or "task.revert";
        if (mode == "worker" || restore)
        {
            var desktop = await session.Desktop(false, true, ct);
            if (desktop != null)
            {
                await session.OnUi(desktop, call with
                {
                    Tool = "__beginWrite",
                    Args = new JsonObject
                    {
                        ["tool"] = call.Tool,
                        ["owner"] = Environment.ProcessId,
                        ["kind"] = call.Args["kind"]?.DeepClone(),
                        ["id"] = call.Args["id"]?.DeepClone()
                    }
                }, ct);
                guard = desktop;
            }
        }
        try
        {
            var result = await Dispatch(call, mode, ct);
            if (!restore) ChangeJournal.Complete(call);
            return result;
        }
        finally
        {
            if (guard != null) await session.OnUi(guard, call with { Tool = "__endWrite", Args = new() }, CancellationToken.None);
        }
    }

    async Task<JsonNode?> Dispatch(EditorCall call, string mode, CancellationToken ct)
    {
        var args = call.Args;
        switch (call.Tool)
        {
            case "editor.describe":
            case "editor.attach":
                var ui = await session.Desktop(args["launch"]?.GetValue<bool>() ?? false, call.Tool == "editor.attach", ct);
                ui?.Remove("tools");
                return Wire.Node(new
                {
                    projectId = session.Project,
                    editorRoot = session.Root,
                    dataRoot = call.DataRoot,
                    contractVersion = Wire.Version,
                    sessionId = session.Id,
                    desktopReady = ui != null,
                    desktop = ui
                });
            case "editor.capabilities":
                return Wire.Node(new { projectId = session.Project, tools = catalog!.Values.Select(t => new { t.Name, t.Mode, t.Writes }) });
            case "task.begin":
                return Wire.Node(new { call.TaskId, sessionId = session.Id, state = ChangeJournal.Status(call) });
            case "task.plan":
                var spec = Validate(call.Required("tool"), args["arguments"]?.AsObject() ?? new(), true);
                return Wire.Node(new
                {
                    spec.Name,
                    spec.Mode,
                    spec.Writes,
                    desktopRequired = spec.Mode == "desktop",
                    checkpoint = spec.Writes,
                    description = spec.Description
                });
            case "task.status":
                return call.OperationId.Length == 0 ? ChangeJournal.Status(call) : new OperationStore(call).Read(false)
                    ?? throw new EditorFault("OPERATION_NOT_FOUND", call.OperationId);
            case "task.evidence":
                var status = ChangeJournal.Status(call);
                status["operations"] = new OperationStore(call).Receipts();
                return status;
            case "task.cancel":
                var count = 0;
                foreach (var (key, source) in active)
                    if (key.Task == call.TaskId && (call.OperationId == "" || key.Operation == call.OperationId))
                    {
                        try { await source.CancelAsync(); count++; } catch (ObjectDisposedException) { }
                    }
                return Wire.Node(new { requested = count });
            case "task.recover":
            case "task.revert":
                var result = call.Tool == "task.revert" ? ChangeJournal.Revert(call) : ChangeJournal.Recover(call);
                if (result["status"]?.ToString() == "conflict") throw new EditorFault("REVISION_CONFLICT", result["conflicts"]!.ToJsonString());
                return result;
        }
        if (mode == "desktop") return await session.OnUi((await session.Desktop(true, true, ct, catalog![call.Tool].Writes))!, call, ct);
        return await session.Worker(call, ct);
    }

    public ValueTask DisposeAsync() => session.DisposeAsync();
}
