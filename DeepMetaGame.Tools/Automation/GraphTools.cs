#nullable enable
using System.Collections;
using System.Text.Json.Nodes;
using DeepCore.EventTrigger;
using DeepCore.EventTrigger.Data;
using DeepCore.GUI.Data;
using DeepEditor.Contracts;
using DeepMetaGame.Data;
using DeepMetaGame.Data.Template;
using DeepMetaGame.Data.ZoneEditor;

namespace DeepMetaGame.Tools.Automation;

/// <summary>Native event and UI operations shared by persisted templates and isolated desktop drafts.</summary>
public sealed partial class GraphTools : IEditorToolProvider
{
    private const string EventFields = "kind id!:integer eventIndex:integer";
    private const string EdgeFields = EventFields + " from! to! outPort! inPort!";
    private const string UiFields = "id!:integer";
    private const string EditFields = " action! guid type name changes:array x:integer y:integer";
    public IEnumerable<ToolSpec> Tools
    {
        get
        {
            yield return ToolSpec.Define("event.read", "Read events, graph GUIDs, links, ports, variables and legacy tree. kind defaults to unit_events. Optional zero-based eventIndex or guid limits details. types=true lists node classes.", EventFields + " guid types:boolean");
            yield return ToolSpec.Define("event.node_edit", "action add_event (name), remove_event, edit_event (changes on Name/Comment/Active/SavePath/Triggers/Conditions/Actions), add (type, optional x,y), update or remove (guid). Node changes target payload fields.", EventFields + EditFields, true);
            yield return ToolSpec.Define("event.connect", "Connect GUIDs. Use a port from event.read, e.g. @CALL#0 or @NEXT#0 to @ENTRY, @OUT to an input field.", EdgeFields, true);
            yield return ToolSpec.Define("event.disconnect", "Remove the exact edge and its reciprocal link.", EdgeFields, true);
            yield return ToolSpec.Define("event.variables", "Add, update or remove variables by zero-based index. scope=local (legacy), graph (guid), or environment (scene). Add requires type and name. Scene variables accept valueType (default IntegerValue+VALUE) and changes such as Value.Value.", EventFields + " scope index:integer valueType" + EditFields, true);
            yield return ToolSpec.Define("event.validate", "Check identifiers, variables, port compatibility, missing or non-reciprocal edges and duplicate links.", EventFields);
            yield return ToolSpec.Define("ui.tree", "List battle UI controls with paths, names, layout, bindings and child counts. types=true lists control classes.", UiFields + " types:boolean");
            yield return ToolSpec.Define("ui.control_edit", "action add (type,name,parent), update, move or remove. control and parent accept Forms[0].Childs[1] paths or unique names. Omit parent for root. index is final zero-based position. changes use template field operations.", UiFields + " action! control parent index:integer type name changes:array", true);
            yield return ToolSpec.Define("ui.layout", "Edit control x,y,z,width,height,anchor,dock and layout changes.", UiFields + " control! x:number y:number z:number width:number height:number anchor dock changes:array", true);
            yield return ToolSpec.Define("ui.bind", "Bind a control to FairyGUI gui_link, DialogResult or specific data/ability fields using changes.", UiFields + " control! guiLink dialogResult changes:array", true);
            yield return ToolSpec.Define("ui.events", "Read battle UI events and control bindings. Edit with event.* kind=guis.", UiFields + " eventIndex:integer guid types:boolean");
            yield return ToolSpec.Define("ui.inspect", "Inspect control metadata, binding and layout issues, and event diagnostics.", UiFields + " control");
        }
    }

    public static string Kind(EditorCall call) => call.Tool.StartsWith("ui.", StringComparison.Ordinal)
        ? "guis" : Text(call, "kind") ?? "unit_events";

    public Task<JsonNode?> ExecuteAsync(EditorCall call, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var kind = Kind(call);
        int id = call.Id();
        var spec = Tools.SingleOrDefault(t => t.Name == call.Tool) ?? throw Invalid("Unknown graph tool.");
        JsonObject result;
        if (spec.Writes)
        {
            JsonObject? edit = null;
            result = TemplateTools.Mutate(call, kind, id, data =>
            {
                edit = Run(call, data);
                ct.ThrowIfCancellationRequested();
            });
            result["edit"] = edit;
        }
        else
        {
            var path = TemplateTools.PathOf(call, kind, id);
            var revision = ChangeJournal.Revision(path);
            result = Run(call, TemplateTools.Load(call, kind, id));
            if (revision != ChangeJournal.Revision(path))
                throw new EditorFault("REVISION_CONFLICT", "Template changed while reading. Read it again.", true);
            result["revision"] = revision;
        }
        return Task.FromResult<JsonNode?>(result);
    }

    // The caller must supply a private copy. A failed operation must never be installed in an open editor.
    public static JsonObject Run(EditorCall call, TemplateData data)
    {
        if (data.ID != call.Id() || !TemplateTools.TypeOf(Kind(call)).IsInstanceOfType(data))
            throw Invalid("Template kind/id does not match the selected document.");
        if (call.Tool.StartsWith("ui.", StringComparison.Ordinal))
            return UI(call, (BattleUITemplate)data);
        if (call.Tool is "event.read" or "event.validate") return ReadEvents(call, data);
        var list = Events(data);
        var action = Text(call, "action");
        int index = Index(call, "eventIndex");
        if (call.Tool == "event.variables" && Text(call, "scope") == "environment")
        {
            if (data is not SceneData scene || scene.Host?.EnvironmentVars == null)
                throw Invalid("Environment variables require a scene with a host.");
            var vars = scene.Host.EnvironmentVars;
            EditVariable(call, vars, v => v.Key);
            return new() { ["environment"] = TemplateTools.Describe(vars) };
        }
        if (call.Tool == "event.node_edit" && action == "add_event")
        {
            EventDataNode created = data switch
            {
                SceneData => new ZoneEvent(),
                UnitEventTemplate => new UnitEvent(),
                BattleUITemplate => new GUIEvent(),
                CustomEventTemplateData => new UnitCustomEvent(),
                _ => throw Invalid("Unsupported event owner.")
            };
            created.Name = call.Required("name");
            index = list.Add(created);
        }
        var evt = At(list, index);
        string? guid = Text(call, "guid");
        switch (call.Tool)
        {
            case "event.node_edit" when action == "remove_event":
                list.RemoveAt(index);
                return Obj(new { eventIndex = index, removed = evt.Name });
            case "event.node_edit" when action is "add_event" or "edit_event":
                if (action == "edit_event" || call.Args["changes"] != null)
                    Apply(evt, call, "Name", "Comment", "Active", "SavePath", "Triggers", "Conditions", "Actions");
                if (evt.Actions?.Datas == null || evt.Conditions?.Datas == null || evt.Triggers?.Datas == null)
                    throw Invalid("Event action, trigger and condition lists cannot be null.");
                if (string.IsNullOrWhiteSpace(evt.Name) || list.Cast<EventDataNode>().Count(x => x.Name == evt.Name) != 1)
                    throw Invalid("Use a non-empty, unique event name.");
                break;
            case "event.variables" when Text(call, "scope") is null or "local":
                EditVariable(call, evt.EventLocalVars, v => v.Key);
                CheckKeys(LocalKeys(evt));
                break;
            case "event.variables" when Text(call, "scope") == "graph":
            case "event.node_edit":
                guid = EditNode(call, evt, call.Tool == "event.variables");
                break;
            case "event.connect":
            case "event.disconnect":
                EditLink(call, evt.Behavior.Nodes);
                break;
            default: throw Invalid("Unsupported event operation or scope.");
        }
        return Obj(new { eventIndex = index, evt.Name, guid, nodeCount = evt.Behavior.Nodes.Count,
            localVariables = LocalKeys(evt).ToArray() });
    }

    private static IList Events(TemplateData owner) => owner switch
    {
        SceneData s when s.Host?.Events != null => s.Host.Events,
        UnitEventTemplate t => t.Events,
        BattleUITemplate t => t.Events,
        CustomEventTemplateData t => t.CustomEvents,
        _ => throw Invalid("This kind does not own an event collection.")
    };

    private static EventDataNode At(IList list, int index) => index < list.Count && list[index] is EventDataNode evt
        ? evt : throw Invalid($"Event index {index} is outside the collection.");

    private static JsonObject ReadEvents(EditorCall call, TemplateData data)
    {
        var items = Events(data);
        bool validate = call.Tool == "event.validate";
        string? guid = Text(call, "guid");
        var indices = call.Args["eventIndex"] != null
            ? new[] { Index(call, "eventIndex") } : Enumerable.Range(0, items.Count);
        var events = new JsonArray();
        var errors = new List<string>();
        if (data is SceneData scene && scene.Host?.EnvironmentVars != null)
            CheckKeys(scene.Host.EnvironmentVars.Select(v => v?.Key), errors);
        CheckKeys(items.Cast<EventDataNode>().Select(e => e?.Name), errors, "event name");
        foreach (int i in indices)
        {
            var evt = At(items, i);
            var nodes = evt.Behavior?.Nodes ?? [];
            if (guid != null && !nodes.Any(n => n.GUID == guid)) continue;
            var problems = Validate(evt, nodes);
            errors.AddRange(problems.Select(p => $"events[{i}]: {p}"));
            var entry = Obj(new { eventIndex = i, evt.Name, evt.Active, evt.Comment, evt.SavePath, nodeCount = nodes.Count });
            if (!validate)
            {
                entry["nodes"] = new JsonArray(nodes.Where(n => guid == null || n.GUID == guid).Select(DescribeNode).ToArray());
                entry["localVariables"] = TemplateTools.Describe(evt.EventLocalVars);
                entry["triggers"] = TemplateTools.Describe(evt.EventTriggers);
                entry["actions"] = TemplateTools.Describe(evt.EventActions);
                entry["conditions"] = TemplateTools.Describe(evt.EventConditions);
            }
            events.Add(entry);
        }
        if (guid != null && events.Count == 0) throw Invalid("Unknown node guid.");
        var result = Obj(new { data.ID, data.Name, valid = errors.Count == 0, errors });
        result["events"] = events;
        if (!validate && data is SceneData s) result["environment"] = TemplateTools.Describe(s.Host.EnvironmentVars);
        if (call.Args["types"]?.GetValue<bool>() == true)
        {
            result["nodeTypes"] = Wire.Node(Types<EventExternalizable>().Select(t => t.FullName));
            if (data is SceneData) result["environmentTypes"] = Wire.Node(Types<IZoneEnvironmentVar>().Select(t => t.FullName));
        }
        return result;
    }

    private static string EditNode(EditorCall call, EventDataNode evt, bool variable)
    {
        var action = call.Required("action");
        if (action is not ("add" or "remove" or "update")) throw Invalid("Invalid node action.");
        var nodes = evt.Behavior.Nodes;
        EventBehaviorNode node;
        if (action == "add")
        {
            var value = Create<EventExternalizable>(call.Required("type"));
            if (variable) _ = call.Required("name");
            node = EventBehaviorNode.CreateNode(value) ?? throw Invalid("The type is not a behavior node.");
            node.GUID = Guid.NewGuid().ToString("D");
            node.Inputs = [];
            node.Outputs = [];
            node.CleanFields();
            nodes.Add(node);
        }
        else node = Find(nodes, call.Required("guid"));
        if (variable && node is not EventBehaviorLocalVar) throw Invalid("Expected a graph local variable.");
        if (action == "remove")
        {
            nodes.Remove(node);
            foreach (var other in nodes)
            {
                other.Inputs?.RemoveAll(l => l.NextGUID == node.GUID);
                other.Outputs?.RemoveAll(l => l.NextGUID == node.GUID);
            }
            return node.GUID;
        }
        if (call.Args["x"] != null) node.EditorX = call.Args["x"]!.GetValue<int>();
        if (call.Args["y"] != null) node.EditorY = call.Args["y"]!.GetValue<int>();
        if (node.EventData is EventLocalVar v && Text(call, "name") is { } name) v.Key = name;
        if (call.Args["changes"] != null)
        {
            // Linked values are persisted as edges. The native codec discards embedded port fields.
            foreach (var item in Changes(call))
            {
                var field = node.EventData.GetType().GetField(RootField(item));
                if (field != null && IsPortField(field.FieldType))
                    throw Invalid($"Use event.connect for port {field.Name}.");
            }
            TemplateTools.Apply(node.EventData, Changes(call));
        }
        if (node is EventBehaviorLocalVar) CheckKeys(LocalKeys(evt));
        return node.GUID;
    }

    private static void EditVariable<T>(EditorCall call, IList<T> list, Func<T, string> key) where T : class
    {
        var action = call.Required("action");
        T item;
        if (action == "add")
        {
            item = Create<T>(call.Required("type"));
            _ = call.Required("name");
            list.Add(item);
        }
        else
        {
            int index = Index(call, "index", required: true);
            if (index >= list.Count) throw Invalid("Invalid variable index.");
            if (action == "remove") { list.RemoveAt(index); return; }
            if (action != "update") throw Invalid("Invalid variable action.");
            item = list[index];
        }
        if (item is IZoneEnvironmentVar environment)
        {
            if (Text(call, "valueType") is { } valueType) environment.Value = Create<AbstractValue>(valueType);
            else environment.Value ??= new IntegerValue.VALUE();
        }
        if (Text(call, "name") is { } name) SetField(item, "Key", name);
        if (call.Args["changes"] != null) TemplateTools.Apply(item, Changes(call));
        if (item is IZoneEnvironmentVar { Value: null }) throw Invalid("A scene variable requires a value.");
        CheckKeys(list.Select(key));
    }

    private static IEnumerable<string> LocalKeys(EventDataNode evt) => evt.EventLocalVars.Select(v => v?.Key)
        .Concat((evt.Behavior?.Nodes ?? []).OfType<EventBehaviorLocalVar>().Select(n => n.Data?.Key))!;

    private static void CheckKeys(IEnumerable<string?> keys, List<string>? errors = null, string what = "variable key")
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var key in keys)
            if (string.IsNullOrWhiteSpace(key) || !used.Add(key))
            {
                var message = $"Empty or duplicate {what} '{key}'.";
                if (errors == null) throw Invalid(message);
                errors.Add(message);
            }
    }

    // No arbitrary assembly loading or type activation. Include built-in XML controls without message IDs.
    private static IEnumerable<Type> Types<T>() where T : class
    {
        var types = ZoneDataFactory.Factory.PersistCodec.AllTypes.Select(c => c.MessageType);
        if (typeof(T) == typeof(UEComponentMeta))
            types = types.Concat(typeof(UEComponentMeta).Assembly.GetExportedTypes());
        return types.Where(t => t != null && typeof(T).IsAssignableFrom(t) && !t.IsAbstract && !t.ContainsGenericParameters
            && t.GetConstructor(Type.EmptyTypes) != null).Distinct().OrderBy(t => t.FullName, StringComparer.Ordinal);
    }

    private static T Create<T>(string name) where T : class
    {
        var matches = Types<T>().Where(t => t.FullName == name || t.Name == name).Take(2).ToArray();
        if (matches.Length != 1) throw Invalid($"Unknown or ambiguous {typeof(T).Name} type: {name}. Use types=true.");
        return (T)Activator.CreateInstance(matches[0])!;
    }

    private static void Apply(object data, EditorCall call, params string[] allowed)
    {
        var changes = Changes(call);
        foreach (var item in changes)
            if (!allowed.Contains(RootField(item), StringComparer.Ordinal)) throw Invalid("Unsupported field for this operation.");
        TemplateTools.Apply(data, changes);
    }

    private static void SetField(object data, string field, JsonNode? value) => TemplateTools.Apply(data,
        new JsonArray(new JsonObject { ["op"] = "set", ["path"] = field, ["value"] = value?.DeepClone() }));

    private static JsonArray Changes(EditorCall call) => call.Args["changes"] is JsonArray { Count: > 0 } arr
        ? arr : throw Invalid("Supply a non-empty array of changes.");
    private static string RootField(JsonNode? change) => (change?["path"]?.GetValue<string>() ??
        throw Invalid("Missing change path.")).Split('.', '[')[0];
    private static int Index(EditorCall c, string key, bool required = false) => c.Args[key]?.GetValue<int>() switch
    {
        null when !required => 0,
        >= 0 and int index => index,
        _ => throw Invalid($"Invalid zero-based {key}.")
    };
    private static string? Text(EditorCall c, string key) => c.Args[key]?.GetValue<string>();
    private static JsonObject Obj(object value) => Wire.Node(value)!.AsObject();
    private static EditorFault Invalid(string message) => new("INVALID_ARGUMENT", message);
}
