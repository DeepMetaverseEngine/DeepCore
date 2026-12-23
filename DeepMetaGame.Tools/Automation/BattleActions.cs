#nullable enable
using DeepCore.Xml;
using DeepEditor.Contracts;
using DeepMetaGame.Data;
using DeepMetaGame.Data.Misc;
using DeepMetaGame.Data.Template;
using System.Text.Json.Nodes;
using static DeepMetaGame.Data.Misc.UnitActionDefinitionMap;

namespace DeepMetaGame.Tools.Automation;

public sealed partial class BattleTools
{
    private static void BindModel(EditArgs a, UnitInfo unit)
    {
        var resource = UnitAbility<UnitResourceAbility>(unit);
        resource.FileName = a.Text("model");
        if (a.Has("skin")) resource.SkinName = a.Text("skin", empty: true);
        resource.BodyScale = a.Number("bodyScale", resource.BodyScale, float.Epsilon);
    }

    private static void Attributes(EditArgs a, UnitInfo unit)
    {
        unit.HealthPoint = a.Int("healthPoint", unit.HealthPoint, 1);
        unit.ManaPoint = a.Int("manaPoint", unit.ManaPoint);
        unit.StaminaPoint = a.Int("staminaPoint", unit.StaminaPoint);
        unit.Weight = a.Int("weight", unit.Weight);
        unit.BodySize = a.Number("bodySize", unit.BodySize);
        unit.BodyHeight = a.Number("bodyHeight", unit.BodyHeight);
        unit.PickRange = a.Number("pickRange", unit.PickRange);
        unit.NoTouch = a.Flag("noTouch", unit.NoTouch);
        unit.IsElite = a.Flag("elite", unit.IsElite);
        if (a.Has("moveSpeed")) UnitAbility<UnitMotionAbility>(unit).MoveSpeedSEC = a.Number("moveSpeed");
    }

    private static void Skills(EditArgs a, UnitInfo unit)
    {
        var ability = UnitAbility<UnitSkillAbility>(unit);
        if (a.Has("baseSkillId"))
        {
            int id = a.Reference<SkillTemplate>("baseSkillId");
            if (ability.BaseSkillID?.SkillID != id) ability.BaseSkillID = new LaunchSkill(id);
        }
        if (a.Has("skillIds"))
            ability.Skills = a.Links<SkillTemplate, LaunchSkill>("skillIds", ability.Skills, link => link.SkillID, id => new(id));
        ability.LaunchSpellHeight = a.Number("launchHeight", ability.LaunchSpellHeight, float.MinValue);
        ability.LaunchSpellRadius = a.Number("launchRadius", ability.LaunchSpellRadius);
        if (a.Has("launchAngle")) ability.LaunchSpellAngle360 = a.Number("launchAngle", min: -360, max: 360);
    }

    private static void Animate(EditArgs a, UnitActionKeyFrame frame, bool create)
    {
        frame.DefaultState ??= new();
        if (create || a.Has("name")) frame.ActionName = a.Text("name");
        if (a.Has("layer")) frame.ActionLayer = a.Text("layer", empty: true);
        frame.TimeMS = a.Int("timeMS", frame.TimeMS, 1);
        frame.CrossFadeTimeMS = a.Int("crossFadeMS", frame.CrossFadeTimeMS);
        frame.Cycle = a.Flag("cycle", frame.Cycle);
        frame.Speed = a.Number("speed", frame.Speed, float.Epsilon);
        frame.RepeatCount = a.Int("repeatCount", frame.RepeatCount);
    }

    private static void Define(EditArgs a, UnitActionDefinitionMap map)
    {
        var state = a.Choice<UnitActionStatus>("state");
        if (state == UnitActionStatus.NA) throw Invalid("NA is not a playable action.");
        string sub = a.Text("subState", "", empty: true);
        string op = a.Text("op", "upsert");
        var entries = map.ActionMap ??= new();
        var matches = entries.Where(x => x.Action == state && (x.SubState ?? "") == sub).ToList();
        if (matches.Count > 1) throw Invalid("Ambiguous action state and subState.");
        var entry = matches.FirstOrDefault();
        if (op == "remove")
        {
            if (entry?.ActionQueue is not { Count: > 0 }) throw Invalid("Missing action.");
            int selected = a.Int("index", 0, max: entry.ActionQueue.Count - 1);
            entry.ActionQueue.RemoveAt(selected);
            if (entry.ActionQueue.Count == 0) entries.Remove(entry);
            return;
        }
        if (op != "upsert") throw Invalid("Expected upsert or remove.");
        if (entry == null)
        {
            entry = new UnitAction { Action = state, SubState = sub, ActionQueue = new() };
            entries.Add(entry);
        }
        var queue = entry.ActionQueue ??= new();
        int index = a.Int("index", 0, max: queue.Count);
        bool create = index == queue.Count;
        a.RequireInput();
        if (create) queue.Add(new());
        Animate(a, queue[index], create);
    }

    // Global actions live outside the numbered template directories. Read and
    // round-trip this one XML document, never SaveCFG() (which rewrites siblings).
    private static JsonObject GlobalAction(EditArgs a)
    {
        var call = a.Call;
        string path = ChangeJournal.RequirePath(call.Root, Path.Combine(call.DataRoot, "unit_action_definition.xml"));
        string before = ChangeJournal.Revision(path);
        if (call.BaseRevision != null && call.BaseRevision != before)
            throw new EditorFault("REVISION_CONFLICT", "Global action definitions have changed.");
        static UnitActionDefinitionMap Decode(byte[] data) =>
            (UnitActionDefinitionMap)TemplateTools.Decode(data, typeof(UnitActionDefinitionMap));
        var map = before == ChangeJournal.Missing ? new UnitActionDefinitionMap() : Decode(File.ReadAllBytes(path));
        Define(a, map);
        a.Finish();
        var codec = ZoneDataFactory.Factory.PersistCodec;
        byte[] bytes = XmlUtil.SaveTemplateXML(codec, map);
        if (!bytes.SequenceEqual(XmlUtil.SaveTemplateXML(codec, Decode(bytes))))
            throw new EditorFault("ROUND_TRIP_FAILED", "Global action definition XML round-trip failed.");
        ChangeJournal.WriteAllBytes(call, path, bytes, before);
        string revision = ChangeJournal.Revision(path);
        return new JsonObject
        {
            ["path"] = Path.GetRelativePath(call.Root, path), ["revision"] = revision,
            ["changed"] = before != revision, ["actionCount"] = map.ActionMap.Count
        };
    }

    private static void Cast(EditArgs a, SkillTemplate skill)
    {
        skill.CoolDownMS = a.Int("coolDownMS", skill.CoolDownMS);
        skill.ChantTimeMS = a.Int("chantTimeMS", skill.ChantTimeMS);
        skill.ActionSpeedRate = a.Number("actionSpeedRate", skill.ActionSpeedRate, float.Epsilon);
        skill.CostHP = a.Int("costHP", skill.CostHP);
        skill.CostMP = a.Int("costMP", skill.CostMP);
        skill.ExpectTarget = a.Choice<SkillTemplate.CastTarget>("target", skill.ExpectTarget);
        skill.AttackMustBeInRange = a.Flag("mustBeInRange", skill.AttackMustBeInRange);
        var shape = skill.AttackShape ??= new();
        shape.AShape = a.Choice<UnitActionData.AttackShape.Shape>("shape", shape.AShape);
        shape.AttackRange = a.Number("range", shape.AttackRange);
        if (a.Has("angle")) shape.AttackAngle360 = a.Number("angle", max: 360);
        shape.StripWide = a.Number("width", shape.StripWide, float.Epsilon);
        shape.OffsetRadius = a.Number("offset", shape.OffsetRadius, float.MinValue);
        if (shape.AttackRange + shape.OffsetRadius < 0) throw Invalid("Effective attack range cannot be negative.");
    }

    private static void Timeline(EditArgs a, SkillTemplate skill)
    {
        var queue = skill.ActionQueue ??= new();
        string op = a.Text("op", "set");
        bool insert = op == "insert";
        int i = a.Int("actionIndex", insert ? queue.Count : null, max: insert ? queue.Count : queue.Count - 1);
        if (op == "remove")
        {
            queue.RemoveAt(i);
            return;
        }
        if (!insert && op != "set") throw Invalid("Expected set, insert or remove.");
        if (insert) queue.Insert(i, new());
        a.RequireInput();
        var segment = queue[i];
        Animate(a, segment.Action ??= new(), insert);
        segment.TriggerNextActionWaitTimeMS = a.Int("nextWaitMS", segment.TriggerNextActionWaitTimeMS);
        CheckFrames(segment.KeyFrames, segment.TotalTimeMS);
        if (queue.Sum(item => (long)item.TotalTimeMS) > int.MaxValue)
            throw Invalid("Total action queue duration exceeds Int32 milliseconds.");
    }

    private static void CheckFrames(IEnumerable<BaseKeyFrame>? frames, int duration)
    {
        if (frames?.Any(f => f.FrameMS < 0 || (duration > 0 && f.FrameMS > duration)) == true)
            throw Invalid("Keyframe is outside the timeline.");
    }
}
