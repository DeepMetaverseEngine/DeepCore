#nullable enable
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DeepCore.FuncData;
using DeepCore.Log;
using DeepEditor.Contracts;
using DeepMetaGame.Data;
using DeepMetaGame.Data.Template;
using DeepMetaGame.Data.ZoneEditor;
using DeepMetaGame.Tools.FuncData;
using static DeepMetaGame.Data.Template.CardTemplate;

namespace DeepMetaGame.Tools.Automation;

/// <summary>Use the same FuncTable and reverse references as the card selector in the editor.</summary>
public sealed partial class CardTools : IEditorToolProvider
{
    public IEnumerable<ToolSpec> Tools { get; } = new[]
    {
        ToolSpec.Define("card.fields", "读取词缀各列的真实类型、运算符、等级值、依赖、引用和版本。", "id!:integer"),
        ToolSpec.Define("card.impact", "沿词缀的引用核对模板中的实际绑定，返回可编辑路径、生成代码路径及失效引用。", "id!:integer"),
        ToolSpec.Define("card.bind", "双向绑定词缀列和目标字段。例如 kind=buffs、path=Abilities[1].MaxOverlay。新列须给 levels，类型从目标推断。remove=true 仅解除指定绑定。",
            "id!:integer kind! targetId!:integer path! column! levels:array operation targetRevision remove:boolean", true),
        ToolSpec.Define("card.levels", "设置 column 的完整 levels 数组，可指定 operation 为 SET/ADD/SUB/MUL/DIV。多列一起改用 columns 对象，键为列名，值为完整等级数组。各列等级数必须一致。",
            "id!:integer column levels:array columns:object operation", true),
        ToolSpec.Define("card.generate", "从项目词缀与绑定模板生成全部 Cards 源代码和 GameEditor.Code.csproj。", writes: true),
        ToolSpec.Define("card.compile", "重新生成并编译项目词缀，检查退出码及 GameEditor.Code.dll，返回产物和版本。", writes: true)
    };

    public async Task<JsonNode?> ExecuteAsync(EditorCall call, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return call.Tool switch
        {
            "card.fields" => Fields(call, TemplateTools.Load<CardTemplate>(call, call.Id())),
            "card.impact" => Impact(call, TemplateTools.Load<CardTemplate>(call, call.Id()), ct),
            "card.bind" => Bind(call),
            "card.levels" => Levels(call, ct),
            "card.generate" or "card.compile" => await Generate(call, ct),
            _ => throw new EditorFault("UNKNOWN_TOOL", call.Tool)
        };
    }

    private static EditorFault Invalid(string message) => new("INVALID_ARGUMENT", message);
    private static string Revision(EditorCall call, string kind, int id) =>
        ChangeJournal.Revision(TemplateTools.PathOf(call, kind, id));

    private static IEnumerable<(string Kind, int Id)> References(CardField field)
    {
        if (field.UsedTemplates?.References is not { } map) yield break;
        foreach (var entry in map)
            foreach (int id in entry.Value ?? [])
                yield return (TemplateTools.Kind(entry.Key), id);
    }

    private static JsonObject Fields(EditorCall call, CardTemplate card) => Wire.Node(new
    {
        id = card.ID, card.Name, revision = Revision(call, "cards", card.ID), card.OnlyForSelfTemplate,
        card.LevelsCount,
        dependencies = card.DependCards?.Select(d => new { id = d.DependCardID, level = d.DependCardLevel }),
        fields = card.Fields.Select(f => new
        {
            column = f.ColumnName, type = f.FieldType.FullName, description = f.FieldDesc, operation = f.FieldOP.ToString(),
            levels = f.Levels?.Select(c => TemplateTools.Describe(c.FieldValue)),
            references = References(f).Select(t => new { kind = t.Kind, id = t.Id })
        })
    })!.AsObject();

    // The generator only visits the reverse index of this card. Load the same graph,
    // keeping a single in-memory instance when multiple columns point at one target.
    private static void LoadTargets(EditorCall call, EditorTemplatesData data, CancellationToken ct, bool inspect = false)
    {
        // EditorTemplatesData.TryGetTemplateData uses an indexer that throws for
        // missing keys. Load each target once before asking the adapter to walk it.
        var targets = data.Cards.Values.SelectMany(c => c.Fields).SelectMany(References).Distinct().ToArray();
        foreach (var (kind, id) in targets)
        {
            ct.ThrowIfCancellationRequested();
            if (kind == "cards" && data.Cards.ContainsKey(id)) continue;
            if (inspect && (id <= 0 || !File.Exists(TemplateTools.PathOf(call, kind, id)))) continue;
            data.Put(TemplateTools.Load(call, kind, id));
        }
    }

    // Resolve only this card's fields. Other cards on the target are deliberately
    // outside the inspection, so their absence is not a generator warning.
    private sealed class Inspection(EditorTemplatesData data, CardTemplate card) : CardRuntimeAdapter
    {
        private readonly Dictionary<(Type, int), TemplateData> targets =
            data.AllTemplates().ToDictionary(t => (t.GetType(), t.ID));
        public override Logger Log { get; } = LoggerFactory.Dummy;
        public override IReadOnlyCollection<CardTemplate> AllOriginCards => [card];
        public override IReadOnlyCollection<TemplateData> GetAllTemplatesData() => targets.Values;
        public override bool TryGetOriginCard(int tableName, out CardTemplate value)
        {
            value = card;
            return tableName == card.ID;
        }
        public override bool TryGetOriginTemplate(Type templateType, int templateID, out TemplateData temp) =>
            targets.TryGetValue((templateType, templateID), out temp!);
    }

    private static IEnumerable<AffectFieldUsage> Uses(AffectBindingTemplates bindings) =>
        bindings.Affects.Values.SelectMany(a => a.Templates.Values).SelectMany(t => t.FieldsUsage);

    private static string EditablePath(string codePath) =>
        Regex.Replace(codePath, @"\.AS<[^>]+>\(\)", "").TrimStart('.');

    private static JsonObject Impact(EditorCall call, CardTemplate card, CancellationToken ct)
    {
        var data = new EditorTemplatesData();
        data.Put(card);
        LoadTargets(call, data, ct, inspect: true);
        var generator = new Inspection(data, card);
        var result = Fields(call, card);
        var bindings = Uses(generator.GenAffectBindings(card)).ToList();
        result["bindings"] = Wire.Node(bindings.Select(b =>
        {
            data.TryGetTemplateData(b.TemplateType, b.TemplateID, out var target);
            string kind = TemplateTools.Kind(b.TemplateType);
            string codePath = CardRuntimeGenerator.GetTempUmlPath(target, b);
            return new
            {
                kind, targetId = b.TemplateID, target.Name, targetRevision = Revision(call, kind, b.TemplateID),
                column = b.Field.ColumnName, path = EditablePath(codePath),
                codePath, value = TemplateTools.Describe(b.UmlNode.Value)
            };
        }));
        result["staleReferences"] = Wire.Node(card.Fields.SelectMany(f => References(f)
            .Where(t => !bindings.Any(b => b.Field == f && TemplateTools.Kind(b.TemplateType) == t.Kind && b.TemplateID == t.Id))
            .Select(t => new { column = f.ColumnName, kind = t.Kind, targetId = t.Id })));
        return result;
    }

    private static CardField FindColumn(CardTemplate card, string name) =>
        card.Fields.FirstOrDefault(f => f.ColumnName == name) ?? throw Invalid($"Unknown card column '{name}'.");

    private static void SetLevels(CardField field, JsonArray levels, string? operation)
    {
        var type = field.FieldType;
        if (operation != null)
        {
            field.FieldOP = operation switch
            {
                "SET" => FieldOperation.SET, "ADD" => FieldOperation.ADD, "SUB" => FieldOperation.SUB,
                "MUL" => FieldOperation.MUL, "DIV" => FieldOperation.DIV,
                _ => throw Invalid($"Unsupported operation '{operation}'.")
            };
        }
        if (levels.Count == 0) throw Invalid($"Empty levels for {field.ColumnName}.");
        if ((!type.IsPrimitive && !type.IsEnum && type != typeof(string)) || type == typeof(char) ||
            ((type.IsEnum || type == typeof(string) || type == typeof(bool)) && field.FieldOP != FieldOperation.SET))
            throw Invalid($"Unsupported card value type or operation: {type.Name} {field.FieldOP}.");
        field.Levels = levels.Select((node, index) =>
        {
            EditorFault Error() => Invalid($"Invalid {type.Name} for {field.ColumnName} at level {index}.");
            if (node is not JsonValue value) throw Error();
            object? parsed;
            if (type.IsEnum)
            {
                if (!Enum.TryParse(type, value.ToString(), false, out parsed) || !Enum.IsDefined(type, parsed))
                    throw Error();
            }
            else
            {
                try { parsed = value.Deserialize(type); }
                catch (JsonException) { throw Error(); }
            }
            if (parsed == null || parsed is float f && !float.IsFinite(f) || parsed is double d && !double.IsFinite(d) ||
                field.FieldOP == FieldOperation.DIV && Convert.ToDouble(parsed) == 0)
                throw Error();
            ValidateLiteral(parsed);
            return new CardFieldCell { FieldValue = parsed };
        }).ToArray();
    }

    private static void CheckSize(CardTemplate card)
    {
        if (card.Fields.Any(f => f.LevelsCount != card.LevelsCount))
            throw Invalid("All card columns must have the same level count. Change them together with columns.");
    }

    private static JsonObject Levels(EditorCall call, CancellationToken ct)
    {
        var pending = new HashSet<TemplateData>();
        var saved = TemplateTools.Mutate<CardTemplate>(call, call.Id(), card =>
        {
            if (call.Args["columns"] is JsonObject columns)
            {
                if (columns.Count == 0 || call.Args["column"] != null || call.Args["levels"] != null || call.Args["operation"] != null)
                    throw Invalid("Provide columns alone, or column and levels.");
                foreach (var (name, levels) in columns)
                    SetLevels(FindColumn(card, name), levels as JsonArray ?? throw Invalid($"Missing levels for {name}."), null);
            }
            else SetLevels(FindColumn(card, call.Required("column")),
                call.Args["levels"] as JsonArray ?? throw Invalid("Missing levels."), call.Args["operation"]?.GetValue<string>());
            CheckSize(card);
            if (card.OnlyForSelfTemplate)
            {
                var data = new EditorTemplatesData();
                data.Put(card);
                LoadTargets(call, data, ct);
                new Inspection(data, card).GenAffectBindings(card, (_, target, _, _) =>
                {
                    if (target != card) pending.Add(target);
                });
            }
        });
        var updates = new JsonArray();
        foreach (var target in pending)
            updates.Add(TemplateTools.Save(call with { BaseRevision = null }, target));
        saved["updatedTargets"] = updates;
        return saved;
    }

    private static JsonObject Bind(EditorCall call)
    {
        string kind = call.Required("kind"), path = call.Required("path"), column = call.Required("column");
        int targetId = call.Id("targetId");
        bool remove = call.Args["remove"]?.GetValue<bool>() == true;
        var card = TemplateTools.Load<CardTemplate>(call, call.Id());
        var target = kind == "cards" && targetId == card.ID ? card : TemplateTools.Load(call, kind, targetId);
        int separator = path.LastIndexOf('.');
        string member = path[(separator + 1)..];
        if (separator == 0 || TemplateTools.Resolve(target, separator < 0 ? "" : path[..separator]) is not IFuncData owner ||
            owner.GetType().IsValueType)
            throw Invalid($"'{path}' must identify a field on a FuncData object.");
        var declared = owner.GetType().GetField(member, BindingFlags.Instance | BindingFlags.Public);
        if (declared == null || declared.IsInitOnly || owner is TemplateData && member is "ID" or "EditorPath")
            throw Invalid($"Unknown or read-only field '{path}'.");
        var field = card.Fields.FirstOrDefault(f => f.ColumnName == column);
        if (field == null)
        {
            if (remove || string.IsNullOrWhiteSpace(column) || call.Args["levels"] is not JsonArray levels)
                throw Invalid($"A new column '{column}' requires levels.");
            field = new CardField { ColumnName = column, FieldType = declared.FieldType, FieldDesc = member };
            SetLevels(field, levels, call.Args["operation"]?.GetValue<string>());
            CardRuntimeAdapter.TryAddCardFieldUseage(card, field);
            CheckSize(card);
        }
        else if (call.Args["levels"] != null || call.Args["operation"] != null)
            throw Invalid("Use card.levels to edit an existing column.");
        var group = owner.Tables as FuncTableGroup ?? new FuncTableGroup();
        if (remove)
        {
            if (!group.TryGetFuncField(card.ID, member, column, out var table, out var index))
                throw Invalid($"'{path}' is not bound to '{column}'.");
            table.TryRemove(index);
            if (table.FieldsCount == 0) group.TryRemoveTable(table);
        }
        else
        {
            if (declared.FieldType != field.FieldType)
                throw Invalid($"Expected {field.FieldType.Name}, got {declared.FieldType.Name} for '{path}'.");
            group.AddField(card.ID, member, column);
        }
        owner.Tables = group.TablesCount == 0 ? null : group;

        // Rebuild only this target's references. Another field of the same template
        // can still use the column after one binding has been removed or replaced.
        var data = new EditorTemplatesData();
        data.Put(card, target);
        var bindings = new Inspection(data, card).RefreshAffectBindings([target], card, false);
        var active = Uses(bindings).Select(b => b.Field).ToHashSet();
        if (!remove && !Uses(bindings).Any(b => b.Field == field &&
            EditablePath(CardRuntimeGenerator.GetTempUmlPath(target, b)) == path))
            throw Invalid($"The generator cannot resolve '{path}'.");
        foreach (var f in card.Fields)
            if (!active.Contains(f) && f.UsedTemplates?.References is { } map && map.TryGetValue(target.GetType(), out var ids))
            {
                ids.RemoveAll(id => id == target.ID);
                if (ids.Count == 0) map.Remove(target.GetType());
            }
        var targetRevision = call.Args["targetRevision"]?.GetValue<string>();
        if (targetRevision != null && Revision(call, kind, targetId) != targetRevision)
            throw new EditorFault("REVISION_CONFLICT", $"Stale target {kind}/{targetId}.");
        var result = TemplateTools.Save(call, card);
        if (target != card) result["target"] = TemplateTools.Save(call with { BaseRevision = targetRevision }, target);
        result["bound"] = !remove;
        return result;
    }
}
