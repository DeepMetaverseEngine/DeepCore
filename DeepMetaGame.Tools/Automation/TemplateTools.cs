#nullable enable
using System.Text.Json.Nodes;
using System.Xml;
using DeepCore.Xml;
using DeepEditor.Contracts;
using DeepMetaGame.Data;

namespace DeepMetaGame.Tools.Automation;

public sealed partial class TemplateTools : IEditorToolProvider
{
    private const string Target = "kind! id!:integer";
    private const string Selection = Target + " path depth:integer";
    private const string Initial = " name editorPath changes:array";

    public IEnumerable<ToolSpec> Tools
    {
        get
        {
            yield return ToolSpec.Define("template.search",
                "按 ID、名字、注释或编辑器目录检索。kind 可选 " + string.Join(", ", Kinds.Keys),
                "kind query offset:integer limit:integer");
            yield return ToolSpec.Define("template.read", "按 kind/id 载入强类型模板。path 支持字段和索引，如 Attributes[0]。",
                Selection);
            yield return ToolSpec.Define("template.schema",
                "读取字段、枚举、资源及引用类型。指定 path 查询子字段或列表元素，type 为已注册子类全名。",
                "kind! id:integer path type");
            yield return ToolSpec.Define("template.references", "列出传入和传出的模板引用，包括卡牌和编辑器配置。", Target);
            yield return ToolSpec.Define("template.diff", "预览 changes 的字段差异，或用 otherId 对比同类模板。", Selection + " changes:array otherId:integer");
            yield return ToolSpec.Define("template.create", "创建指定类型及 ID 的模板，可附初始字段变更。", Target + Initial, true);
            yield return ToolSpec.Define("template.clone", "复制模板到 newId，重新分配序列号，可附字段变更。", Target + " newId!:integer" + Initial, true);
            yield return ToolSpec.Define("template.patch",
                "按序应用 changes，每项含 op、path、value。set 修改字段，add 追加，insert/remove 用 index 指定位置。多态值用 $type 指定已注册类型。",
                Target + " changes!:array", true);
            yield return ToolSpec.Define("template.move", "改变编辑器内目录，空字符串表示根目录。", Target + " editorPath!", true);
            yield return ToolSpec.Define("template.rename_id", "改用 newId，同步重映射所有已声明的模板引用。", Target + " newId!:integer", true);
            yield return ToolSpec.Define("template.delete", "删除未被其他模板及编辑器配置引用的模板。", Target, true);
            yield return ToolSpec.Define("template.generate", "从 XML 通过当前工程编解码器重新生成并回读单模板二进制。", Target, true);
            yield return ToolSpec.Define("editor.validate", "验证单个模板、整类或整个模板库的 XML 和二进制往返，可检查缺失引用。",
                "kind id:integer checkReferences:boolean");
            yield return ToolSpec.Define("editor.reopen", "绕过内存缓存从磁盘重新打开指定模板，返回版本及字段。", Selection);
        }
    }

    public Task<JsonNode?> ExecuteAsync(EditorCall call, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<JsonNode?>(Execute(call, ct));
    }

    private static JsonObject Execute(EditorCall call, CancellationToken ct)
    {
        if (call.Tool == "template.search") return Search(call, ct);
        if (call.Tool == "editor.validate") return Validate(call, ct);
        var kind = call.Required("kind");
        var args = call.Args;
        var path = args["path"]?.GetValue<string>() ?? "";
        int depth = args["depth"]?.GetValue<int>() ?? 4;
        if (call.Tool == "template.schema")
        {
            var model = args["id"] == null ? Activator.CreateInstance(TypeOf(kind))! : Load(call, kind, call.Id());
            var slot = FindSlot(model, path);
            var type = slot.Value?.GetType() ?? slot.Type;
            if (args["type"] is JsonNode requested)
            {
                var name = requested.GetValue<string>();
                type = Choices(ElementType(slot.Type) ?? slot.Type).FirstOrDefault(t => t.FullName == name)
                    ?? throw Invalid($"Not a registered subtype: {name}.");
            }
            return Schema(kind, type);
        }
        if (call.Tool == "template.create")
        {
            var created = (TemplateData)Activator.CreateInstance(TypeOf(kind))!;
            created.ID = call.Id();
            Initialize(created, args);
            return Save(call, created, true);
        }

        var data = Load(call, kind, call.Id());
        string revision = Revision(data);
        Check(call.BaseRevision, revision);
        var result = Summary(data, revision);
        switch (call.Tool)
        {
            case "template.read":
            case "editor.reopen":
                result["data"] = Describe(ReadPath(data, path), depth);
                return result;
            case "template.references":
                return References(call, data, ct);
            case "template.diff":
                return Diff(call, data, path, depth);
            case "template.clone":
                var clone = XmlUtil.CloneObject(data);
                clone.ID = call.Id("newId");
                Initialize(clone, args);
                return Save(call with { BaseRevision = null }, clone, true);
            case "template.patch":
                Apply(data, Changes(args));
                return Save(call, data);
            case "template.move":
                data.EditorPath = Folder(args);
                return Save(call, data);
            case "template.rename_id":
            case "template.delete":
                return RenameOrDelete(call, data, call.Tool == "template.rename_id", ct);
            case "template.generate":
                string xmlPath = PathOf(call, kind, data.ID);
                string binPath = ChangeJournal.RequirePath(call.Root, xmlPath + ".bin");
                var before = ChangeJournal.Revision(binPath);
                var bytes = Binary(data);
                Check(revision, ChangeJournal.Revision(xmlPath));
                ChangeJournal.WriteAllBytes(call, binPath, bytes, before);
                result["binaryRevision"] = ChangeJournal.Revision(binPath);
                result["binaryBytes"] = bytes.Length;
                return result;
            default:
                throw new EditorFault("UNKNOWN_TOOL", call.Tool);
        }
    }

    private static JsonArray Changes(JsonObject args) => args["changes"] is JsonArray { Count: > 0 } edits
        ? edits : throw Invalid("Expected non-empty changes.");

    private static void Initialize(TemplateData data, JsonObject args)
    {
        if (args["name"] is JsonNode name) data.Name = name.GetValue<string>();
        if (args.ContainsKey("editorPath")) data.EditorPath = Folder(args);
        if (args.ContainsKey("changes")) Apply(data, Changes(args));
    }

    private static string Folder(JsonObject args)
    {
        var path = args["editorPath"]?.GetValue<string>()?.Replace('\\', '/') ?? throw Invalid("Missing editorPath.");
        if (path == "") return path;
        if (path.Any(c => char.IsControl(c) || c is ';' or ':') || path.Split('/').Any(p => p is "" or "." or ".."))
            throw Invalid("Expected an editor folder such as 'Boss/Fire'.");
        return path;
    }

    private static JsonObject Search(EditorCall call, CancellationToken ct)
    {
        var args = call.Args;
        var query = args["query"]?.GetValue<string>() ?? "";
        var offset = args["offset"]?.GetValue<int>() ?? 0;
        var limit = args["limit"]?.GetValue<int>() ?? 50;
        if (offset < 0 || limit is < 1 or > 500) throw Invalid("Expected offset >= 0 and limit between 1 and 500.");
        int total = 0;
        var items = new JsonArray();
        foreach (var file in Files(call, args["kind"]?.GetValue<string>()))
        {
            ct.ThrowIfCancellationRequested();
            // Search only requires root metadata. Avoid constructing every scene,
            // event graph and project-specific ability in the library.
            using var reader = XmlReader.Create(file.Path);
            var doc = new XmlDocument();
            doc.Load(reader);
            var root = doc.DocumentElement!;
            var name = root["Name"]?.InnerText;
            var folder = root["EditorPath"]?.InnerText;
            var comment = root["Comment"]?.InnerText;
            if (query != "" && !new[] { file.Id.ToString(), name, folder, comment }.Any(s =>
                    s?.Contains(query, StringComparison.OrdinalIgnoreCase) == true)) continue;
            if (total++ < offset || items.Count >= limit) continue;
            items.Add(new JsonObject
            {
                ["kind"] = file.Kind, ["id"] = file.Id, ["name"] = name, ["editorPath"] = folder,
                ["comment"] = comment, ["revision"] = ChangeJournal.Revision(file.Path)
            });
        }
        return new JsonObject { ["total"] = total, ["offset"] = offset, ["items"] = items };
    }

    private static JsonObject Diff(EditorCall call, TemplateData data, string path, int depth)
    {
        var result = Summary(data, Revision(data));
        var before = Describe(FindSlot(data, path).Value, depth);
        if (call.Args["otherId"] != null)
        {
            if (call.Args.ContainsKey("changes")) throw Invalid("Choose otherId or changes.");
            data = Load(call, Kind(data.GetType()), call.Id("otherId"));
        }
        else Apply(data, Changes(call.Args));
        var after = Describe(FindSlot(data, path).Value, depth);
        var edits = new JsonArray();
        Compare(before, after, path);
        result["changes"] = edits;
        result["depth"] = depth;
        return result;

        void Compare(JsonNode? a, JsonNode? b, string current)
        {
            if (JsonNode.DeepEquals(a, b)) return;
            if (a is JsonObject left && b is JsonObject right)
            {
                foreach (var key in left.Select(k => k.Key).Union(right.Select(k => k.Key)))
                    Compare(left[key], right[key], current == "" ? key : current + "." + key);
            }
            else if (a is JsonArray x && b is JsonArray y)
            {
                for (int i = 0; i < Math.Max(x.Count, y.Count); i++)
                    Compare(i < x.Count ? x[i] : null, i < y.Count ? y[i] : null, $"{current}[{i}]");
            }
            else edits.Add(new JsonObject { ["path"] = current, ["before"] = a?.DeepClone(), ["after"] = b?.DeepClone() });
        }
    }

    private static JsonObject Validate(EditorCall call, CancellationToken ct)
    {
        var kind = call.Args["kind"]?.GetValue<string>();
        var checkLinks = call.Args["checkReferences"]?.GetValue<bool>() ?? false;
        var issues = new JsonArray();
        int count = 0;
        if (call.Args["id"] != null) Verify(call.Required("kind"), call.Id());
        else foreach (var file in Files(call, kind)) Verify(file.Kind, file.Id);
        return new JsonObject { ["valid"] = issues.Count == 0, ["count"] = count, ["issues"] = issues };

        void Verify(string key, int id)
        {
            ct.ThrowIfCancellationRequested();
            count++;
            try
            {
                var item = Load(call, key, id);
                var xml = XmlUtil.SaveTemplateXML(Codec, item);
                var reopened = (TemplateData)Decode(xml, item.GetType());
                if (reopened.ID != id || reopened.GetType() != item.GetType()) Report("XML round trip failed.");
                _ = Binary(reopened);
                if (checkLinks)
                    foreach (var link in Links(reopened))
                    {
                        string linked = Kind(link.Target);
                        if (!File.Exists(PathOf(call, linked, link.Id))) Report($"{link.Path} -> {linked}/{link.Id}");
                    }
            }
            catch (Exception e) when (e is not OperationCanceledException) { Report(e.Message); }

            void Report(string message) => issues.Add(new JsonObject { ["kind"] = key, ["id"] = id, ["message"] = message });
        }
    }
}
