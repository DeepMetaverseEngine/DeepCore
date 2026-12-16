# 实作一关带成长的防守战

目标是看见一条完整的因果关系。主角在出生区域出现，发射法术击中敌人，击杀或拾取使经验达到阈值，升级改变下一次施放，清场后进入下一波。先在一个区域跑通，再扩大场景。以下数值来自课件的练习，模板 ID、公式、资源名和阵营由项目决定。

## 1　先让两名单位站在正确位置

- 在编辑器建场景，按[场景与资源绑定](editor-unity.md)选地形与显示资源。给出生区域加 `PlayerStartAbilityData`，指定 `TestActorTemplateID` 和 `START_Force`。先放一个敌对、可受击的固定单位，确认两者在射程内且没有地形遮挡。
- 主角的单位模板要有模型、动作映射、警戒与索敌配置、可用技能引用。敌方先给足生命，便于多次观察命中，随后再调低生命验证击杀。想排除自动索敌干扰时，用一次明确的施放请求验证。
- 保存并重开。记录场景 ID、主角与敌人模板 ID、两者在本局的对象 ID。相同模板可以生成多个对象，命中记录按对象区分。敌方无需跟着主角一起获得成长。

## 2　把施放、运动和命中拆开

| 在哪里配置 | 练习值 | 应观察到什么 |
| --- | --- | --- |
| `SkillTemplate` | `CoolDownMS=1000`，使用普通冷却。`AttackShapeRange=50`，检查额外偏移。`ActionQueue` 第一段 `Action.TimeMS=200` | 有效目标触发动作，动作结束与再次可用分开计时 |
| 该动作的 `KeyFrames` | 在 0 ms 的 `UnitActionData.KeyFrame.Spell` 引用一个法术，`LaunchPercent=100`、`Count=1`、`RepeatCount=0` | 本次施放创建一枚法术。核对实际对象 ID 和发射时间 |
| `SpellTemplate` | `MType=Straight`、`MSpeedSEC=50`、`LifeTimeMS=2000`，设置合适的 `BodyShape` 和敌对过滤 | 法术按自己的时钟移动。技能射程限制施放资格，法术还能运动多久另由寿命、碰撞和移除条件决定 |
| 法术的命中关键帧 | `HitOnExplosion=false`、`HitIntervalMS=0`、`CleanHitIntervalMS=0`，`OnceHitKeyFrame.Attack` 填项目可造成伤害的攻击，`MaxHitCount=1` | 目标生命减少，单枚法术至多成功计入一次受击。命中特效可单独配置 |

排查时从 `DeepMetaGame.Data/Template/Template.Skill.cs` 和 `Template.Spell.cs` 读数据，从 `DeepMetaGame.Host/Instance/InstanceZone.UnitAttack.cs` 的 `SkillLaunchSpell` 追实例创建，再看 `InstanceSpell/InstanceSpell.New.cs` 的 `affectToSingle`。单目标分支中，只有特效而没有成功的攻击时，不能据特效推断扣血或命中计数。可对照[施放时序](../../deepcore-battle-authoring/references/skills.md)和[法术生命周期](../../deepcore-battle-authoring/references/spells.md)。

**改一种效果时只动一层。** 改轨迹看 `MType`，改判定范围看 `BodyShape`，持续区域用正的 `HitIntervalMS`。跟踪、抛物线、射线、连锁或命中后再发子法术先查[运动类型](../../deepcore-battle-authoring/references/spell-motion.md)，核对目标要求和终止条件。减速、冻结、持续恢复等附着状态用 [Buff](../../deepcore-battle-authoring/references/buffs.md)，检查持续时间、叠加和移除。随施加者移动的范围增益另看[光环](../../deepcore-battle-authoring/references/auras.md)。

## 3　让一次升级只改一项能力

先把技能发射帧的 `PType` 设为 `POS_TYPE_FAN`（值 3）。`Count` 和 `Angle360` 的编辑条件是 `MultiLaunch`，默认单发时面板可能隐藏这两项。用固定值试发成功后，再创建两张 `CardTemplate`。在词缀表中声明目标模板类型、ID、字段和值，把目标模板中**那一段动作的那一帧**或目标法术的具体成员绑定到对应字段。按项目流程生成或刷新卡牌运行数据。

| 词缀 | 目标与运算 | 课件的等级索引 0、1、2 | 观察方法 |
| --- | --- | --- | --- |
| 散射 | 技能发射帧 `LaunchSpell.Count` 与 `Angle360`，均 SET | 数量 1、2、3，角度 1°、5°、10° | 记录下一次同一批的法术实例个数和初始方向 |
| 穿透 | 法术模板 `MaxHitCount`，SET | 1、2、3 | 将两个敌人排在同一路径上，单发对照命中的对象和生命变化 |

- **数量显示为 3，仍只发 1 枚。** 看 `DeepMetaGame.Data/Misc/LaunchSpell.cs` 的 `PType`。默认 `POS_TYPE_DEFAULT_SINGLE` 每批只发一枚。当前 `Desc` 把 FAN、CYCLE 的中文说明写反，按枚举值和 Host 的 `SpellLauncher` 分支确认。`POS_TYPE_FAN` 为 3，`POS_TYPE_CYCLE` 为 2。关闭随机偏转与起始偏移，以 0° 朝向发 3 枚、总角度 10°，FAN 方向为 −5°、0°、5°，CYCLE 为 0°、120°、240°。`Angle360` 用度，底层 `Angle` 用弧度。
- **穿透 1 没打到第二个敌人。** `MaxHitCount` 是总受击次数上限，1 已包含第一次。0 解除这个上限。`MaxAffectUnit` 单独限制一次判定的受影响单位数。检查是否还有碰撞即销毁、到时移除或重复命中同一目标。
- **第一次升级没变化。** `UnitCartridge` 首次 `Upgrade` 写等级索引 0。若第 0 档与基础值相同，可在开局先装第 0 档，或将第 0 档设计成第一次实际增益。多字段的档数对齐，并为满级设置分支。用第二名同模板单位检查作用范围，比较单位的 `Cartridge.GetSkill`、`GetSpell` 与下一次实际施放。详见[卡槽、烘焙与生效](../../deepcore-battle-authoring/references/cards.md)。
- **三发看起来像一发。** 依次比较同一批的发射方向、成功创建的法术 ID、命中对象和画面轨迹。三枚可能重叠，单次扣血也不能反推发射数。只拿到成品时，记录可见轨迹和日志，缺少 Host 计数就标明该项待核实。

## 4　把掉落和升级接到单位事件

1. 为敌方添加 `UnitDropItemAbility`。先只设 `GenExp`，观察 `InstanceZoneFormula.OnKillDropItem` 给谁加经验。再测试 `DropItemsSet` 生成物品，配置可拾取、可使用的能力与 `ItemUseValue.AddEXP` 或 `AddHP`。`GotOnUse` 决定拾取时是否立即使用。分别记录击杀后、拾取后和使用后的数值，防止两处都发经验。查[拾取与使用](../../deepcore-battle-authoring/references/items.md)。
2. 核对项目升级阈值。`InstanceUnit.AddExp` 增加正经验后调用 `Zone.Formula.TryLevelUP`。用“刚好差一点、刚好达到、一次跨多级”检查真实等级和升级通知次数。
3. 主角绑定单位事件，以 `BindingUnitLevelUp` 触发，条件检查参与者和可升级项，用一个 `RandomAction` 的 THEN 与 ELSE 分别放 `UnitPutCardAction`，目标取触发单位，操作选 `Upgrade`。`DeepCore.Event/EventTrigger/Data/Actions.Default.cs` 中这一节点按万分比抽一次，50% 填 5000。两个独立的 50% 判断可能同时命中或都落空。
4. 分别将该节点的值设为 10000 和 0 验证两条路径，再恢复 5000。每次记录旧等级、新等级、命中分支、卡槽索引和下次施放。触发器和动作见 `DeepMetaGame.Host/EventTrigger/ZoneEventTrigger/Triggers.Units.cs` 与同目录 `Cards.cs`。

## 5　把单个敌人扩展成波次

课件示范 9 个刷新点，初始只启用 1 个。先让两个区域各挂一个 `SpawnUnitAbilityData`，分别指定敌人、延迟、间隔、每批数量、在场与累计上限。用场景事件按“当前波有效 → 配额用完且目标已清 → 只推进一次 → 启用下一组”执行，再扩成 9 组。给最后一波设置结束条件。

单刷新器 `OnSpawnOver` 可以在最后一只刚出生时触发。要等全部离场需核对 `OnLastObjectRemoved`，要等最后一只死亡则核对本波存活对象。多个刷新器时分别核对，尸体也可能占用刷新名额。详见[刷新规则](../../deepcore-battle-authoring/references/spawns.md)和[事件绑定](../../deepcore-battle-authoring/references/events.md)。

**验收**　保存、重开、运行同一场景。敌人尚存时下一波保持关闭，完成后只开一次。主角升级后下一击可观察到改变，另一单位保持原状。退出再进入，核对旧监听与计时器已清理。若要求跨局保留奖励，再到[业务数据](data.md)验证结算写入和重登回读。
