# 单位从出生到离场

制作一个会追敌的守卫时，先确定三个身份：模板 ID 决定基础配置，场景放置项决定本次阵营和位置，Host 的实际实例类型决定它使用哪套 AI。复用一个模板放置两个单位时，断点与事件记录应使用各自的对象 ID。

## 生成、激活与每帧更新

| 时刻 | 公共实现怎样处理 | 检查什么 |
| --- | --- | --- |
| 场景放置 | `EditorScene.cs::AddEditUnit` 仅处理启用的放置项。按 `UnitTemplateID` 取得模板，以等级、阵营、位置、朝向和可选类型覆盖构造 `TAddUnit`。创建成功后绑定场景属性与标签。设置了有效的起始路径点时，在首次激活回调中调用 `StartAttackTo`。 | 区分模板 ID、放置名和对象 ID。缺模板时这里跳过生成；已生成却偏离放置位置时检查复制装饰形状和路径点。 |
| 宿主创建 | `InstanceZone.Objects.cs::AddUnit` 先检查本场 `MaxUnit`，再调用场景与 Host 工厂。单位成功 `tryAdd` 后加入对象表，登记召唤关系，调用 `onAdded`、生成同步数据，最后触发新增回调。 | 记录返回对象及其具体类型。达到容量上限、工厂返回空、放置失败均可导致返回空。 |
| 构造与入场 | `InstanceUnit` 从模板取得能力，创建本单位的 Cartridge、HP/MP/SP 范围值、公式、背包与已装备技能。入场后 `onAdded` 调用 `Cartridge.InitMeta` 和公式的延后初始化。 | 同时检查模板初值和实例值。属性、卡牌和项目初始化都可能改变最后观察到的数值。 |
| 首次更新 | `InstanceUnit.cs::onInit` 绑定模板内的自定义事件和 `Events` 中的事件 ID。出生时长大于零则进入 `StateSpawn`，设置等长无敌时间、触发配置的出生特效，离开该状态时发出激活通知。时长为零则直接请求行动并激活。随后处理挂载能力及首次初始化钩子。 | 分别观测“已加入对象表”和“首次激活”。依赖可攻击状态的逻辑需另过目标公式。 |
| 后续更新 | `InstanceUnit.cs::onUpdate` 在 `checkUpdate` 允许后依次运行 AI、状态机、物理、恢复、技能、光环、Buff、物品。状态机更新后单位若已禁用，该次更新直接返回。基类在暂停时跳过这组更新；同步字段有单独的处理位置。 | 分辨暂停、无敌、失控和死亡。记录发生变化的 Host 帧及对象 ID，再比客户端显示。 |

## 单位类型与能力

`ZoneHostFactory.cs::CreateUnit` 优先使用有值且非 `TYPE_NA` 的类型覆盖，其余使用模板的 `UType`。默认有八个专门分支：玩家、宠物、召唤物、建筑、脚本控制、行为树控制、挂载物、中立单位。其余值落到 `InstanceGuard`，包括普通 NPC、怪物以及仅在枚举中命名的跟随单位、采集物、掉落物、载具、玩家镜像、本地 NPC。项目可在场景或工厂重新分派这些值。以单位枚举模拟的掉落物和通过物品模板生成的地面物品，创建入口及拾取规则应分别追查。

- **技能和背包**。`InstanceUnit.Status.EquipSkill.cs::InitSkills` 从 `UnitSkillAbility` 先取基础技能，再遍历附加技能。每个引用经本单位 `Cartridge.GetSkill` 解析，经过添加钩子且模板有效、ID 尚未装备时，才由场景创建 `EquipSkill`。重复 ID 只产生一个状态。物品容量与初始物品由独立的 `UnitInventoryAbility` 提供。
- **移动和体型**。基类要求有 `UnitMotionAbility` 且 `IsMoveable` 为真才能移动。阻挡半径为当前基础半径乘逻辑 `BodyScale`，受击半径为基础半径加 `BodySizeHitAppend` 后再乘该缩放，高度也随逻辑缩放。体素碰撞体和受击体分别使用这些尺寸。贴近检查、射程检查和关键帧的形状检测应按各自调用点取值。`NoTouch` 参与对象碰撞开关；宠物实例另行覆写对象碰撞。模型的显示缩放应单独检查。
- **恢复**。`InstanceUnit.cs::onUpdateRecover` 要求恢复能力、正的间隔计时、存活且当前动作不处于 Damage。计时到点分别加 HP、MP、SP。`InstanceNpcs.cs::onUpdateRecover` 对守卫另加“没有活跃追踪目标”的条件。给不同实例相同的恢复字段，可观察到不同的战斗中恢复行为。
- **资源、生产与挂载**。资源能力提供模型、动作覆盖和出生、死亡、移除等表现数据。掉落能力进入死亡回调；建筑可通过 `InstanceBuilding` 消费 `UnitSpawnAbility`；单位首次初始化从 `UnitAttachmentAbility` 创建挂载。部位表现能力由公共 Unity 单位视图读取，拖放能力由启用的 `ZoneDragAndDropComponent` 检查。给模板添加能力时应找到相应消费者及其启用时机。

## 守卫如何选择可攻击的对象

1. **发现**。`InstanceNpcs.cs::CreateViewTrigger` 在有警戒能力且 `GuardRange > 0` 时创建球形视野，否则创建盲视野。该分支以半径构建触发器；即便编辑器显示 `GuardRangeAngle`，在此实现里修改角度也不会构建扇形视野。筛选会排除自身、中立目标并调用场景公式；进入视野可增加初始仇恨、通知附近守卫并重新决策。受击也有独立的仇恨入口。
2. **排序与追踪**。`HateSystem.cs::GetHated` 按已有排序挑首个启用且活跃的对象。公共仇恨表按仇恨值降序比较，重复加入可累加，受击以扣血量作为增量。守卫的 `StartFollowAndAttack` 还检查是否装备技能及目标是否可攻击。警戒半径控制发现；启用了追击边界时，守卫会周期性检查与原点、与目标的距离，必要时返回原点。
3. **目标资格**。`InstanceZoneFormula.cs::IsAttackable` 依次检查 AOI、目标活跃、可见、无敌及可受攻击状态，再调 `IsExpectTarget`。基类中 Enemy 比较阵营是否不同，盟友比较阵营是否相同，再区分是否包含自身；宠物对主人直接比对主人实例。特别注意本版 `Enemy_Monster`、`Enemy_Player` 检查的是**施放者**的单位类型及双方阵营。制作“只打某一类目标”前，交换施放者和目标各做一次静态走读，并查项目是否覆盖公式。
4. **达到施放距离**。`InstanceUnit.Skill.cs::IsInAttackRange` 用双方位置的三维距离减对方受击半径，与“自身阻挡半径 + 技能攻击距离 × 自身逻辑缩放”比较。`GetFollowRange` 另算开始与停止追击的两条距离线。`InstanceUnit.StateMachine.AI.cs::resetMaxMinRange` 随技能和目标更新距离，`TryLaunchSkill` 对选定目标请求施放。记录候选对象、仇恨首位、追踪对象、实际装备技能和最终命中对象，可定位目标在哪一步变化。

## 死亡、复活、移除

- **生命归零**。在 `InstanceUnit.cs::ReduceHP` 的扣血路径中，Host 先修改生命，可选发送命中消息。生命归零后执行单位与场景死亡回调。`InstanceZone.Events.cs::cb_unitDeadCallBack` 记死亡统计，通知击杀者，执行单位的死亡清理和掉落，再通知死亡监听者。回调返回时仍为死亡才在此路径发送死亡消息并请求 `StateDead`。
- **死亡清理**。`doDead` 关闭对象碰撞，按死亡原因调用 `ClearBuffs`，清技能冷却并重置 AI。`InstanceUnit.Status.EquipBuffAura.cs::ClearBuffs` 跳过被动和装备状态；普通 Buff 须允许死亡移除且通过移除公式。若有 `DeadLaunchSpell`，在进入死亡状态时以自己为发动者和目标请求发射。默认目标公式仍会影响它能作用于谁。
- **两个计时器串行**。`InstanceUnit.StateMachine.Damage.cs::StateDead` 等待 `DeadTimeMS`。到期且 `RebirthTimeMS <= 0` 时从场景移除，否则启动复活倒计时。`StateRebirth` 启动时设置这段时间无敌，到期在同一实例调用 `doRebirth`，恢复碰撞和 HP、MP，缺省取各自上限，并通知复活。这里没有写 SP。接下来按 `SpawnTimeMS` 走出生状态或请求行动。该顺序适用于自动复活；脚本可显式调用复活接口。
- **离场和寿命**。`InstanceUnit.cs::onRemoved` 发出移除通知，清理挂载、召唤关系与绑定事件，按条件发移除特效。直接移除与击杀会走不同回调。公共召唤路径 `InstanceZone.UnitAttack.cs::UnitSummonUnit` 在正的 `LifeTimeMS` 到期时对召唤物调用 `Kill`；普通关卡放置入口没有这段计时。依赖击杀奖励或波次计数时，应明确监听死亡还是对象移除。

**静态验收样例。** 同场放两个同模板守卫，一个与玩家同阵营，一个敌对。保持两者活跃且可见，玩家进入警戒范围后，分别推导候选、仇恨、追踪、射程和实际命中；再将敌方设为无敌，检查筛选结果。另设死亡停留 500 ms、复活 1500 ms 的单位，在 Host 顺序记录“死亡 → 进入复活 → 同一 ID 回血 → 可行动”；将复活时长设为零再次走读，应在死亡停留结束后走移除。确认项目的场景工厂、公式及单位覆写后，再把这些预期用于运行验收。
