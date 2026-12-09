# 战斗能力与源码覆盖清单

从 DeepCore 源码根检索表内文件及成员；文件名可用 `rg --files | rg '文件名'` 定位。下面标的是当前受编译实现；跨版本先核对所属项目的 Compile 项。扩展点列说明由项目决定的部分。

| 能力及数据 | 实际消费或执行点 | 可配置或扩展的位置 |
| --- | --- | --- |
| [摆放、巡逻、区域、传送与阻挡](scenes.md) · SceneData | EditorScene 分两阶段建立标记与连线，然后加载摆放的单位、物品。区域检测、静态占格和项目移动组件各自消费相关字段 | 出生点、分岔、门、区域触发和相机标记 |
| [刷新、清场与重复通知](spawns.md) · SpawnUnitAbilityData、SpawnItemAbilityData | AbstractSpawnAbility.spawnOnce 尝试生成；SpawnCollection 聚合配额、生成和移除通知 | 波次、增援、补给、手动刷与阶段推进 |
| [单位、选敌与生死](units.md) · UnitInfo、LaunchSkill | `InstanceZone.Objects.cs::AddUnit` 创建实体，`InstanceUnit.Status.EquipSkill.cs::InitSkills` 装配技能，单位状态机推进出生、行动、死亡与复活 | 场景放置、工厂选择、单位能力、警戒与仇恨、项目公式 |
| [施放、动作与关键帧](skills.md) · SkillTemplate、UnitActionData | `KeyFrames.cs::PopKeyFrames` 取到期帧，`InstanceUnit.StateMachine.Skill.cs::doKeyFrame` 按字段执行。近战攻击的目标集合见[单体与区域命中规则](attack-shapes.md)。 | 消耗、吟唱、冷却、取消窗口、判定时刻、对自己的效果和位移 |
| [法术发射、命中与销毁](spells.md) · LaunchSpell、SpellTemplate | `InstanceZone.UnitAttack.cs::SkillLaunchSpell` 处理发射，`InstanceSpell.New.cs::updateKeyFrames` 按运动和形状选择命中路径。[运动与空间形状](spell-motion.md)列出每个模式的消费者。 | 出生点、运动、碰撞、周期与总次数、子法术和连锁终点 |
| [Buff 的层数、周期与撤销](buffs.md) · BuffTemplate | `InstanceUnit.Status.EquipBuffAura.cs::AddBuff` 按模板、来源、互斥规则创建或替换状态，EquipBuff 管理计时、效果和结束原因 | 叠层、首跳、伤害、状态控制、变身、项目组件 |
| [光环的成员与清理](auras.md) · AuraTemplate | `Triggers.View.cs::LookUpdate` 驱动范围复查，EquipAura 分别处理加入、离开与整个光环停止 | 阵营、重叠来源、目标进入或离开、光环到期 |
| [掉落、拾取、背包和使用](items.md) · ItemTemplate | `InstanceItem.cs::PickItem`、DirectPickItem 与单位的 tryGotItem 决定拾取结果，InventorySlot.Use 扣数量，UseItem 执行效果 | 掉落组、阵营、读条、容量、装备 Buff、即时奖励与库存消耗 |
| [事件触发、执行与解绑](events.md) · UnitEventTemplate、SceneData | EditorScene.FirstUpdate 启动场景事件，HostEventExecutorCollection 为每条记录创建适配器，EventExecutor.TestAndDoAction 拆分图与列表执行路径 | 绑定对象、触发参数、条件分支、局部与共享变量、延时、停用和解除监听 |
| [卡牌、词缀与有效模板](cards.md) · CardTemplate | `UnitCartridge.cs::PutCardSlot` 处理卡槽，FillTemplates 写入绑定字段，Learn 和 RefreshMeta 更新单位能力 | 依赖与等级、两种填充路径、移除后的有效模板和在场实例 |
| [战斗表单、绑定与点击](battle-ui.md) · BattleUITemplate | HostGUIForm.Show 绑定玩家并通知显示端，LayerZone.ProcessGUIEvents 打开表单，Dialog_OnNodeClick 回传选择，HostGUIForm.Handle 分派至事件图 | 单实例范围、原生或外部界面包、控件名、结果键、奖励对象与关闭 |
| 宿主和显示同步 | `LocalBattle.cs::Start` 建区并向 Layer 发送 ClientEnterScene，Update 推进模拟；`ZoneHostFactory.cs::CreateFormula` 提供公式实例 | 模式、胜负、公式与表现驱动，分别验 Host 状态和 Slave 反馈 |

**追踪一次发射。** InitSkills 根据当前单位的技能清单取得技能状态。施放后 StateSkill 逐段载入动作 KeyFrames，按经过时间弹出到期帧。Spell 帧进入 SkillLaunchSpell，经过发射条件、法术模板与数量检查后添加实例。有效实现 InstanceSpell.New.cs 的 updateKeyFrames 根据运动、范围和接触条件分派命中帧；例如 affectToSingle 先检查命中次数、攻击字段与阵营，再调用目标 DoHitAttack。目标内部调用 Formula.OnHit 并处理生命变化。特效字段有独立分支，诊断漏伤时分别检查发射、实际命中、公式结果。该版本的 DeepMetaGame.Host.csproj 明确排除了旧 InstanceSpell.cs。
