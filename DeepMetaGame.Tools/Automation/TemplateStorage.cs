#nullable enable
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using System.Xml;
using DeepCore;
using DeepCore.Reflection;
using DeepCore.Xml;
using DeepEditor;
using DeepEditor.Contracts;
using DeepMetaGame.Data;
using DeepMetaGame.Data.Template;
using DeepMetaGame.Data.ZoneEditor;

namespace DeepMetaGame.Tools.Automation;

public sealed partial class TemplateTools
{
    private static readonly Dictionary<string, Type> Kinds = new()
    {
        ["units"] = typeof(UnitInfo), ["skills"] = typeof(SkillTemplate), ["spells"] = typeof(SpellTemplate),
        ["buffs"] = typeof(BuffTemplate), ["auras"] = typeof(AuraTemplate), ["items"] = typeof(ItemTemplate),
        ["unit_events"] = typeof(UnitEventTemplate), ["cards"] = typeof(CardTemplate),
        ["guis"] = typeof(BattleUITemplate), ["scenes"] = typeof(SceneData)
    };
    private static DeepCore.IO.IExternalizableFactory Codec => ZoneDataFactory.Factory.PersistCodec;
    private static EditorFault Invalid(string message) => new("INVALID_ARGUMENT", message);
    public static string Kind(Type type) => Kinds.FirstOrDefault(p => p.Value == type).Key
        ?? throw Invalid($"Unsupported template type {type.FullName}.");
    public static Type TypeOf(string kind) => Kinds.GetValueOrDefault(kind)
        ?? throw Invalid($"Unknown kind '{kind}'. Choose {string.Join(", ", Kinds.Keys)}.");

    public static string PathOf(EditorCall call, string kind, int id)
    {
        _ = TypeOf(kind);
        if (id <= 0) throw Invalid("Expected positive template id.");
        return ChangeJournal.RequirePath(call.Root, Path.Combine(call.DataRoot, kind, id + ".xml"));
    }

    private static IEnumerable<(string Kind, int Id, string Path)> Files(EditorCall call, string? kind = null)
    {
        if (kind != null) _ = TypeOf(kind);
        foreach (var key in Kinds.Keys)
        {
            if (kind != null && key != kind) continue;
            string dir = Path.GetDirectoryName(PathOf(call, key, 1))!;
            if (!Directory.Exists(dir)) continue;
            foreach (var path in Directory.EnumerateFiles(dir, "*.xml").Order(StringComparer.Ordinal))
                if (int.TryParse(Path.GetFileNameWithoutExtension(path), out var id) && id > 0)
                    yield return (key, id, ChangeJournal.RequirePath(call.Root, path));
        }
    }

    private static void Check(string? expected, string actual)
    {
        if (expected != null && expected != actual)
            throw new EditorFault("REVISION_CONFLICT", $"Expected {expected}, current revision {actual}.");
    }

    // Keep the revision observed by Load even when a domain tool edits several
    // templates and the caller only supplied the primary object's baseRevision.
    private sealed record Source(string Path, string Revision, string? HostRevision);
    private static readonly ConditionalWeakTable<TemplateData, Source> Sources = new();

    public static object Decode(byte[] bytes, Type type)
    {
        // Same codec and XmlSerializer as EditorRuntime.LoadXmlNode. In automation
        // the default "log and continue" would silently drop invalid custom fields.
        using var reader = XmlReader.Create(new MemoryStream(bytes));
        var xml = new XmlDocument();
        xml.Load(reader);
        var serializer = new XmlSerializer(false) { Factory = Codec };
        serializer.OnError += error => throw new EditorFault("INVALID_TEMPLATE", error.Message);
        return serializer.XmlToObject(type, xml) ?? throw new EditorFault("INVALID_TEMPLATE", type.Name);
    }

    public static T Load<T>(EditorCall call, int id) where T : TemplateData =>
        (T)Load(call, Kind(typeof(T)), id);

    public static TemplateData Load(EditorCall call, string kind, int id)
    {
        string path = PathOf(call, kind, id);
        var revision = ChangeJournal.Revision(path);
        if (revision == ChangeJournal.Missing) throw new EditorFault("NOT_FOUND", $"{kind}/{id}");
        var data = (TemplateData)Decode(File.ReadAllBytes(path), TypeOf(kind));
        if (data.ID != id || data.GetType() != TypeOf(kind))
            throw new EditorFault("INVALID_TEMPLATE", $"Template identity does not match {kind}/{id}.");
        string? hostRevision = null;
        if (data is SceneData scene)
        {
            var host = ChangeJournal.RequirePath(call.Root, Path.ChangeExtension(path, ".host"));
            hostRevision = ChangeJournal.Revision(host);
            if (hostRevision != ChangeJournal.Missing)
                scene.Host = (SceneData.SceneHostData)Decode(File.ReadAllBytes(host), typeof(SceneData.SceneHostData));
            Check(hostRevision, ChangeJournal.Revision(host));
        }
        Check(revision, ChangeJournal.Revision(path));
        Sources.Add(data, new Source(path, revision, hostRevision));
        return data;
    }

    private static string Revision(TemplateData data) => Sources.GetValue(data,
        _ => throw Invalid("Expected a loaded template.")).Revision;

    public static JsonObject Mutate<T>(EditorCall call, int id, Action<T> edit) where T : TemplateData =>
        Mutate(call, Kind(typeof(T)), id, t => edit((T)t));

    public static JsonObject Mutate(EditorCall call, string kind, int id, Action<TemplateData> edit)
    {
        var data = Load(call, kind, id);
        Check(call.BaseRevision, Revision(data));
        var folder = data.EditorPath;
        edit(data);
        if (data.ID != id || data.EditorPath != folder) throw Invalid("Use template.rename_id or template.move.");
        return Save(call, data);
    }

    private static JsonObject Summary(TemplateData data, string revision) => new()
    {
        ["kind"] = Kind(data.GetType()), ["id"] = data.ID, ["name"] = data.Name,
        ["editorPath"] = data.EditorPath, ["revision"] = revision
    };

    public static void NumberNewObjects(EditorCall call, TemplateData data)
    {
        var used = new HashSet<uint>();
        if (!PropertyUtil.CollectFieldTypeValues<SerialData>(data).Any(item =>
                item.SerialNumber == 0 || !used.Add(item.SerialNumber))) return;
        // Existing objects must come first, so the allocator never reassigns a
        // number owned by an unchanged template. Avoid decoding files without SNs.
        var all = new List<TemplateData>();
        foreach (var file in Files(call))
        {
            if (file.Id == data.ID && file.Kind == Kind(data.GetType())) continue;
            if (File.ReadAllText(file.Path).Contains("<mSN", StringComparison.Ordinal) ||
                file.Kind == "scenes" && File.Exists(Path.ChangeExtension(file.Path, ".host")))
                all.Add(Load(call, file.Kind, file.Id));
        }
        all.Add(data);
        SerialData.GenAllSerialNumber(all, data);
    }

    private static byte[] Binary(TemplateData data)
    {
        var bytes = EditorRuntime.SaveBinNode(Codec, data);
        using var stream = new DeepCore.IO.MemoryStream(bytes);
        var read = new DeepCore.IO.InputStream(stream, Codec).GetObjAny();
        if (read is not TemplateData reopened || reopened.ID != data.ID || reopened.GetType() != data.GetType())
            throw new EditorFault("ROUND_TRIP_FAILED", $"Binary template {data.ID} could not be reopened.");
        return bytes;
    }

    private static void UpdateIndex(EditorCall call, string kind, int oldId, int newId)
    {
        var file = ChangeJournal.RequirePath(call.Root, Path.Combine(call.DataRoot, kind, "dir.list"));
        var before = ChangeJournal.Revision(file);
        byte[] bytes = before == ChangeJournal.Missing ? [] : File.ReadAllBytes(file);
        var bom = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble);
        var text = Encoding.UTF8.GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));
        var newline = text.Contains("\r\n") || text.Length == 0 ? "\r\n" : "\n";
        var lines = text.Split(newline).ToList();
        if (lines[^1] == "") lines.RemoveAt(lines.Count - 1);
        // DataManagerPanel uses an empty path in dir.list. EditorPath in XML is authoritative.
        if (oldId > 0) lines.RemoveAll(s => s.EndsWith(";" + oldId, StringComparison.Ordinal));
        if (newId > 0 && !lines.Any(s => s.EndsWith(";" + newId, StringComparison.Ordinal)))
            lines.Add(";" + newId);
        string updated = (bom ? "\uFEFF" : "") + string.Concat(lines.Select(s => s + newline));
        ChangeJournal.WriteAllBytes(call, file, Encoding.UTF8.GetBytes(updated), before);
    }

    private static void EnsureFree(EditorCall call, string kind, int id)
    {
        var path = PathOf(call, kind, id);
        if (File.Exists(path) || File.Exists(path + ".bin") ||
            kind == "scenes" && File.Exists(Path.ChangeExtension(path, ".host")))
            throw new EditorFault("ALREADY_EXISTS", $"{kind}/{id}");
    }

    public static JsonObject Save(EditorCall call, TemplateData data, bool create = false) =>
        Persist(call, data, create, allocateNumbers: true);

    private static JsonObject Persist(EditorCall call, TemplateData data, bool create, bool allocateNumbers)
    {
        var kind = Kind(data.GetType());
        var path = PathOf(call, kind, data.ID);
        var bin = ChangeJournal.RequirePath(call.Root, path + ".bin");
        var before = ChangeJournal.Revision(path);
        var binBefore = ChangeJournal.Revision(bin);
        Check(call.BaseRevision, before);
        if (create) EnsureFree(call, kind, data.ID);
        else if (before == ChangeJournal.Missing) throw new EditorFault("NOT_FOUND", path);
        Sources.TryGetValue(data, out var source);
        if (!create && source != null)
        {
            if (source.Path != path) throw Invalid("Template identity changed. Use template.rename_id.");
            Check(source.Revision, before);
        }
        if (allocateNumbers) NumberNewObjects(call, data);
        var binary = Binary(data);
        var xml = XmlUtil.SaveTemplateXML(Codec, data);
        var preview = (TemplateData)Decode(xml, data.GetType());
        if (preview.ID != data.ID || preview.Name != data.Name || preview.EditorPath != data.EditorPath)
            throw new EditorFault("ROUND_TRIP_FAILED", $"Template {kind}/{data.ID} could not be reopened.");
        if (data is SceneData scene)
        {
            var host = ChangeJournal.RequirePath(call.Root, Path.ChangeExtension(path, ".host"));
            var hostBefore = ChangeJournal.Revision(host);
            if (!create) Check(source?.HostRevision, hostBefore);
            if (hostBefore != ChangeJournal.Missing)
                ChangeJournal.WriteAllBytes(call, host, XmlUtil.SaveTemplateXML(Codec, scene.Host), hostBefore);
        }
        ChangeJournal.WriteAllBytes(call, path, xml, before);
        ChangeJournal.WriteAllBytes(call, bin, binary, binBefore);
        if (create) UpdateIndex(call, kind, 0, data.ID);
        var reopened = Load(call, kind, data.ID);
        var revision = Revision(reopened);
        Sources.AddOrUpdate(data, Sources.GetValue(reopened, _ => throw Invalid("Missing source.")));
        return Summary(reopened, revision);
    }

    private static void Drop(EditorCall call, TemplateData data)
    {
        var kind = Kind(data.GetType());
        var path = PathOf(call, kind, data.ID);
        void DeleteFile(string file, string? expected = null)
        {
            file = ChangeJournal.RequirePath(call.Root, file);
            var revision = ChangeJournal.Revision(file);
            Check(expected, revision);
            if (revision == ChangeJournal.Missing) return;
            ChangeJournal.Expect(call, file, ChangeJournal.Missing);
            Check(revision, ChangeJournal.Revision(file));
            File.Delete(file);
        }
        DeleteFile(path, Revision(data));
        DeleteFile(path + ".bin");
        if (data is SceneData && Sources.TryGetValue(data, out var source))
            DeleteFile(Path.ChangeExtension(path, ".host"), source.HostRevision);
        UpdateIndex(call, kind, data.ID, 0);
    }
}
