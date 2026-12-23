#nullable enable
using DeepEditor.Contracts;
using DeepMetaGame.Data;
using DeepMetaGame.Data.Misc;
using DeepMetaGame.Data.Template;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DeepMetaGame.Tools.Automation;

/// <summary>Shared editor commands. All template mutations use the game's registered codec.</summary>
public sealed partial class BattleTools : IEditorToolProvider
{
    private const string Animation = "name timeMS:integer layer cycle:boolean speed:number crossFadeMS:integer repeatCount:integer";
    private const string Definition = "state! subState op index:integer " + Animation;
    private const string Frame = "kind! id!:integer actionIndex:integer slot index:integer";
    private const string Timing = "lifeTimeMS:integer hitIntervalMS:integer";
    private const string Visual = "model bodyScale:number";

    public IEnumerable<ToolSpec> Tools
    {
        get
        {
            static ToolSpec Edit(string name, string description, string fields) =>
                ToolSpec.Define(name, description, "id!:integer " + fields, true);
            yield return Edit("unit.bind_model", "绑定单位模型资源键，可设置皮肤和缩放。", "model! skin bodyScale:number");
            yield return Edit("unit.actions", "编辑单位动作覆盖。按状态、子状态及从零开始的队列下标 upsert 或 remove，新增时传 name。", Definition);
            yield return Edit("unit.skills", "设置普通攻击和技能列表，保留同一技能的等级与 AI 参数。skillIds 为有序 ID 数组，空数组清空，baseSkillId 为 0 清除普攻。",
                "baseSkillId:integer skillIds:array launchHeight:number launchRadius:number launchAngle:number");
            yield return Edit("unit.attributes", "调整单位基础属性、碰撞尺寸与移动速度。",
                "healthPoint:integer manaPoint:integer staminaPoint:integer weight:integer bodySize:number bodyHeight:number pickRange:number moveSpeed:number noTouch:boolean elite:boolean");
            yield return ToolSpec.Define("action.define", "编辑全局动作定义。按状态、子状态及从零开始的队列下标 upsert 或 remove，新增时传 name。", Definition, true);
            yield return Edit("skill.cast", "设置施放条件、目标、范围、冷却和消耗。角度使用度数。",
                "coolDownMS:integer chantTimeMS:integer actionSpeedRate:number costHP:integer costMP:integer target shape range:number angle:number width:number offset:number mustBeInRange:boolean");
            yield return Edit("skill.timeline", "编辑技能动作段。op 为 set、insert 或 remove。actionIndex 从 0 开始，insert 可省略以追加，新增时传 name。",
                "op actionIndex:integer " + Animation + " nextWaitMS:integer");
            yield return ToolSpec.Define("keyframe.edit", "编辑 skills、spells 或 buffs 的时间轴。op 为 set、insert 或 remove，index 从 0 开始，技能另有 actionIndex。插入或移动须传 frameMS。指定非时间轴 slot 时只支持 remove。",
                Frame + " op frameMS:integer", true);
            yield return ToolSpec.Define("keyframe.bind", "绑定 skills、spells 或 buffs 的关键帧。slot 默认 timeline 并要求 index，技能另有 landing，法术另有 hit、explosion、last，增益另有 hit、end。buffId 和 hitSpellId 绑定攻击，selfBuffId 和 selfAuraId 作用于施法者。ID 为 0 解除绑定。",
                Frame + " spellId:integer spellCount:integer spellPattern spellAngle:number spellRepeat:integer spellIntervalMS:integer effect attack:integer hitSpellId:integer buffId:integer selfBuffId:integer selfAuraId:integer summonId:integer itemId:integer", true);
            yield return Edit("spell.trajectory", "设置法术运动模式、速度、加速度、弹道与存活时间。",
                "motion speed:number speedAdd:number acceleration:number minSpeed:number maxSpeed:number gravity:number cannonThrow distance:number lifeTimeMS:integer");
            yield return Edit("spell.hit", "设置法术命中形状、目标、次数和命中间隔。",
                "shape radius:number width:number height:number angle:number distance:number target maxHitCount:integer maxAffectUnit:integer hitIntervalMS:integer cleanHitIntervalMS:integer hitOnExplosion:boolean noTouchTimeMS:integer");
            yield return Edit("spell.effects", "设置法术模型、起止及绑定特效和朝向。特效传空字符串解除。", Visual +
                " spawnEffect destroyEffect bindingEffect targetEffect faceMotion:boolean cycle:boolean");
            yield return ToolSpec.Define("projectile.simulate", "使用编辑器抛射公式求上下两条弹道，返回米和秒。distance 为水平距离，targetHeight 为相对高度，steps 默认 32，gravity 默认 9.8。",
                "speed!:number distance!:number gravity:number targetHeight:number steps:integer");
            yield return Edit("buff.timing", "设置增益生命周期、间隔、首帧及移除条件。", Timing +
                " firstTimeEnable:boolean removeOnOwnerDead:boolean removeOnSenderRemoved:boolean removeOnSkillDeactivated:boolean");
            yield return Edit("buff.stack", "设置增益叠层上限、多实例和互斥规则。", "maxOverlay:integer duplicating:boolean exclusiveCategory:integer exclusivePriority:integer exclusiveLevel:boolean");
            yield return Edit("aura.targets", "设置光环作用范围、目标和生命周期，0 毫秒表示无限。", "range:number target lifeTimeMS:integer removeOnSkillDeactivated:boolean");
            yield return Edit("aura.effects", "绑定光环模型和有序增益 ID 数组，保留原有等级和触发率。", "model cycle:boolean buffIds:array");
            yield return Edit("item.drop", "默认设置物品生命周期、掉落金额和特效。指定 unitId 则仅编辑该单位的掉落组，groupIndex 从 0 开始，op 为 upsert 或 remove，新增时需 percent。",
                "lifeTimeMS:integer moneyMin:integer moneyMax:integer dropEffect unitId:integer groupIndex:integer op count:integer percent:number positionRange:number");
            yield return Edit("item.pickup", "设置拾取能力、冷却、次数及特效。",
                "pickTimeMS:integer coolDownMS:integer pickTimes:integer removeOnFinish:boolean continuous:boolean together:boolean playerOnly:boolean dropForAll:boolean checkBodySize:boolean pickingEffect gotEffect");
            yield return Edit("item.use", "设置物品使用能力、使用时触发的法术及增益 ID 数组和数值奖励。spellId 为 0 解除绑定。",
                "gotOnUse:boolean coolDownMS:integer useEffect spellId:integer buffIds:array addHP:integer addMP:integer addSP:integer addEXP:integer addMoney:integer");
        }
    }

    public Task<JsonNode?> ExecuteAsync(EditorCall call, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var edit = new EditArgs(call);
        JsonNode? result = call.Tool switch
        {
            "unit.bind_model" => edit.Change<UnitInfo>(BindModel),
            "unit.actions" => edit.Change<UnitInfo>((a, unit) =>
                Define(a, UnitAbility<UnitResourceAbility>(unit).OverrideActionMap ??= new())),
            "unit.skills" => edit.Change<UnitInfo>(Skills),
            "unit.attributes" => edit.Change<UnitInfo>(Attributes),
            "action.define" => GlobalAction(edit),
            "skill.cast" => edit.Change<SkillTemplate>(Cast),
            "skill.timeline" => edit.Change<SkillTemplate>(Timeline),
            "keyframe.edit" or "keyframe.bind" => KeyFrame(edit),
            "spell.trajectory" => edit.Change<SpellTemplate>(Trajectory),
            "spell.hit" => edit.Change<SpellTemplate>(Hit),
            "spell.effects" => edit.Change<SpellTemplate>(Effects),
            "projectile.simulate" => Simulate(edit),
            "buff.timing" => edit.Change<BuffTemplate>(BuffTiming),
            "buff.stack" => edit.Change<BuffTemplate>(BuffStack),
            "aura.targets" => edit.Change<AuraTemplate>(AuraTargets),
            "aura.effects" => edit.Change<AuraTemplate>(AuraEffects),
            "item.drop" when edit.Has("unitId") => edit.Change<UnitInfo>(UnitDrop, "unitId"),
            "item.drop" => edit.Change<ItemTemplate>(ItemDrop),
            "item.pickup" => edit.Change<ItemTemplate>(Pickup),
            "item.use" => edit.Change<ItemTemplate>(Use),
            _ => throw new EditorFault("UNKNOWN_TOOL", call.Tool)
        };
        return Task.FromResult<JsonNode?>(result);
    }

    private static EditorFault Invalid(string message) => new("INVALID_ARGUMENT", message);

    // Selector fields (id, slot, index) must never count as a successful edit. Check
    // consumption inside the mutation so wrong-slot or unknown options cannot be saved.
    private sealed class EditArgs(EditorCall call)
    {
        private readonly HashSet<string> pending = new(call.Args.Select(pair => pair.Key));
        public EditorCall Call => call;
        public bool Has(string key) => call.Args.ContainsKey(key);
        public void RequireInput()
        {
            if (pending.Count == 0) throw Invalid("Supply at least one editable field.");
        }
        public void Finish()
        {
            if (pending.Count != 0) throw Invalid($"Unexpected fields for {call.Tool}: {string.Join(", ", pending)}");
        }
        public JsonObject Change<T>(Action<EditArgs, T> change, string idKey = "id") where T : TemplateData
        {
            int id = Int(idKey, min: 1);
            // Named keyframe slots have already consumed op=remove and need no index.
            if (call.Tool != "keyframe.edit") RequireInput();
            return TemplateTools.Mutate<T>(call, id, data =>
            {
                change(this, data);
                Finish();
            });
        }
        private T Read<T>(string key)
        {
            pending.Remove(key);
            if (call.Args[key] is not { } value) throw Invalid($"Missing {key}.");
            try { return value.Deserialize<T>() ?? throw Invalid($"Invalid {key}."); }
            catch (JsonException) { throw Invalid($"Invalid {key}, expected {typeof(T).Name}."); }
        }
        public int Int(string key, int? fallback = null, int min = 0, int max = int.MaxValue)
        {
            if (!Has(key) && fallback.HasValue) return fallback.Value;
            int value = Read<int>(key);
            if (value < min || value > max) throw Invalid($"{key} must be in [{min}, {max}].");
            return value;
        }
        public float Number(string key, float? fallback = null, float min = 0, float max = float.MaxValue)
        {
            if (!Has(key) && fallback.HasValue) return fallback.Value;
            float value = Read<float>(key);
            if (!float.IsFinite(value) || value < min || value > max) throw Invalid($"{key} must be finite and in [{min}, {max}].");
            return value;
        }
        public bool Flag(string key, bool fallback) => Has(key) ? Read<bool>(key) : fallback;
        public string Text(string key, string? fallback = null, bool empty = false)
        {
            if (!Has(key) && fallback != null) return fallback;
            var value = Read<string>(key);
            if (empty && value.Length == 0) return value;
            if (string.IsNullOrWhiteSpace(value) || value.Any(char.IsControl))
                throw Invalid($"Invalid {key}.");
            return value;
        }
        public T Choice<T>(string key, T? fallback = null) where T : struct, Enum
        {
            if (!Has(key) && fallback.HasValue) return fallback.Value;
            var value = Text(key);
            if (!Enum.GetNames<T>().Contains(value, StringComparer.OrdinalIgnoreCase))
                throw Invalid($"{key} must be one of {string.Join(", ", Enum.GetNames<T>())}.");
            return Enum.Parse<T>(value, true);
        }
        public int Reference<T>(string key, bool clear = true) where T : TemplateData
        {
            int id = Int(key, min: clear ? 0 : 1);
            if (id > 0) _ = TemplateTools.Load<T>(call, id);
            return id;
        }
        public DeepCore.ArrayList<TLink> Links<T, TLink>(string key, IEnumerable<TLink>? current,
            Func<TLink, int> getId, Func<int, TLink> create) where T : TemplateData where TLink : class
        {
            int[] ids = Read<int[]>(key);
            if (ids.Any(id => id <= 0) || ids.Distinct().Count() != ids.Length)
                throw Invalid($"{key} must contain unique positive template IDs.");
            var result = new DeepCore.ArrayList<TLink>();
            foreach (int id in ids)
            {
                _ = TemplateTools.Load<T>(call, id);
                result.Add(current?.FirstOrDefault(link => link != null && getId(link) == id) ?? create(id));
            }
            return result;
        }
    }

    private static T GetOrAdd<T, TBase>(List<TBase> abilities) where T : TBase, new()
    {
        var found = abilities.OfType<T>().Take(2).ToList();
        if (found.Count > 1) throw Invalid($"Ambiguous ability {typeof(T).Name}.");
        if (found.Count == 1) return found[0];
        T ability = new();
        abilities.Add(ability);
        return ability;
    }

    private static T UnitAbility<T>(UnitInfo unit) where T : IUnitTemplateAbility, new() =>
        GetOrAdd<T, IUnitTemplateAbility>(unit.Abilities ??= new());

    private static LaunchEffect? Effect(EditArgs a, string key, LaunchEffect? effect)
    {
        if (!a.Has(key)) return effect;
        string name = a.Text(key, empty: true);
        if (name.Length == 0) return null;
        (effect ??= new()).Name = name;
        return effect;
    }
}
