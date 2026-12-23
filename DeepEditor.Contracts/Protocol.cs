using System.Text.Json;
using System.Text.Json.Nodes;
namespace DeepEditor.Contracts;

public sealed record EditorCall(string Tool, JsonObject Args, string Root, string ProjectId,
    string TaskId = "", string OperationId = "", string? BaseRevision = null)
{
    public string DataRoot => Path.Combine(Root, "data");
    public string Required(string key) => Args[key]?.GetValue<string>() is { Length: > 0 } v ? v :
        throw new EditorFault("INVALID_ARGUMENT", $"Missing {key}");
    public int Id(string key = "id") => Args[key]?.GetValue<int>() is > 0 and var id ? id :
        throw new EditorFault("INVALID_ARGUMENT", $"Missing positive {key}");
}

public sealed record ToolSpec(string Name, string Description, JsonObject Schema, bool Writes = false, string Mode = "worker")
{
    // Fields are name:type, ! marks required. The router adds task metadata.
    public static ToolSpec Define(string name, string description, string fields = "", bool writes = false, string mode = "worker")
    {
        JsonObject props = new(); JsonArray required = new();
        foreach (var part in fields.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split(':'); var key = pair[0].TrimEnd('!');
            if (pair[0].EndsWith('!')) required.Add(key);
            var kind = pair.Length > 1 ? pair[1] : "string";
            var property = new JsonObject();
            if (kind != "any") property["type"] = kind;
            if (kind == "array") property["items"] = new JsonObject();
            props[key] = property;
        }
        return new(name, description, new JsonObject { ["type"] = "object", ["properties"] = props, ["required"] = required, ["additionalProperties"] = false }, writes, mode);
    }
}
public interface IEditorToolProvider
{
    IEnumerable<ToolSpec> Tools { get; }
    Task<JsonNode?> ExecuteAsync(EditorCall call, CancellationToken ct);
}
public sealed class EditorFault(string code, string message, bool retryable = false) : Exception(message)
{
    public string Code { get; } = code;
    public bool Retryable { get; } = retryable;
}
public static class Wire
{
    public const int Version = 1;
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { MaxDepth = 128 };
    public static JsonNode? Node(object? value) => JsonSerializer.SerializeToNode(value, Json);
}
