#nullable enable
using System.Reflection;
using System.Text.Json.Nodes;
using DeepCore.EventTrigger;
using DeepCore.EventTrigger.Data;
using DeepEditor.Contracts;
using DeepMetaGame.Data.ZoneEditor;

namespace DeepMetaGame.Tools.Automation;

public sealed partial class GraphTools
{
    private sealed record Port(string Name, LinkDock Dock, Type Type, bool Indexed = false, bool Multiple = false);
    private static bool IsPortField(Type t) => typeof(AbstractValue).IsAssignableFrom(t) ||
        typeof(AbstractTrigger).IsAssignableFrom(t) || typeof(AbstractAction).IsAssignableFrom(t) ||
        EventBehaviorNode.IsMonoList(t, out _) || EventBehaviorNode.IsStereoList(t, out _);

    private static IEnumerable<Port> Ports(EventBehaviorNode node)
    {
        switch (node)
        {
            case EventBehaviorTrigger:
                yield return new("@LISTEN", LinkDock.Input, typeof(AbstractTrigger), Multiple: true);
                yield return new("@CALL", LinkDock.Output, typeof(AbstractAction), Indexed: true);
                break;
            case EventBehaviorAction:
                yield return new("@ENTRY", LinkDock.Input, typeof(AbstractAction), Multiple: true);
                yield return new("@NEXT", LinkDock.Output, typeof(AbstractAction), Indexed: true);
                break;
            case EventBehaviorValue:
                yield return new("@OUT", LinkDock.Output, node.EventData.GetType(), Multiple: true);
                break;
        }
        foreach (var f in node.EventData.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (EventBehaviorNode.IsStereoList(f.FieldType, out _, out var pair))
            {
                yield return new($"{f.Name}.{pair.InputName}", LinkDock.Input, pair.InputType, Indexed: true);
                var dock = typeof(AbstractValue).IsAssignableFrom(pair.OutputType) ? LinkDock.Input : LinkDock.Output;
                yield return new($"{f.Name}.{pair.OutputName}", dock, pair.OutputType, Indexed: true);
            }
            else if (IsPortField(f.FieldType))
            {
                bool indexed = EventBehaviorNode.IsMonoList(f.FieldType, out var member);
                var type = indexed ? member : f.FieldType;
                yield return new(f.Name, typeof(AbstractValue).IsAssignableFrom(type) ? LinkDock.Input : LinkDock.Output,
                    type, indexed);
            }
        }
        if (node is not (EventBehaviorTrigger or EventBehaviorAction)) yield break;
        foreach (var method in node.EventData.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (method.ReturnType == typeof(void)) continue;
            if (method.IsDefined(typeof(TriggingArgAttribute)))
                yield return new("arg:" + method.Name, LinkDock.Output,
                    typeof(AbstractValue<>).MakeGenericType(method.ReturnType), Multiple: true);
            if (node is EventBehaviorAction && method.IsDefined(typeof(ReturnValueAttribute)))
                yield return new("return:" + method.Name, LinkDock.Output,
                    typeof(AbstractValue<>).MakeGenericType(method.ReturnType), Multiple: true);
        }
    }

    private static Port? Lookup(EventBehaviorNode node, string name, LinkDock dock)
    {
        if (string.IsNullOrEmpty(name)) return null;
        int pos = name.LastIndexOf('#');
        bool indexed = pos != -1;
        if (indexed)
        {
            // Limit sparse slots before the runtime expands a list using the index.
            if (!int.TryParse(name[(pos + 1)..], out int index) || index is < 0 or > 4095 ||
                name[(pos + 1)..] != index.ToString()) return null;
            name = name[..pos];
        }
        return Ports(node).FirstOrDefault(p => p.Dock == dock && p.Name == name &&
            (p.Indexed == indexed || (!indexed && name is "@NEXT" or "@CALL")));
    }

    private static EventBehaviorNode Find(List<EventBehaviorNode> nodes, string guid)
    {
        var matches = nodes.Where(n => n.GUID == guid).Take(2).ToList();
        return matches.Count == 1 ? matches[0] : throw Invalid($"Unknown or duplicated node {guid}.");
    }

    // Stereo ports can store an input inside Outputs. Dock, not the containing list, identifies direction.
    private static IEnumerable<LinkOption> Links(EventBehaviorNode node) => (node.Inputs ?? [])
        .Concat(node.Outputs ?? []).Where(l => l != null && !string.IsNullOrEmpty(l.NextGUID));

    private static JsonObject DescribeNode(EventBehaviorNode n)
    {
        var node = Obj(new
        {
            guid = n.GUID, type = n.EventData?.GetType().FullName, role = n.GetType().Name,
            x = n.EditorX, y = n.EditorY, n.EditorTag, n.EditorARGB,
            ports = n.EventData == null ? null : Ports(n).Select(p => new
            {
                name = p.Name + (p.Indexed ? "#0" : ""), dock = p.Dock.ToString(), type = p.Type.ToString(),
                p.Indexed, p.Multiple
            }),
            links = Links(n).Select(l => new
            {
                port = l.OwnerFieldName, dock = l.OwnerFieldState.ToString(),
                peer = l.NextGUID, peerPort = l.NextFieldName
            })
        });
        if (n.EventData != null) node["data"] = TemplateTools.Describe(n.EventData);
        return node;
    }

    private static bool Compatible(EventBehaviorNode source, Port? output, EventBehaviorNode target, Port? input)
    {
        if (output == null || input == null || source == target) return false;
        if (input.Name is "@ENTRY" or "@LISTEN")
            return output.Type.IsInstanceOfType(target.EventData);
        if (input.Indexed && output.Name.StartsWith("arg:", StringComparison.Ordinal) ||
            input.Indexed && output.Name.StartsWith("return:", StringComparison.Ordinal))
            return false; // Runtime method resolution is only available for scalar fields.
        return input.Type.IsAssignableFrom(output.Type);
    }

    private static void EditLink(EditorCall call, List<EventBehaviorNode> nodes)
    {
        var source = Find(nodes, call.Required("from"));
        var target = Find(nodes, call.Required("to"));
        string output = call.Required("outPort"), input = call.Required("inPort");
        bool IsEdge(LinkOption l) => l.OwnerFieldName == output && l.NextGUID == target.GUID && l.NextFieldName == input;
        bool IsReverse(LinkOption l) => l.OwnerFieldName == input && l.NextGUID == source.GUID && l.NextFieldName == output;
        if (call.Tool == "event.disconnect")
        {
            if (!Links(source).Any(IsEdge) && !Links(target).Any(IsReverse)) throw Invalid("The edge does not exist.");
            source.Outputs?.RemoveAll(IsEdge);
            source.Inputs?.RemoveAll(IsEdge);
            target.Outputs?.RemoveAll(IsReverse);
            target.Inputs?.RemoveAll(IsReverse);
            return;
        }
        var outPort = Lookup(source, output, LinkDock.Output);
        var inPort = Lookup(target, input, LinkDock.Input);
        if (!Compatible(source, outPort, target, inPort)) throw Invalid("Missing or incompatible ports.");
        if (Links(source).Any(IsEdge) || Links(target).Any(IsReverse) ||
            !outPort!.Multiple && Links(source).Any(l => l.OwnerFieldName == output) ||
            !inPort!.Multiple && Links(target).Any(l => l.OwnerFieldName == input))
            throw Invalid("Port already connected. Disconnect the previous edge first.");

        if (WouldCycle(nodes, source, target))
            throw Invalid("The new edge creates a cycle. Use explicit loop actions instead.");
        source.Outputs ??= [];
        target.Inputs ??= [];
        source.Outputs.RemoveAll(l => l.OwnerFieldName == output && string.IsNullOrEmpty(l.NextGUID));
        target.Inputs.RemoveAll(l => l.OwnerFieldName == input && string.IsNullOrEmpty(l.NextGUID));
        target.Outputs?.RemoveAll(l => l.OwnerFieldName == input && string.IsNullOrEmpty(l.NextGUID));
        EventBehaviorNode.SetToField(source, output, LinkDock.Output, target, input, LinkDock.Input);
        // Match STFieldStereo*'s storage for dynamic options so GUI re-opening can reconstruct the slot.
        if (input.Contains('.') && input.Contains('#'))
        {
            target.Outputs ??= [];
            target.Outputs.Add(target.Inputs[^1]);
            target.Inputs.RemoveAt(target.Inputs.Count - 1);
        }
    }

    private static bool WouldCycle(List<EventBehaviorNode> nodes, EventBehaviorNode source, EventBehaviorNode target)
    {
        var visited = new HashSet<string>();
        var pending = new Stack<string>();
        pending.Push(target.GUID);
        while (pending.TryPop(out var guid))
        {
            if (guid == source.GUID) return true;
            if (!visited.Add(guid)) continue;
            var n = Find(nodes, guid);
            foreach (var link in Links(n).Where(l => l.OwnerFieldState == LinkDock.Output)) pending.Push(link.NextGUID);
        }
        return false;
    }

    private static List<string> Validate(EventDataNode evt, List<EventBehaviorNode> nodes)
    {
        var errors = new List<string>();
        CheckKeys(LocalKeys(evt), errors);
        var lookup = new Dictionary<string, EventBehaviorNode>();
        foreach (var node in nodes)
        {
            if (node == null || node.EventData == null || !Guid.TryParse(node.GUID, out _) ||
                !lookup.TryAdd(node.GUID, node)) errors.Add($"Invalid or duplicate node '{node?.GUID}'.");
        }
        foreach (var node in lookup.Values)
        {
            var visited = new HashSet<(string, string, string)>();
            var occupied = new HashSet<string>();
            foreach (var l in Links(node))
            {
                string label = $"{node.GUID}.{l.OwnerFieldName} -> {l.NextGUID}.{l.NextFieldName}";
                if (!visited.Add((l.OwnerFieldName, l.NextGUID, l.NextFieldName))) errors.Add($"Duplicate link {label}");
                if (!lookup.TryGetValue(l.NextGUID, out var other)) { errors.Add($"Missing node for {label}"); continue; }
                if (l.OwnerFieldState == l.NextFieldState || !Links(other).Any(back => back.NextGUID == node.GUID &&
                    back.NextFieldName == l.OwnerFieldName && back.OwnerFieldName == l.NextFieldName &&
                    l.OwnerFieldState == back.NextFieldState && l.NextFieldState == back.OwnerFieldState))
                    errors.Add($"Invalid reciprocal link {label}");
                var port = Lookup(node, l.OwnerFieldName, l.OwnerFieldState);
                if (port is { Multiple: false } && !occupied.Add(l.OwnerFieldName)) errors.Add($"Port already in use {label}");
                if (l.OwnerFieldState == LinkDock.Output &&
                    !Compatible(node, port, other, Lookup(other, l.NextFieldName, LinkDock.Input)))
                    errors.Add($"Invalid ports {label}");
            }
        }
        return errors;
    }
}
