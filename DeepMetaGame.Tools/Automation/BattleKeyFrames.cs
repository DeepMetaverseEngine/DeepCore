#nullable enable
using DeepMetaGame.Data.Misc;
using DeepMetaGame.Data.Template;
using System.Text.Json.Nodes;

namespace DeepMetaGame.Tools.Automation;

public sealed partial class BattleTools
{
    private static JsonObject KeyFrame(EditArgs a)
    {
        string kind = a.Text("kind");
        string slot = a.Text("slot", "timeline");
        bool bind = a.Call.Tool == "keyframe.bind";
        string op = bind ? "bind" : a.Text("op", "set");
        if (!bind && op is not ("insert" or "set" or "remove"))
            throw Invalid("Expected insert, set or remove.");

        int? newIndex = null;
        void EditList<T>(List<T> frames, int duration) where T : BaseKeyFrame, new()
        {
            bool insert = op == "insert";
            int index = a.Int("index", insert ? frames.Count : null, max: insert ? frames.Count : frames.Count - 1);
            if (op == "remove")
            {
                frames.RemoveAt(index);
                return;
            }
            if (bind)
            {
                Bind(a, frames[index]);
                newIndex = index;
                return;
            }
            int time = a.Int("frameMS", max: duration > 0 ? duration : int.MaxValue);
            if (insert) frames.Insert(index, new());
            T frame = frames[index];
            frame.FrameMS = time;
            // Preserve the caller's ordering of simultaneous events.
            var ordered = frames.OrderBy(x => x.FrameMS).ToArray();
            frames.Clear();
            frames.AddRange(ordered);
            newIndex = frames.IndexOf(frame);
        }

        T? Single<T>(T? frame) where T : BaseKeyFrame, new()
        {
            if (bind)
            {
                Bind(a, frame ??= new());
                return frame;
            }
            if (op != "remove") throw Invalid("Named slots support bind or remove. Use timeline to set frameMS.");
            if (frame == null) throw Invalid($"Missing {slot} frame.");
            return null;
        }

        var result = kind switch
        {
            "skills" => a.Change<SkillTemplate>((_, skill) =>
            {
                int i = a.Int("actionIndex", 0);
                if (skill.ActionQueue == null || i >= skill.ActionQueue.Count) throw Invalid("Invalid actionIndex.");
                var segment = skill.ActionQueue[i];
                if (slot == "timeline") EditList(segment.KeyFrames ??= new(), segment.TotalTimeMS);
                else if (slot == "landing") segment.JumpFallenDownKeyFrame = Single(segment.JumpFallenDownKeyFrame);
                else throw Invalid("Expected timeline or landing for skills.");
            }),
            "spells" => a.Change<SpellTemplate>((_, spell) =>
            {
                if (bind && slot == "last" && (a.Has("attack") || a.Has("hitSpellId") || a.Has("buffId")))
                    throw Invalid("The last spell frame cannot inflict damage.");
                switch (slot)
                {
                    case "timeline": EditList(spell.KeyFrames ??= new(), spell.LifeTimeMS); break;
                    case "hit": spell.HitIntervalKeyFrame = Single(spell.HitIntervalKeyFrame); break;
                    case "explosion": spell.HitOnExplosionKeyFrame = Single(spell.HitOnExplosionKeyFrame); break;
                    case "last": spell.LastKeyFrame = Single(spell.LastKeyFrame); break;
                    default: throw Invalid("Expected timeline, hit, explosion or last for spells.");
                }
            }),
            "buffs" => a.Change<BuffTemplate>((_, buff) =>
            {
                switch (slot)
                {
                    case "timeline": EditList(buff.KeyFrames ??= new(), buff.IsEquip ? 0 : buff.LifeTimeMS); break;
                    case "hit": buff.HitKeyFrame = Single(buff.HitKeyFrame); break;
                    case "end": buff.EndKeyFrame = Single(buff.EndKeyFrame); break;
                    default: throw Invalid("Expected timeline, hit or end for buffs.");
                }
            }),
            _ => throw Invalid("Expected kind skills, spells or buffs.")
        };
        if (newIndex.HasValue) result["index"] = newIndex.Value;
        result["slot"] = slot;
        return result;
    }

    private static void Bind(EditArgs a, BaseKeyFrame frame)
    {
        a.RequireInput();
        switch (frame)
        {
            case UnitActionData.KeyFrame skill:
                skill.Spell = Launch(a, skill.Spell);
                skill.Effect = Effect(a, "effect", skill.Effect);
                skill.Attack = Attack(a, skill.Attack);
                skill.Summon = Summon(a, skill.Summon);
                if (a.Has("selfBuffId")) skill.SelfBuff = Buff(a, "selfBuffId", skill.SelfBuff);
                if (a.Has("selfAuraId"))
                {
                    int id = a.Reference<AuraTemplate>("selfAuraId");
                    if (id == 0) skill.SelfAura = null;
                    else (skill.SelfAura ??= new()).AuraID = id;
                }
                break;
            case SpellTemplate.KeyFrame spell:
                spell.Spell = Launch(a, spell.Spell);
                spell.Effect = Effect(a, "effect", spell.Effect);
                spell.Attack = Attack(a, spell.Attack);
                spell.Summon = Summon(a, spell.Summon);
                break;
            case BuffTemplate.KeyFrame buff:
                buff.Spell = Launch(a, buff.Spell);
                buff.Effect = Effect(a, "effect", buff.Effect);
                buff.Attack = Attack(a, buff.Attack);
                if (a.Has("itemId"))
                {
                    int id = a.Reference<ItemTemplate>("itemId");
                    buff.Item = id == 0 ? null : new UseItem(id);
                }
                break;
            default: throw Invalid("Unsupported keyframe type.");
        }
    }

    private static LaunchSpell? Launch(EditArgs a, LaunchSpell? launch)
    {
        if (a.Has("spellId")) launch = SpellLink(a, "spellId", launch);
        if (launch == null) return null;
        launch.Count = a.Int("spellCount", launch.Count, 1);
        launch.PType = a.Choice<LaunchSpell.PosType>("spellPattern", launch.PType);
        if (a.Has("spellAngle")) launch.Angle360 = a.Number("spellAngle", max: 360);
        launch.RepeatCount = a.Int("spellRepeat", launch.RepeatCount);
        launch.RepeatIntervalMS = a.Int("spellIntervalMS", launch.RepeatIntervalMS);
        if ((a.Has("spellCount") || a.Has("spellPattern")) && !launch.MultiLaunch && launch.Count > 1)
            throw Invalid("Multiple spells require a multi-launch spellPattern.");
        if ((a.Has("spellRepeat") || a.Has("spellIntervalMS")) && launch.RepeatCount > 0 && launch.RepeatIntervalMS <= 0)
            throw Invalid("Repeated spells require a positive interval.");
        return launch;
    }

    private static LaunchSpell? SpellLink(EditArgs a, string key, LaunchSpell? launch)
    {
        int id = a.Reference<SpellTemplate>(key);
        if (id == 0) return null;
        if (a.Call.Args["kind"]?.GetValue<string>() == "spells" && id == a.Call.Id())
            throw Invalid("A spell cannot launch itself directly.");
        (launch ??= new()).SpellID = id;
        return launch;
    }

    private static LaunchBuff? Buff(EditArgs a, string key, LaunchBuff? link)
    {
        int id = a.Reference<BuffTemplate>(key);
        if (id == 0) return null;
        (link ??= new()).BuffID = id;
        return link;
    }

    private static SummonUnit? Summon(EditArgs a, SummonUnit? summon)
    {
        if (!a.Has("summonId")) return summon;
        int id = a.Reference<UnitInfo>("summonId");
        if (id == 0) return null;
        (summon ??= new()).UnitTemplateID = id;
        return summon;
    }

    private static AttackProp? Attack(EditArgs a, AttackProp? attack)
    {
        if (a.Has("attack")) (attack ??= new()).Attack = a.Int("attack");
        // AttackProp defaults to one damage. Binding an effect alone should not add damage.
        if (a.Has("buffId"))
        {
            var buff = Buff(a, "buffId", attack?.Buff);
            if (attack != null || buff != null) (attack ??= new() { Attack = 0 }).Buff = buff;
        }
        if (a.Has("hitSpellId"))
        {
            var spell = SpellLink(a, "hitSpellId", attack?.Spell);
            if (attack != null || spell != null) (attack ??= new() { Attack = 0 }).Spell = spell;
        }
        return attack;
    }
}
