#nullable enable
using System.Collections;
using System.Reflection;
using System.Text.Json.Nodes;
using DeepCore.Xml;
using DeepEditor.Contracts;
using DeepMetaGame.Data;
using DeepMetaGame.Data.Template;

namespace DeepMetaGame.Tools.Automation;

public sealed partial class TemplateTools
{
    private sealed record Link(Type Target, int Id, string Path, Action<int> Set);
    private sealed record Incoming(string Kind, int Id, object Data, string File, string Revision, Link[] Links);

    // Follow the same annotations as GameEditor.RenameID. Bare integer values
    // (levels, percentages, external table keys) never participate in a remap.
    private static List<Link> Links(object data)
    {
        var links = new List<Link>();
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        Walk(data, "");
        return links;

        void Many(Type type, IList list, string path)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] is int id && id > 0)
                {
                    int index = i;
                    links.Add(new Link(type, id, $"{path}[{i}]", value => list[index] = value));
                }
        }
        void Walk(object? obj, string path)
        {
            if (obj == null || obj is Type || Scalar(obj.GetType()) || !seen.Add(obj)) return;
            if (obj is CardTemplate.CardReference card)
            {
                if (card.References != null)
                    foreach (var pair in card.References)
                        if (pair.Value != null) Many(pair.Key, pair.Value, $"{path}.References[{pair.Key.FullName}]");
                return;
            }
            if (obj is IDictionary dict)
            {
                foreach (DictionaryEntry entry in dict) Walk(entry.Value, $"{path}[{entry.Key}]");
                return;
            }
            if (obj is IList list)
            {
                if (ElementType(obj.GetType()) is { } element && Scalar(element)) return;
                for (int i = 0; i < list.Count; i++) Walk(list[i], $"{path}[{i}]");
                return;
            }
            foreach (var f in Fields(obj.GetType()))
            {
                var value = f.GetValue(obj);
                if (value == null) continue;
                var next = path == "" ? f.Name : path + "." + f.Name;
                if (value is int id && id > 0 && f.GetCustomAttribute<TemplateIDAttribute>()?.TemplateType is { } single)
                    links.Add(new Link(single, id, next, v => f.SetValue(obj, v)));
                else if (value is IList ids && f.GetCustomAttribute<TemplatesIDAttribute>()?.TemplateType is { } many)
                    Many(many, ids, next);
                else Walk(value, next);
            }
        }
    }

    private static IEnumerable<Incoming> FindIncoming(EditorCall call, TemplateData target, CancellationToken ct)
    {
        string kind = Kind(target.GetType());
        string token = target.ID.ToString();
        Link[] Matches(object obj) => Links(obj).Where(l => l.Target == target.GetType() && l.Id == target.ID).ToArray();
        foreach (var file in Files(call))
        {
            ct.ThrowIfCancellationRequested();
            bool self = file.Kind == kind && file.Id == target.ID;
            if (!self && !File.ReadAllText(file.Path).Contains(token, StringComparison.Ordinal) &&
                !(file.Kind == "scenes" && File.Exists(Path.ChangeExtension(file.Path, ".host")))) continue;
            var obj = self ? target : Load(call, file.Kind, file.Id);
            var matches = Matches(obj);
            if (matches.Length != 0)
                yield return new(file.Kind, file.Id, obj, file.Path, Revision(obj), matches);
        }
        foreach (var name in new[] { "config", "config_ext", "config_global" })
        {
            var file = ChangeJournal.RequirePath(call.Root, Path.Combine(call.DataRoot, name + ".xml"));
            var revision = ChangeJournal.Revision(file);
            if (revision == ChangeJournal.Missing || !File.ReadAllText(file).Contains(token, StringComparison.Ordinal)) continue;
            var type = name switch
            {
                "config" => typeof(Config),
                "config_ext" => ZoneDataFactory.Factory.CreateCommonCFG()?.GetType(),
                _ => ZoneDataFactory.Factory.CreateGlobalCFG()?.GetType()
            };
            if (type == null) continue;
            var obj = Decode(File.ReadAllBytes(file), type);
            var matches = Matches(obj);
            if (matches.Length != 0) yield return new(name, 0, obj, file, revision, matches);
        }
    }

    private static JsonObject References(EditorCall call, TemplateData data, CancellationToken ct)
    {
        var result = Summary(data, Revision(data));
        result["outbound"] = Wire.Node(Links(data).Select(l => new
        {
            kind = Kind(l.Target), id = l.Id, path = l.Path, exists = File.Exists(PathOf(call, Kind(l.Target), l.Id))
        }));
        result["inbound"] = Wire.Node(FindIncoming(call, data, ct).SelectMany(source =>
            source.Links.Select(l => new { source.Kind, source.Id, l.Path, source.Revision })));
        return result;
    }

    private static JsonObject RenameOrDelete(EditorCall call, TemplateData data, bool rename, CancellationToken ct)
    {
        var kind = Kind(data.GetType());
        int newId = rename ? call.Id("newId") : 0;
        if (rename) EnsureFree(call, kind, newId);
        var incoming = FindIncoming(call, data, ct).ToArray();
        var external = incoming.Where(r => !ReferenceEquals(r.Data, data)).ToArray();
        if (!rename)
        {
            if (external.Length != 0)
                throw new EditorFault("TEMPLATE_REFERENCED",
                    $"{kind}/{data.ID} referenced by {external[0].Kind}/{external[0].Id} at {external[0].Links[0].Path}.");
            Drop(call, data);
            return new JsonObject { ["kind"] = kind, ["id"] = data.ID, ["deleted"] = true, ["revision"] = ChangeJournal.Missing };
        }

        foreach (var source in incoming)
            foreach (var link in source.Links) link.Set(newId);
        var other = call with { BaseRevision = null };
        int oldId = data.ID;
        var original = Load(call, kind, oldId);
        Check(Revision(data), Revision(original));
        data.ID = newId;
        var result = Persist(other, data, create: true, allocateNumbers: false);
        foreach (var source in external)
        {
            ct.ThrowIfCancellationRequested();
            if (source.Data is TemplateData template) Save(other, template);
            else
            {
                var bytes = XmlUtil.SaveTemplateXML(Codec, source.Data);
                _ = Decode(bytes, source.Data.GetType());
                ChangeJournal.WriteAllBytes(other, source.File, bytes, source.Revision);
            }
        }
        Drop(call, original);
        result["oldId"] = oldId;
        result["updatedReferences"] = incoming.Sum(r => r.Links.Length);
        return result;
    }
}
