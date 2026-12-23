#nullable enable
using System.Text.Json.Nodes;
using DeepCore.GUI.Data;
using DeepEditor.Contracts;
using DeepMetaGame.Data.GUI.Meta;
using DeepMetaGame.Data.Template;

namespace DeepMetaGame.Tools.Automation;

public sealed partial class GraphTools
{
    private sealed record ControlPath(string Path, List<UEComponentMeta> Siblings, int Index, UEComponentMeta Control);

    // Paths use the template serializer's structure. A name is only a shortcut if it is unique.
    private static IEnumerable<ControlPath> Controls(List<UEComponentMeta> controls, string path = "Forms")
    {
        for (int i = 0; i < controls.Count; i++)
        {
            string key = $"{path}[{i}]";
            var control = controls[i] ?? throw Invalid($"Null control at {key}.");
            yield return new ControlPath(key, controls, i, control);
            if (control is UEContainerMeta { Childs: not null } owner)
                foreach (var child in Controls(owner.Childs, key + ".Childs")) yield return child;
        }
    }

    private static ControlPath Locate(IEnumerable<ControlPath> items, string key)
    {
        var path = items.FirstOrDefault(n => n.Path == key);
        if (path != null) return path;
        var matches = items.Where(n => n.Control.EditorName == key).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : throw Invalid($"Unknown or ambiguous control '{key}'. Use a path from ui.tree.");
    }

    private static object Summary(ControlPath item)
    {
        var c = item.Control;
        return new
        {
            item.Path, name = c.EditorName, type = c.GetType().FullName, item.Index, c.X, c.Y, c.Z,
            c.Width, c.Height, dock = c.Dock.ToString(), anchor = c.Anchor.ToString(), c.Visible, c.Enable,
            c.DialogResult, guiLink = (c as UEFairyGUIComponentMeta)?.gui_link,
            children = (c as UEContainerMeta)?.Childs?.Count ?? 0, container = c is UEContainerMeta
        };
    }

    private static JsonObject UI(EditorCall call, BattleUITemplate data)
    {
        var items = Controls(data.Forms).ToArray();
        if (call.Tool == "ui.events")
        {
            var result = ReadEvents(call, data);
            result["bindings"] = Wire.Node(items.Where(c => !string.IsNullOrEmpty(c.Control.DialogResult) ||
                c.Control is UEFairyGUIComponentMeta || c.Control.Abilities?.Count > 0).Select(Summary));
            return result;
        }
        if (call.Tool == "ui.tree")
        {
            var result = Obj(new { data.ID, data.Name, data.SingleInstance, controls = items.Select(Summary) });
            if (call.Args["types"]?.GetValue<bool>() == true)
                result["controlTypes"] = Wire.Node(Types<UEComponentMeta>().Select(t => t.FullName));
            return result;
        }
        if (call.Tool == "ui.inspect")
        {
            var warnings = new List<string>();
            var names = new HashSet<string>();
            foreach (var item in items)
            {
                var c = item.Control;
                if (string.IsNullOrWhiteSpace(c.EditorName) || !names.Add(c.EditorName))
                    warnings.Add($"Use a path for unnamed or duplicate control {item.Path}.");
                if (!ValidLayout(c)) warnings.Add($"Invalid dimensions at {item.Path}.");
                if (c is UEFairyGUIComponentMeta f && string.IsNullOrWhiteSpace(f.gui_link))
                    warnings.Add($"Missing FairyGUI binding at {item.Path}.");
            }
            var result = Obj(new { data.ID, data.Name, controlCount = items.Length, warnings });
            result["eventValidation"] = ReadEvents(call with { Tool = "event.validate" }, data);
            if (Text(call, "control") is { } key)
            {
                var item = Locate(items, key);
                result["path"] = item.Path;
                result["control"] = TemplateTools.Describe(item.Control);
            }
            else result["controls"] = Wire.Node(items.Select(Summary));
            return result;
        }

        string action = call.Tool == "ui.control_edit" ? call.Required("action") : "update";
        ControlPath? existing = action == "add" ? null : Locate(items, call.Required("control"));
        UEComponentMeta control = existing?.Control ?? Create<UEComponentMeta>(call.Required("type"));
        switch (call.Tool)
        {
            case "ui.control_edit":
                if (action == "remove")
                {
                    existing!.Siblings.RemoveAt(existing.Index);
                    return Obj(new { removed = existing.Path, control.EditorName });
                }
                if (action is "add" or "move")
                {
                    var destination = data.Forms;
                    if (Text(call, "parent") is { Length: > 0 } name)
                    {
                        var parent = Locate(items, name);
                        if (existing != null && (parent.Path == existing.Path ||
                            parent.Path.StartsWith(existing.Path + ".", StringComparison.Ordinal)))
                            throw Invalid("Cannot place a control under itself or a descendant.");
                        if (parent.Control is not UEContainerMeta container) throw Invalid("Parent must be a container.");
                        destination = container.Childs ??= [];
                    }
                    if (existing != null) existing.Siblings.RemoveAt(existing.Index);
                    int index = call.Args["index"] == null ? destination.Count : Index(call, "index");
                    if (index > destination.Count) throw Invalid("Destination index is outside the list.");
                    destination.Insert(index, control);
                }
                else if (action != "update") throw Invalid("Unknown control action.");
                if (Text(call, "name") is { } newName) control.EditorName = newName;
                if (call.Args["changes"] != null)
                {
                    var changes = Changes(call);
                    if (changes.Any(c => RootField(c) == "Childs")) throw Invalid("Use control operations for child edits.");
                    TemplateTools.Apply(control, changes);
                }
                if (existing == null || call.Args["name"] != null ||
                    call.Args["changes"] is JsonArray edits && edits.Any(c => RootField(c) == "EditorName"))
                {
                    if (string.IsNullOrWhiteSpace(control.EditorName) ||
                        Controls(data.Forms).Count(n => n.Control.EditorName == control.EditorName) != 1)
                        throw Invalid("Supply a unique, non-empty control name.");
                }
                break;
            case "ui.layout":
                foreach (string field in new[] { "X", "Y", "Z", "Width", "Height", "Anchor", "Dock" })
                    if (call.Args[field.ToLowerInvariant()] is JsonNode value) SetField(control, field, value);
                if (call.Args["changes"] != null)
                    Apply(control, call, "X", "Y", "Z", "Width", "Height", "Anchor", "Dock", "Margin", "Padding",
                        "Layout", "DisableLayout", "DownLayout", "GaugeLayout");
                break;
            case "ui.bind":
                if (call.Args.ContainsKey("guiLink"))
                {
                    if (control is not UEFairyGUIComponentMeta fairy) throw Invalid("guiLink requires a FairyGUI component.");
                    fairy.gui_link = Text(call, "guiLink");
                }
                if (call.Args.ContainsKey("dialogResult")) control.DialogResult = Text(call, "dialogResult");
                if (call.Args["changes"] != null)
                    Apply(control, call, "gui_link", "DialogResult", "UserData", "UserTag", "Attributes", "Abilities",
                        "ReferenceGUID", "UIAssetPath", "ImageAtlas", "ImageStyle", "Font", "Text", "ToolTipText");
                break;
            default: throw Invalid("Unknown UI tool.");
        }
        if (!ValidLayout(control)) throw Invalid("Layout coordinates must be finite and dimensions nonnegative.");
        return Obj(Summary(Controls(data.Forms).Single(n => n.Control == control)));
    }

    private static bool ValidLayout(UEComponentMeta c) => float.IsFinite(c.X) && float.IsFinite(c.Y) &&
        float.IsFinite(c.Z) && float.IsFinite(c.Width) && float.IsFinite(c.Height) && c.Width >= 0 && c.Height >= 0;
}
