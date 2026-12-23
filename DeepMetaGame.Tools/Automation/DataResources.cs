#nullable enable
using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml;
using DeepCore.Xml;
using DeepEditor.Contracts;
using DeepMetaGame.Data;
using DeepMetaGame.Data.Misc;
using DeepMetaGame.Data.Template;

namespace DeepMetaGame.Tools.Automation;

public sealed partial class DataTools
{
    private static object Decode(byte[] bytes, Type expected)
    {
        var xml = new XmlDocument();
        using var reader = XmlReader.Create(new MemoryStream(bytes));
        xml.Load(reader);
        var serializer = new XmlSerializer(false) { Factory = ZoneDataFactory.Factory.PersistCodec };
        serializer.OnError += error => throw Failed(error.Message);
        var obj = serializer.XmlToObject(expected, xml);
        if (obj?.GetType() != expected) throw Failed($"Expected {expected.FullName}.");
        return obj;
    }

    private static void SaveXml(EditorCall call, string path, object value, string revision)
    {
        byte[] bytes = XmlUtil.ObjectToXmlBin(value);
        var copy = Decode(bytes, value.GetType());
        if (!XmlUtil.ObjectToXmlBin(copy).AsSpan().SequenceEqual(bytes))
            throw Failed($"Unstable configuration serialization for {path}.");
        ChangeJournal.WriteAllBytes(call, path, bytes, revision);
    }

    private static JsonNode Configuration(EditorCall call)
    {
        string name = call.Required("name");
        var type = name switch
        {
            "config" => typeof(Config),
            "config_ext" => ZoneDataFactory.Factory.CreateCommonCFG()?.GetType(),
            "config_global" => ZoneDataFactory.Factory.CreateGlobalCFG()?.GetType(),
            "terrain_definition" => typeof(TerrainDefinitionMap),
            "unit_action_definition" => typeof(UnitActionDefinitionMap),
            _ => throw Invalid($"Unknown configuration {name}.")
        } ?? throw new EditorFault("NOT_AVAILABLE", $"No project type registered for {name}.");
        var path = Under(call, call.DataRoot, name + ".xml");
        var revision = CheckedRevision(call, path);
        if (!File.Exists(path)) throw new EditorFault("NOT_FOUND", name);
        var value = Decode(File.ReadAllBytes(path), type);
        if (call.Tool == "config.patch")
        {
            if (call.Args["changes"] is not JsonArray { Count: > 0 } edits) throw Invalid("Expected nonempty changes.");
            TemplateTools.Apply(value, edits);
            SaveXml(call, path, value, revision);
            revision = ChangeJournal.Revision(path);
        }
        return new JsonObject
        {
            ["name"] = name, ["revision"] = revision,
            ["value"] = TemplateTools.Describe(value, call.Args["depth"]?.GetValue<int>() ?? 5)
        };
    }

    private static JsonNode Properties(EditorCall call)
    {
        var id = call.Required("resId");
        var path = Under(call, call.DataRoot, $"resource_properties/{DeepCore.CMD5.CalculateMD5(id)}.xml");
        string revision = CheckedRevision(call, path);
        var entry = File.Exists(path)
            ? (ResourcePropertiesTuple)Decode(File.ReadAllBytes(path), typeof(ResourcePropertiesTuple))
            : new ResourcePropertiesTuple { ResID = id, Properties = ZoneDataFactory.Factory.CreateResourceProperties() };
        if (entry.ResID != id) throw Failed($"Mismatched resource properties for {id}.");
        if (call.Args["changes"] is JsonArray edits)
        {
            if (entry.Properties == null) throw new EditorFault("NOT_AVAILABLE", "This project has no resource properties type.");
            if (edits.Count == 0) throw Invalid("Expected nonempty changes.");
            TemplateTools.Apply(entry.Properties, edits);
            SaveXml(call, path, entry, revision);
            revision = ChangeJournal.Revision(path);
        }
        return new JsonObject { ["resId"] = id, ["revision"] = revision, ["value"] = TemplateTools.Describe(entry.Properties) };
    }

    private sealed record Asset(string Id, string Path, string Source, ResourceType Type);
    private static IEnumerable<Asset> Assets(EditorCall call, CancellationToken ct)
    {
        var root = Path.Combine(call.Root, "res");
        foreach (var file in Files(root))
        {
            ct.ThrowIfCancellationRequested();
            var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (relative.StartsWith('.') || relative.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
            yield return new Asset(relative, relative, "res", ResourceType.Any);
        }
        foreach (var file in Files(Path.Combine(call.DataRoot, "resource_properties"), "*.xml"))
        {
            ct.ThrowIfCancellationRequested();
            var entry = (ResourcePropertiesTuple)Decode(File.ReadAllBytes(file), typeof(ResourcePropertiesTuple));
            yield return new Asset(entry.ResID, Path.GetRelativePath(call.Root, file), "properties", ResourceType.Any);
        }
        // Asset catalogs are game-defined. Discover them by their row contract,
        // without assuming a project-specific workbook or worksheet name.
        foreach (var file in Files(Path.Combine(call.Root, "templates", "json"), "*.json"))
        {
            ct.ThrowIfCancellationRequested();
            var text = File.ReadAllText(file);
            // Unrelated legacy tables may carry RAW literals outside JSON syntax.
            if (!text.Contains("\"AssetPath\"", StringComparison.Ordinal)) continue;
            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("Data", out var rows) ||
                rows.ValueKind != JsonValueKind.Object) continue;
            foreach (var row in rows.EnumerateObject())
            {
                if (row.Value.ValueKind != JsonValueKind.Object || !row.Value.TryGetProperty("AssetPath", out var asset)) break;
                if (asset.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(asset.GetString())) continue;
                var type = row.Value.TryGetProperty("ResType", out var field) && Enum.TryParse<ResourceType>(field.ToString(), out var t)
                    ? t : ResourceType.Any;
                yield return new Asset(row.Name, asset.GetString()!, Path.GetRelativePath(call.Root, file), type);
            }
        }
    }

    private static JsonNode? Resources(EditorCall call, CancellationToken ct)
    {
        var assets = Assets(call, ct).ToArray();
        if (call.Tool == "resource.search")
        {
            string term = call.Args["text"]?.GetValue<string>() ?? "";
            var hits = assets.Where(x => x.Id.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Path.Contains(term, StringComparison.OrdinalIgnoreCase)).OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();
            return Wire.Node(new { total = hits.Length, results = hits.Skip(Offset(call)).Take(Limit(call))
                .Select(a => new { a.Id, a.Path, a.Source, type = a.Type.ToString() }) });
        }
        var catalog = assets.Where(x => x.Source != "properties").ToLookup(a => a.Id, StringComparer.Ordinal);
        bool Matches(string id, ResourceType expected) =>
            catalog[id.Replace('\\', '/')].Any(a => (a.Type & expected) != 0);
        if (call.Tool == "resource.bind")
        {
            string path = call.Required("path"), resId = call.Required("resId");
            return TemplateTools.Mutate(call, call.Required("kind"), call.Id(), data =>
            {
                var field = AttributeAt<ResourceIDAttribute>(data, path);
                if (!Matches(resId, field.ResType)) throw Invalid($"Unknown or incompatible {field.ResType} resource {resId}.");
                TemplateTools.Apply(data, new JsonArray(new JsonObject { ["path"] = path, ["value"] = resId }));
            });
        }

        var used = new HashSet<string>(StringComparer.Ordinal);
        var problems = new List<object>();
        int templates = 0, references = 0;
        string? filter = call.Args["kind"]?.GetValue<string>();
        if (filter != null) _ = TemplateTools.TypeOf(filter);
        if (filter == null && call.Args["id"] != null) throw Invalid("Supply kind with id.");
        foreach (string dir in Directory.EnumerateDirectories(call.DataRoot).Order())
        {
            var kind = Path.GetFileName(dir);
            if (filter != null && filter != kind) continue;
            try { _ = TemplateTools.TypeOf(kind); }
            catch (EditorFault) { continue; }
            foreach (var file in Directory.EnumerateFiles(dir, "*.xml").Order())
            {
                ct.ThrowIfCancellationRequested();
                if (!int.TryParse(Path.GetFileNameWithoutExtension(file), out int id) ||
                    (call.Args["id"] != null && id != call.Id())) continue;
                var template = TemplateTools.Load(call, kind, id);
                templates++;
                foreach (var (path, value, attr) in FieldsWith<ResourceIDAttribute>(template))
                {
                    if (string.IsNullOrWhiteSpace(value)) continue;
                    references++;
                    if (!Matches(value, attr.ResType))
                        problems.Add(new { kind, id, path, resId = value, expected = attr.ResType.ToString() });
                    else used.Add(value.Replace('\\', '/'));
                }
            }
        }
        if (call.Args["id"] != null && templates == 0) throw new EditorFault("NOT_FOUND", $"{filter}/{call.Id()}");
        return Wire.Node(new { templates, references, resolved = used.Count, unresolved = problems.Count,
            problems = problems.Skip(Offset(call)).Take(Limit(call)) });
    }

    private static T AttributeAt<T>(object root, string path) where T : Attribute
    {
        int split = path.LastIndexOf('.');
        var parent = split < 0 ? root : TemplateTools.Resolve(root, path[..split]);
        var field = parent.GetType().GetField(path[(split + 1)..], BindingFlags.Public | BindingFlags.Instance);
        if (field?.FieldType != typeof(string) || field.GetCustomAttribute<T>() is not { } attribute)
            throw Invalid($"Expected a string field marked {typeof(T).Name} at {path}.");
        return attribute;
    }

    private static IEnumerable<(string Path, string? Value, T Attribute)> FieldsWith<T>(object root) where T : Attribute
    {
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        return Walk(root, "");
        IEnumerable<(string, string?, T)> Walk(object? obj, string path)
        {
            if (obj == null || obj is string or Type or Delegate || obj.GetType().IsPrimitive ||
                obj.GetType().IsEnum || !seen.Add(obj)) yield break;
            if (obj is IList list)
            {
                for (var i = 0; i < list.Count; i++)
                {
                    if (list[i] is byte or int or float or double or string) continue;
                    foreach (var item in Walk(list[i], $"{path}[{i}]")) yield return item;
                }
                yield break;
            }
            foreach (var field in obj.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (field.GetCustomAttribute<XmlSerializableAttribute>()?.NoSerialize == true) continue;
                string child = path == "" ? field.Name : $"{path}.{field.Name}";
                var value = field.GetValue(obj);
                if (field.FieldType == typeof(string) && field.GetCustomAttribute<T>() is { } attr)
                    yield return (child, (string?)value, attr);
                else foreach (var item in Walk(value, child)) yield return item;
            }
        }
    }
}
