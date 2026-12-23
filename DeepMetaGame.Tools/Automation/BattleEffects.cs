#nullable enable
using DeepCore.Geometry;
using DeepEditor.Contracts;
using DeepMetaGame.Data.Misc;
using DeepMetaGame.Data.Template;
using System.Text.Json.Nodes;

namespace DeepMetaGame.Tools.Automation;

public sealed partial class BattleTools
{
    private static void Trajectory(EditArgs a, SpellTemplate spell)
    {
        spell.MType = a.Choice<SpellTemplate.MotionType>("motion", spell.MType);
        spell.MSpeedSEC = a.Number("speed", spell.MSpeedSEC, float.MinValue);
        spell.MSpeedAdd = a.Number("speedAdd", spell.MSpeedAdd, float.MinValue);
        spell.MSpeedAcc = a.Number("acceleration", spell.MSpeedAcc, float.MinValue);
        spell.MSpeed_MIN = a.Number("minSpeed", spell.MSpeed_MIN, float.MinValue);
        spell.MSpeed_MAX = a.Number("maxSpeed", spell.MSpeed_MAX, float.MinValue);
        spell.MCannonGravitySEC = a.Number("gravity", spell.MCannonGravitySEC);
        spell.MCannonThrow = a.Choice<SpellTemplate.CannonThrow>("cannonThrow", spell.MCannonThrow);
        spell.Distance = a.Number("distance", spell.Distance);
        spell.LifeTimeMS = a.Int("lifeTimeMS", spell.LifeTimeMS);
        if (spell.MSpeed_MIN > spell.MSpeed_MAX) throw Invalid("minSpeed exceeds maxSpeed.");
        if (spell.MType == SpellTemplate.MotionType.Cannon && spell.MSpeedSEC <= 0)
            throw Invalid("Cannon must have a positive launch speed.");
        if (a.Has("lifeTimeMS")) CheckFrames(spell.KeyFrames, spell.LifeTimeMS);
    }

    private static void Hit(EditArgs a, SpellTemplate spell)
    {
        spell.BodyShape = a.Choice<SpellTemplate.Shape>("shape", spell.BodyShape);
        spell.BodySize = a.Number("radius", spell.BodySize);
        spell.RectWide = a.Number("width", spell.RectWide, float.Epsilon);
        spell.BodyHeight = a.Number("height", spell.BodyHeight);
        if (a.Has("angle")) spell.FanAngle360 = a.Number("angle", max: 360);
        spell.Distance = a.Number("distance", spell.Distance);
        spell.ExpectTarget = a.Choice<SkillTemplate.CastTarget>("target", spell.ExpectTarget);
        spell.MaxHitCount = a.Int("maxHitCount", spell.MaxHitCount);
        spell.MaxAffectUnit = a.Int("maxAffectUnit", spell.MaxAffectUnit);
        spell.HitIntervalMS = a.Int("hitIntervalMS", spell.HitIntervalMS);
        spell.CleanHitIntervalMS = a.Int("cleanHitIntervalMS", spell.CleanHitIntervalMS);
        spell.HitOnExplosion = a.Flag("hitOnExplosion", spell.HitOnExplosion);
        spell.NoTouchTimeMS = a.Int("noTouchTimeMS", spell.NoTouchTimeMS);
        if (spell.IsOnlyHitOnExplosionKeyFrame && (a.Has("hitIntervalMS") || a.Has("cleanHitIntervalMS")))
            throw Invalid("Missile and Cannon motion use the explosion slot, not interval hits.");
        if ((a.Has("hitOnExplosion") || a.Has("hitIntervalMS")) && spell.HitOnExplosion && spell.HitIntervalMS > 0)
            throw Invalid("Explosion on contact requires hitIntervalMS = 0.");
        if (a.Has("noTouchTimeMS") && spell.LifeTimeMS > 0 && spell.NoTouchTimeMS > spell.LifeTimeMS)
            throw Invalid("noTouchTimeMS exceeds the spell lifetime.");
    }

    private static void Effects(EditArgs a, SpellTemplate spell)
    {
        if (a.Has("model")) spell.FileName = a.Text("model", empty: true);
        spell.FileBodyScale = a.Number("bodyScale", spell.FileBodyScale, float.Epsilon);
        spell.ResFaceToMotion = a.Flag("faceMotion", spell.ResFaceToMotion);
        spell.IsCycAnim = a.Flag("cycle", spell.IsCycAnim);
        spell.SpawnEffect = Effect(a, "spawnEffect", spell.SpawnEffect);
        spell.DestoryEffect = Effect(a, "destroyEffect", spell.DestoryEffect);
        spell.BindingEffect = Effect(a, "bindingEffect", spell.BindingEffect);
        spell.TargetEffect = Effect(a, "targetEffect", spell.TargetEffect);
    }

    // Same launch solver as the editor's FormTestProjectile. The sampled arcs
    // describe free flight between two points and do not include scene collisions.
    private static JsonNode Simulate(EditArgs a)
    {
        double speed = a.Number("speed", min: float.Epsilon);
        double distance = a.Number("distance", min: float.Epsilon);
        double gravity = a.Number("gravity", 9.8f, float.Epsilon);
        double targetHeight = a.Number("targetHeight", 0, float.MinValue);
        int steps = a.Int("steps", 32, 1, 1024);
        a.Finish();
        if (!MotionHelper.ProjectileLaunchAngle(speed, distance, targetHeight, gravity, out double high, out double low))
            return new JsonObject { ["reachable"] = false, ["arcs"] = new JsonArray() };

        object Arc(string name, double angle)
        {
            double vx = speed * Math.Cos(angle), vz = speed * Math.Sin(angle);
            double duration = distance / vx;
            double Height(double t) => t * (vz - 0.5 * gravity * t);
            if (!double.IsFinite(duration) || duration <= 0 ||
                Math.Abs(Height(duration) - targetHeight) > 1e-5 * Math.Max(1, Math.Abs(targetHeight)))
                throw Invalid("Inputs exceed projectile solver precision.");
            var samples = Enumerable.Range(0, steps + 1).Select(i =>
            {
                double t = duration * i / steps;
                return new { t, x = t * vx, height = Height(t) };
            });
            return new { name, angleDegrees = angle * 180 / Math.PI, duration, peakHeight = Height(Math.Clamp(vz / gravity, 0, duration)), samples };
        }
        return Wire.Node(new { reachable = true, arcs = new[] { Arc("low", low), Arc("high", high) } })!;
    }

    private static void BuffTiming(EditArgs a, BuffTemplate buff)
    {
        buff.LifeTimeMS = a.Int("lifeTimeMS", buff.LifeTimeMS);
        buff.HitIntervalMS = a.Int("hitIntervalMS", buff.HitIntervalMS);
        buff.FirstTimeEnable = a.Flag("firstTimeEnable", buff.FirstTimeEnable);
        buff.IsRemoveOnOwnerDead = a.Flag("removeOnOwnerDead", buff.IsRemoveOnOwnerDead);
        buff.IsRemoveOnSenderRemoved = a.Flag("removeOnSenderRemoved", buff.IsRemoveOnSenderRemoved);
        buff.IsRemoveOnSkillDeactivated = a.Flag("removeOnSkillDeactivated", buff.IsRemoveOnSkillDeactivated);
        if (a.Has("lifeTimeMS"))
        {
            if (buff.IsEquip) throw Invalid("Permanent buffs do not use lifeTimeMS.");
            CheckFrames(buff.KeyFrames, buff.LifeTimeMS);
        }
    }

    private static void BuffStack(EditArgs a, BuffTemplate buff)
    {
        buff.IsDuplicating = a.Flag("duplicating", buff.IsDuplicating);
        buff.ExclusiveCatgory = a.Int("exclusiveCategory", buff.ExclusiveCatgory);
        buff.ExclusivePriority = a.Int("exclusivePriority", buff.ExclusivePriority, int.MinValue);
        buff.ExclusiveLevel = a.Flag("exclusiveLevel", buff.ExclusiveLevel);
        if (a.Has("maxOverlay"))
        {
            var overlay = GetOrAdd<BuffOverlayAbility, IBuffTemplateAbility>(buff.Abilities ??= new());
            overlay.MaxOverlay = a.Int("maxOverlay");
        }
    }

    private static void AuraTargets(EditArgs a, AuraTemplate aura)
    {
        aura.Range = a.Number("range", aura.Range);
        aura.ExpectTarget = a.Choice<SkillTemplate.CastTarget>("target", aura.ExpectTarget);
        aura.LifeTimeMS = a.Int("lifeTimeMS", aura.LifeTimeMS);
        aura.RemoveOnSkillDeactivated = a.Flag("removeOnSkillDeactivated", aura.RemoveOnSkillDeactivated);
    }

    private static void AuraEffects(EditArgs a, AuraTemplate aura)
    {
        if (a.Has("model")) aura.ResourceFileName = a.Text("model", empty: true);
        aura.IsCycAnim = a.Flag("cycle", aura.IsCycAnim);
        if (a.Has("buffIds"))
            aura.BindingBuffs = a.Links<BuffTemplate, LaunchBuff>("buffIds", aura.BindingBuffs, b => b.BuffID, id => new(id));
    }

    private static void UnitDrop(EditArgs a, UnitInfo unit)
    {
        string op = a.Text("op", "upsert");
        if (op is not ("upsert" or "remove")) throw Invalid("Expected upsert or remove.");
        // A dangling item reference can still be removed after its template was lost.
        int id = op == "remove" ? a.Int("id", min: 1) : a.Reference<ItemTemplate>("id", false);
        var groups = UnitAbility<UnitDropItemAbility>(unit).DropItemsSet ??= new();
        int index = a.Int("groupIndex", 0, max: groups.Count);
        if (index == groups.Count) groups.Add(new());
        var items = groups[index].DropItems ??= new();
        var candidates = items.Where(d => d.ItemTemplateID == id).ToList();
        if (candidates.Count > 1) throw Invalid("Ambiguous drop within group.");
        var item = candidates.SingleOrDefault();
        if (op == "remove")
        {
            if (item == null) throw Invalid("Drop does not exist in the selected group.");
            items.Remove(item);
            if (items.Count == 0) groups.RemoveAt(index);
            return;
        }
        a.RequireInput();
        if (item == null)
        {
            item = new DropItem { ItemTemplateID = id, DropPercent = a.Number("percent", max: 100) };
            items.Add(item);
        }
        else item.DropPercent = a.Number("percent", item.DropPercent, max: 100);
        item.DropCount = a.Int("count", item.DropCount, 1);
        item.DropPosRange = a.Number("positionRange", item.DropPosRange);
        if (items.Sum(d => (double)d.DropPercent) > 100.00001)
            throw Invalid("Combined drop percentage exceeds 100 in the selected group.");
    }

    private static void ItemDrop(EditArgs a, ItemTemplate item)
    {
        item.LifeTimeMS = a.Int("lifeTimeMS", item.LifeTimeMS);
        item.DropMoneyMin = a.Int("moneyMin", item.DropMoneyMin);
        item.DropMoneyMax = a.Int("moneyMax", item.DropMoneyMax);
        if (item.DropMoneyMin > item.DropMoneyMax) throw Invalid("moneyMin exceeds moneyMax.");
        item.DropEffect = Effect(a, "dropEffect", item.DropEffect);
    }

    private static void Pickup(EditArgs a, ItemTemplate item)
    {
        var pick = GetOrAdd<ItemPickable, IItemTemplateAbility>(item.Abilities ??= new());
        pick.PickTimeMS = a.Int("pickTimeMS", pick.PickTimeMS);
        pick.GotCoolDownTimeMS = a.Int("coolDownMS", pick.GotCoolDownTimeMS);
        pick.PickTimes = a.Int("pickTimes", pick.PickTimes, 1);
        pick.RemoveOnFinishPick = a.Flag("removeOnFinish", pick.RemoveOnFinishPick);
        pick.ContinuousPick = a.Flag("continuous", pick.ContinuousPick);
        pick.TogetherPicking = a.Flag("together", pick.TogetherPicking);
        pick.PlayerOnly = a.Flag("playerOnly", pick.PlayerOnly);
        pick.DropForAll = a.Flag("dropForAll", pick.DropForAll);
        pick.CheckItemBodySize = a.Flag("checkBodySize", pick.CheckItemBodySize);
        item.PickingEffect = Effect(a, "pickingEffect", item.PickingEffect);
        item.GotEffect = Effect(a, "gotEffect", item.GotEffect);
    }

    private static void Use(EditArgs a, ItemTemplate item)
    {
        item.GotOnUse = a.Flag("gotOnUse", item.GotOnUse);
        if (a.Has("coolDownMS") || a.Has("useEffect") || a.Has("spellId") || a.Has("buffIds"))
        {
            var use = GetOrAdd<ItemUseable, IItemTemplateAbility>(item.Abilities ??= new());
            use.UseCoolDownTimeMS = a.Int("coolDownMS", use.UseCoolDownTimeMS);
            use.UseEffect = Effect(a, "useEffect", use.UseEffect);
            if (a.Has("spellId")) use.UseSpell = SpellLink(a, "spellId", use.UseSpell);
            if (a.Has("buffIds"))
                use.UseBuffs = a.Links<BuffTemplate, LaunchBuff>("buffIds", use.UseBuffs, b => b.BuffID, id => new(id));
        }
        if (a.Has("addHP") || a.Has("addMP") || a.Has("addSP") || a.Has("addEXP") || a.Has("addMoney"))
        {
            var value = GetOrAdd<ItemUseValue, IItemTemplateAbility>(item.Abilities ??= new());
            value.AddHP = a.Int("addHP", value.AddHP, int.MinValue);
            value.AddMP = a.Int("addMP", value.AddMP, int.MinValue);
            value.AddSP = a.Int("addSP", value.AddSP, int.MinValue);
            value.AddEXP = a.Int("addEXP", value.AddEXP);
            value.AddMoney = a.Int("addMoney", value.AddMoney);
        }
    }
}
