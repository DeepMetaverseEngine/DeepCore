using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DeepEditor.Contracts;
namespace DeepEditor.McpServer;

/// <summary>Write intent precedes dispatch. A lost reply never authorizes another attempt.</summary>
internal sealed class OperationStore
{
    readonly string path;
    readonly string fingerprint;
    readonly string tool;
    public static string Key(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    public OperationStore(EditorCall call)
    {
        tool = call.Tool;
        path = Path.Combine(LocalTransport.SessionDirectory(call.Root), "operations", Key(call.TaskId), Key(call.OperationId) + ".json");
        fingerprint = Key(call.Tool + "\n" + Canonical(call.Args) + "\n" + call.BaseRevision);
    }
    static string Canonical(JsonNode? v) => v switch
    {
        JsonObject obj => "{" + string.Join(",", obj.OrderBy(k => k.Key, StringComparer.Ordinal)
            .Select(x => JsonSerializer.Serialize(x.Key) + ":" + Canonical(x.Value))) + "}",
        JsonArray items => "[" + string.Join(",", items.Select(Canonical)) + "]",
        _ => v?.ToJsonString() ?? "null"
    };
    public JsonObject? Read(bool verify)
    {
        if (!File.Exists(path)) return null;
        var row = JsonNode.Parse(File.ReadAllText(path), documentOptions: new JsonDocumentOptions { MaxDepth = 128 })!.AsObject();
        if (verify && row["fingerprint"]!.ToString() != fingerprint)
            throw new EditorFault("OPERATION_CONFLICT", "This operation ID was used for a different request.");
        return row["response"]!.AsObject();
    }
    public JsonArray Receipts()
    {
        var dir = Path.GetDirectoryName(path)!;
        JsonArray items = new();
        if (Directory.Exists(dir))
            foreach (var file in Directory.EnumerateFiles(dir, "*.json").OrderBy(File.GetLastWriteTimeUtc))
            {
                var row = JsonNode.Parse(File.ReadAllText(file), documentOptions: new JsonDocumentOptions { MaxDepth = 128 })!;
                var r = row["response"]!;
                items.Add(Wire.Node(new
                {
                    tool = row["tool"],
                    at = File.GetLastWriteTimeUtc(file),
                    operationId = r["operationId"],
                    status = r["status"],
                    errorCode = r["errorCode"]
                }));
            }
        return items;
    }
    public void Save(JsonObject response)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(file, new { tool, fingerprint, response }, Wire.Json);
                file.Flush(true);
            }
            File.Move(tmp, path, true);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
}
